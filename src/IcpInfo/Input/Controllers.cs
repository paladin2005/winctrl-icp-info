using System.Globalization;
using SharpGen.Runtime;
using Vortice.DirectInput;

namespace IcpInfo;

internal readonly record struct UsbId(ushort VendorId, ushort ProductId)
{
  public override string ToString() => $"{VendorId:X4}:{ProductId:X4}";

  public static UsbId? FromProductGuid(Guid productGuid)
  {
    Span<byte> bytes = stackalloc byte[16];
    productGuid.TryWriteBytes(bytes);
    if (!bytes[10..].SequenceEqual("PIDVID"u8)) return null;
    return new UsbId((ushort)(bytes[0] | bytes[1] << 8), (ushort)(bytes[2] | bytes[3] << 8));
  }

  public static UsbId? Parse(string text)
  {
    var parts = text.Trim().Split(':');
    if (parts.Length != 2 || parts[0].Length != 4 || parts[1].Length != 4) return null;
    if (!ushort.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var vendor)) return null;
    if (!ushort.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var product)) return null;
    return new UsbId(vendor, product);
  }
}

internal sealed class Controller : IDisposable
{
  private const double AxisMaximum = 65535;

  public static readonly HashSet<string> KnownAxes = ["JOY_X", "JOY_Y", "JOY_Z", "JOY_RX", "JOY_RY", "JOY_RZ", "JOY_SLIDER1", "JOY_SLIDER2"];

  private readonly IDirectInputDevice8 _device;
  private readonly Dictionary<string, Func<JoystickState, int>> _axes;
  private JoystickState _state = new();

  private Controller(IDirectInputDevice8 device, Guid guid, string name, UsbId? usb, Dictionary<string, Func<JoystickState, int>> axes)
  {
    _device = device;
    _axes = axes;
    Guid = guid;
    Name = name;
    Usb = usb;
  }

  public Guid Guid { get; }
  public string Name { get; }
  public UsbId? Usb { get; }
  public bool Lost { get; private set; }
  public IEnumerable<string> AxisNames => _axes.Keys;

  public static Controller? Open(IDirectInput8 directInput, DeviceInstance instance, out string? error)
  {
    IDirectInputDevice8? device = null;
    try
    {
      device = directInput.CreateDevice(instance.InstanceGuid);
      device.SetDataFormat<RawJoystickState>();
      device.Acquire();
      var controller = new Controller(device, instance.InstanceGuid, instance.InstanceName.Trim(), UsbId.FromProductGuid(instance.ProductGuid), ReadAxes(device));
      controller.Poll();
      error = null;
      return controller;
    }
    catch (SharpGenException exception)
    {
      device?.Dispose();
      error = exception.Message;
      return null;
    }
  }

  public void Poll()
  {
    if (Lost) return;
    try
    {
      _device.Poll();
      _device.GetCurrentJoystickState(ref _state);
    }
    catch (SharpGenException)
    {
      try
      {
        _device.Acquire();
      }
      catch (SharpGenException)
      {
        Lost = true;
      }
    }
  }

  public double? Read(string axis)
  {
    if (Lost || !_axes.TryGetValue(axis.Trim().ToUpperInvariant(), out var read)) return null;
    return Math.Clamp(read(_state) / AxisMaximum, 0, 1);
  }

  public bool Pressed(int button) => !Lost && button >= 1 && button <= _state.Buttons.Length && _state.Buttons[button - 1];

  public void Dispose() => _device.Dispose();

  private static Dictionary<string, Func<JoystickState, int>> ReadAxes(IDirectInputDevice8 device)
  {
    var types = device.GetObjects(DeviceObjectTypeFlags.AbsoluteAxis).Select(o => o.ObjectType).ToList();
    var axes = new Dictionary<string, Func<JoystickState, int>>();
    if (types.Contains(ObjectGuid.XAxis)) axes["JOY_X"] = s => s.X;
    if (types.Contains(ObjectGuid.YAxis)) axes["JOY_Y"] = s => s.Y;
    if (types.Contains(ObjectGuid.ZAxis)) axes["JOY_Z"] = s => s.Z;
    if (types.Contains(ObjectGuid.RxAxis)) axes["JOY_RX"] = s => s.RotationX;
    if (types.Contains(ObjectGuid.RyAxis)) axes["JOY_RY"] = s => s.RotationY;
    if (types.Contains(ObjectGuid.RzAxis)) axes["JOY_RZ"] = s => s.RotationZ;
    var sliders = Math.Min(types.Count(t => t == ObjectGuid.Slider), 2);
    if (sliders > 0) axes["JOY_SLIDER1"] = s => s.Sliders[0];
    if (sliders > 1) axes["JOY_SLIDER2"] = s => s.Sliders[1];
    return axes;
  }
}

internal sealed class Controllers : IDisposable
{
  private readonly IDirectInput8 _directInput = DInput.DirectInput8Create();
  private readonly Dictionary<int, Controller> _byIndex = [];
  private readonly HashSet<int> _reported = [];

  public List<(AttachedController Info, DeviceInstance Instance)> Attached() =>
  [
    .. _directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly)
      .Select(i => (new AttachedController(i.InstanceGuid, UsbId.FromProductGuid(i.ProductGuid), i.InstanceName.Trim()), i)),
  ];

  public Controller? Open(DeviceInstance instance, out string? error) => Controller.Open(_directInput, instance, out error);

  public Controller? OpenByUsb(UsbId usb)
  {
    var attached = Attached().Where(a => a.Info.Usb == usb).ToList();
    return attached.Count == 0 ? null : Controller.Open(_directInput, attached[0].Instance, out _);
  }

  public void Reset()
  {
    foreach (var controller in _byIndex.Values.Distinct()) controller.Dispose();
    _byIndex.Clear();
    _reported.Clear();
  }

  public void Resolve(IReadOnlyList<ControllerSettings> wanted)
  {
    foreach (var (index, controller) in _byIndex.Where(p => p.Value.Lost).ToList())
    {
      Log.Write($"Controller {wanted[index].Label(index)} lost");
      _byIndex.Remove(index);
      if (!_byIndex.ContainsValue(controller)) controller.Dispose();
    }

    var needed = Enumerable.Range(0, wanted.Count).Where(i => wanted[i].Axes.Count > 0).ToList();
    if (needed.All(_byIndex.ContainsKey)) return;

    var attached = Attached();
    var matches = ControllerMatcher.Match(wanted, [.. attached.Select(a => a.Info)]);
    foreach (var index in needed)
    {
      if (_byIndex.ContainsKey(index)) continue;
      var label = wanted[index].Label(index);
      if (!matches.TryGetValue(index, out var match))
      {
        if (_reported.Add(index)) Log.Write($"Controller {label} is not connected");
        continue;
      }

      var controller = _byIndex.Values.FirstOrDefault(c => c.Guid == match.Device.Guid);
      string? error = null;
      controller ??= Controller.Open(_directInput, attached.First(a => a.Info.Guid == match.Device.Guid).Instance, out error);
      if (controller is null)
      {
        if (_reported.Add(index)) Log.Write($"Controller {label} could not be opened: {error}");
        continue;
      }

      _reported.Remove(index);
      _byIndex[index] = controller;
      var guid = ControllerMatcher.FormatGuid(controller.Guid);
      Log.Write(match.ByUsb
        ? $"Controller {label}: guid {wanted[index].Guid} is not connected, using {controller.Name} {{{guid}}} with the same USB id {controller.Usb}"
        : $"Controller {label} = {controller.Name} {{{guid}}}");
    }
  }

  public void Poll()
  {
    foreach (var controller in _byIndex.Values.Distinct()) controller.Poll();
  }

  public double? Read(AxisSource? source)
  {
    if (source is null || !_byIndex.TryGetValue(source.Controller, out var controller)) return null;
    var value = controller.Read(source.Axis);
    return source.Invert ? 1 - value : value;
  }

  public void Dispose()
  {
    Reset();
    _directInput.Dispose();
  }
}
