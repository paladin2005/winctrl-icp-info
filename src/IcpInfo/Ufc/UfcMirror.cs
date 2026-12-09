using System.Diagnostics;

namespace IcpInfo;

internal sealed class UfcMirror(DcsLink? link) : IDisposable
{
  private static readonly long RetryTicks = Stopwatch.Frequency * 3;
  private static readonly long RequestTicks = Stopwatch.Frequency;
  internal static readonly int[] ScratchpadDigits = [2, 3, 4, 5, 6, 7, 8];
  internal const string ReadyText = "READY";

  private readonly byte[] _buffer = new byte[UfcGlass.BufferBytes];
  private UfcDisplay? _display;
  private string? _lastMessage;
  private long _nextTry;
  private UfcSource? _requested;
  private long _nextRequest;
  private bool _leftToSimAppPro;

  public string? Status { get; private set; }

  public void Update(long now, UsbId usb, DcsState? dcs, bool paused, bool simAppProRunning)
  {
    if (_display is not null && _display.Usb != usb)
    {
      Log.Write($"UFC USB id changed to {usb}");
      if (!_leftToSimAppPro) Show(blank: true);
      Close();
      _nextTry = 0;
    }

    if (_display is null && now >= _nextTry)
    {
      _display = UfcDisplay.TryOpen(usb, out var message);
      if (message != _lastMessage) Log.Write(message);
      _lastMessage = message;
      _nextTry = now + RetryTicks;
    }

    var source = AircraftProfiles.Ufc(dcs?.Aircraft, dcs?.Seat ?? 0);
    var shows = _display is not null && source is not null && !paused && !simAppProRunning;
    var wants = source is not null && !paused && (shows || source.Indicator is null);
    if (link is not null && wants && (_requested != source || (source!.Indicator is not null && dcs!.Ufc is null) || (source.Lamps.Length > 0 && dcs!.Lamps is null) || !source.CockpitParams.All(dcs!.Params.ContainsKey)) && now >= _nextRequest)
    {
      if (source!.Indicator is { } indicator) link.RequestUfc(indicator);
      else link.StopUfc();
      link.RequestLamps("ufc", source.Lamps);
      link.RequestUfcParams(source.CockpitParams);
      _requested = source;
      _nextRequest = now + RequestTicks;
    }
    else if (link is not null && _requested is not null && !wants)
    {
      link.StopUfc();
      link.StopLamps("ufc");
      link.RequestUfcParams([]);
      _requested = null;
    }

    Status = _display is null ? null
      : paused ? "Paused"
      : simAppProRunning ? "Left to SimAppPro"
      : shows ? AircraftProfiles.ShortName(dcs!.Aircraft!, dcs.Seat)
      : dcs?.Aircraft is { } aircraft ? $"No page in the {AircraftProfiles.ShortName(aircraft, dcs.Seat)}"
      : "Waiting for DCS";

    _leftToSimAppPro = simAppProRunning;
    if (_display is null) return;
    if (simAppProRunning)
    {
      _display.Forget();
      return;
    }

    Array.Clear(_buffer);
    if (shows && source!.Values(dcs!) is { } values) UfcGlass.Render(source, values, _buffer);
    else if (!paused) UfcGlass.DrawField(_buffer, UfcFill.Right, ScratchpadDigits, ReadyText);
    Show(blank: false);
  }

  public void Dispose()
  {
    if (_requested is not null)
    {
      link?.StopUfc();
      link?.StopLamps("ufc");
      link?.RequestUfcParams([]);
    }

    if (!_leftToSimAppPro) Show(blank: true);
    Close();
  }

  private void Show(bool blank)
  {
    if (_display is null) return;
    if (blank) Array.Clear(_buffer);
    if (_display.Show(_buffer, out var error)) return;
    Log.Write(error!);
    Close();
    _nextTry = Stopwatch.GetTimestamp() + RetryTicks;
  }

  private void Close()
  {
    _display?.Dispose();
    _display = null;
    _lastMessage = null;
  }
}
