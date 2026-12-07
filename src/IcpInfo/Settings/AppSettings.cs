using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace IcpInfo;

internal sealed class AppSettings
{
  public static readonly string[] Indicators = ["roll", "pitch", "rudder", "throttle", "throttle2", "throttle3", "throttle4", "brakeLeft", "brakeRight", "collective"];
  public static readonly string[] Throttles = ["throttle", "throttle2", "throttle3", "throttle4"];
  public static readonly string[] Modes = ["auto", "controllers", "telemetry"];

  public int RefreshRate { get; set; } = 20;
  public string Mode { get; set; } = "auto";
  public string IcpUsb { get; set; } = IcpProtocol.DefaultUsb;
  public string UfcUsb { get; set; } = UfcProtocol.DefaultUsb;
  public string Pto2Usb { get; set; } = PtoProtocol.DefaultUsb;
  public List<string> PauseWhileRunning { get; set; } = [];
  public List<string> PauseInAircraft { get; set; } = [];
  public List<ControllerSettings> Controllers { get; set; } = [];
  public List<double> ThrottleDetents { get; set; } = [];
  public TelemetrySettings Telemetry { get; set; } = new();
  public DcsDisplaySettings DcsDisplays { get; set; } = new();

  public Dictionary<string, AxisSource> Sources()
  {
    var sources = new Dictionary<string, AxisSource>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < Controllers.Count; i++)
    {
      foreach (var (indicator, axis) in Controllers[i].Axes)
      {
        if (Canonical(indicator) is not { } name || AxisSource.Parse(i, axis) is not { } source) continue;
        sources.TryAdd(name, source);
      }
    }

    return sources;
  }

  public List<string> ThrottleLanes()
  {
    var sources = Sources();
    return [.. Throttles.Where(sources.ContainsKey)];
  }

  public bool HasCollective() => Sources().ContainsKey("collective");

  [JsonIgnore]
  public UsbId Icp => (IcpUsb is null ? null : UsbId.Parse(IcpUsb)) ?? UsbId.Parse(IcpProtocol.DefaultUsb)!.Value;

  [JsonIgnore]
  public UsbId Ufc => (UfcUsb is null ? null : UsbId.Parse(UfcUsb)) ?? UsbId.Parse(UfcProtocol.DefaultUsb)!.Value;

  [JsonIgnore]
  public UsbId Pto2 => (Pto2Usb is null ? null : UsbId.Parse(Pto2Usb)) ?? UsbId.Parse(PtoProtocol.DefaultUsb)!.Value;

  public string? Validate()
  {
    if (RefreshRate is < 1 or > 30) return "refreshRate must be between 1 and 30";
    if (!Modes.Contains(Mode?.Trim().ToLowerInvariant())) return $"mode must be {string.Join(", ", Modes)}";
    if (IcpUsb is null || UsbId.Parse(IcpUsb) is null) return $"icpUsb must look like {IcpProtocol.DefaultUsb}";
    if (UfcUsb is null || UsbId.Parse(UfcUsb) is null) return $"ufcUsb must look like {UfcProtocol.DefaultUsb}";
    if (Pto2Usb is null || UsbId.Parse(Pto2Usb) is null) return $"pto2Usb must look like {PtoProtocol.DefaultUsb}";
    if (PauseWhileRunning.Any(string.IsNullOrWhiteSpace)) return "pauseWhileRunning has an empty name";
    if (PauseInAircraft.Any(string.IsNullOrWhiteSpace)) return "pauseInAircraft has an empty name";
    if (Telemetry is null) return "telemetry is empty";
    if (Telemetry.Validate() is { } telemetry) return telemetry;
    if (DcsDisplays is null) return "dcsDisplays is empty";
    if (DcsDisplays.Validate() is { } displays) return displays;

    var used = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < Controllers.Count; i++)
    {
      var controller = Controllers[i];
      if (controller is null) return $"controller {i + 1} is empty";
      var label = controller.Label(i);
      if (controller.Guid is null && controller.Usb is null) return $"{label}: guid or usb is needed";
      if (controller.Guid is not null && controller.ParsedGuid is null) return $"{label}: guid is not valid";
      if (controller.Usb is not null && controller.ParsedUsb is null) return $"{label}: usb must look like 231D:012D";

      foreach (var (indicator, axis) in controller.Axes)
      {
        if (Canonical(indicator) is not { } name) return $"{label}: unknown indicator \"{indicator}\"";
        if (AxisSource.Parse(i, axis) is null) return $"{label}: unknown axis \"{axis}\" for {name}";
        if (!used.TryAdd(name, label)) return $"{name} is on two controllers: {used[name]} and {label}";
      }
    }

    if (ThrottleDetents.Any(d => d is <= 0 or >= 100)) return "throttleDetents must be between 0 and 100";
    return null;
  }

  private static string? Canonical(string indicator) => Indicators.FirstOrDefault(i => string.Equals(i, indicator.Trim(), StringComparison.OrdinalIgnoreCase));
}

internal sealed class TelemetrySettings
{
  public const int MaxLines = 4;

  public List<string> Lines { get; set; } = ["ias", "alt", "hdg", "g"];
  public int TextRate { get; set; } = 4;
  public UnitSettings Units { get; set; } = new();

  public string? Validate()
  {
    if (Lines.Count > MaxLines) return $"telemetry.lines can have {MaxLines} values at most";
    if (Lines.FirstOrDefault(l => !TelemetryText.Keys.Contains(l?.Trim().ToLowerInvariant())) is { } unknown) return $"telemetry.lines: unknown value \"{unknown}\"";
    if (TextRate is < 1 or > 20) return "telemetry.textRate must be between 1 and 20";
    if (Units is null) return "telemetry.units is empty";
    return Units.Validate();
  }
}

internal sealed partial class DcsDisplaySettings
{
  public static readonly string[] Checks = ["off", "warn", "fix"];
  private static readonly string[] Reserved = ["Viewports", "UIMainView", "GU_MAIN_VIEWPORT", "name", "Description", "_", "screen", "math"];

  public string Check { get; set; } = "off";
  public string? GameScreen { get; set; }
  public List<string> CockpitScreens { get; set; } = [];
  public Dictionary<string, string> Viewports { get; set; } = [];

  [JsonIgnore]
  public string CheckMode => Check?.Trim().ToLowerInvariant() ?? "";

  [JsonIgnore]
  public bool Enabled => CheckMode is "warn" or "fix";

  [JsonIgnore]
  public bool AutoFix => CheckMode == "fix";

  public DcsDisplayLayout? Layout()
  {
    if (ScreenRect.Parse(GameScreen) is not { } game) return null;
    var cockpit = new List<ScreenRect>();
    foreach (var screen in CockpitScreens)
    {
      if (ScreenRect.Parse(screen) is not { } rect) return null;
      cockpit.Add(rect);
    }

    var viewports = new List<DcsViewport>();
    foreach (var (name, text) in Viewports)
    {
      if (ScreenRect.Parse(text) is not { } rect) return null;
      viewports.Add(new DcsViewport(name.Trim(), rect));
    }

    return new DcsDisplayLayout(game, cockpit, viewports);
  }

  public string? Validate()
  {
    if (!Checks.Contains(CheckMode)) return "dcsDisplays.check must be off, warn or fix";
    if (CockpitScreens is null) return "dcsDisplays.cockpitScreens is empty";
    if (Viewports is null) return "dcsDisplays.viewports is empty";
    if (GameScreen is not null && ScreenRect.Parse(GameScreen) is null) return "dcsDisplays.gameScreen must look like \"0,0,3840x2160\" (x,y,width x height)";
    if (CockpitScreens.FirstOrDefault(s => ScreenRect.Parse(s) is null) is { } screen) return $"dcsDisplays.cockpitScreens: \"{screen}\" must look like \"0,2160,768x1024\"";
    foreach (var (name, text) in Viewports)
    {
      if (!LuaName().IsMatch(name.Trim()) || Reserved.Contains(name.Trim())) return $"dcsDisplays.viewports: \"{name}\" is not a DCS viewport name";
      if (ScreenRect.Parse(text) is null) return $"dcsDisplays.viewports.{name.Trim()} must look like \"8,2416,752x762\"";
    }

    if (!Enabled) return null;
    if (Layout() is not { } layout) return "dcsDisplays.gameScreen is needed when check is warn or fix";
    if (layout.Viewports.Where(v => !layout.Game.Contains(v.Rect) && !layout.Cockpit.Any(c => c.Contains(v.Rect))).Select(v => v.Name).FirstOrDefault() is { } outside) return $"dcsDisplays.viewports.{outside} is not inside the game screen or one cockpit screen";
    return null;
  }

  [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
  private static partial Regex LuaName();
}

internal sealed class UnitSettings
{
  public string Speed { get; set; } = "auto";
  public string Altitude { get; set; } = "auto";
  public string VerticalSpeed { get; set; } = "auto";
  public string Fuel { get; set; } = "auto";

  public string? Validate()
  {
    if (UnitSystem.ParseSpeed(Speed) is null) return "telemetry.units.speed must be auto, kt, kmh or mph";
    if (UnitSystem.ParseAltitude(Altitude) is null) return "telemetry.units.altitude must be auto, ft or m";
    if (UnitSystem.ParseVerticalSpeed(VerticalSpeed) is null) return "telemetry.units.verticalSpeed must be auto, fpm or mps";
    if (UnitSystem.ParseFuel(Fuel) is null) return "telemetry.units.fuel must be auto, lb or kg";
    return null;
  }
}

internal sealed class ControllerSettings
{
  public string? Name { get; set; }
  public string? Guid { get; set; }
  public string? Usb { get; set; }
  public Dictionary<string, string> Axes { get; set; } = [];

  [JsonIgnore]
  public Guid? ParsedGuid => System.Guid.TryParse(Guid, out var value) ? value : null;

  [JsonIgnore]
  public UsbId? ParsedUsb => Usb is null ? null : UsbId.Parse(Usb);

  public string Label(int index) => Name is { Length: > 0 } name ? $"\"{name}\"" : $"controller {index + 1}";
}

internal sealed record AxisSource(int Controller, string Axis, bool Invert)
{
  public static AxisSource? Parse(int controller, string? text)
  {
    if (string.IsNullOrWhiteSpace(text)) return null;
    var axis = text.Trim();
    var invert = axis.StartsWith('-');
    axis = axis.TrimStart('-').Trim().ToUpperInvariant();
    return IcpInfo.Controller.KnownAxes.Contains(axis) ? new AxisSource(controller, axis, invert) : null;
  }
}

internal readonly record struct ControlValues(double? Roll, double? Pitch, double? Rudder, double?[] Throttles, double? BrakeLeft, double? BrakeRight, double? Collective, bool ShowCollective)
{
  public bool? ParkingBrake { get; init; }
  public double? TrimRoll { get; init; }
  public double? TrimPitch { get; init; }
  public double? TrimRudder { get; init; }
  public double[]? Detents { get; init; }
  public double? InputRoll { get; init; }
  public double? InputPitch { get; init; }
  public double? StabilizerTrim { get; init; }
}
