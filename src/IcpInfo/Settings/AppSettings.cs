using System.Text.Json.Serialization;

namespace IcpInfo;

internal sealed class AppSettings
{
  public static readonly string[] Indicators = ["roll", "pitch", "rudder", "throttle", "throttle2", "throttle3", "throttle4", "brakeLeft", "brakeRight", "collective"];
  public static readonly string[] Throttles = ["throttle", "throttle2", "throttle3", "throttle4"];

  public int RefreshRate { get; set; } = 20;
  public List<string> PauseWhileRunning { get; set; } = [];
  public List<ControllerSettings> Controllers { get; set; } = [];
  public List<double> ThrottleDetents { get; set; } = [];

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

  public string? Validate()
  {
    if (RefreshRate is < 1 or > 30) return "refreshRate must be between 1 and 30";
    if (PauseWhileRunning.Any(string.IsNullOrWhiteSpace)) return "pauseWhileRunning has an empty name";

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

internal readonly record struct ControlValues(double? Roll, double? Pitch, double? Rudder, double?[] Throttles, double? BrakeLeft, double? BrakeRight, double? Collective);
