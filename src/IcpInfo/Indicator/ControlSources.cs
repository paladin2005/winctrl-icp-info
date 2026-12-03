namespace IcpInfo;

internal sealed class ControlSources(AppSettings settings)
{
  private readonly Dictionary<string, AxisSource> _sources = settings.Sources();
  private readonly List<string> _lanes = settings.ThrottleLanes();

  public bool Any => _sources.Count > 0;

  public ControlValues Read(Controllers controllers)
  {
    var throttles = new double?[Math.Max(1, _lanes.Count)];
    for (var i = 0; i < _lanes.Count; i++) throttles[i] = controllers.Read(_sources[_lanes[i]]);
    return new ControlValues(Get(controllers, "roll"), Get(controllers, "pitch"), Get(controllers, "rudder"), throttles, Get(controllers, "brakeLeft"), Get(controllers, "brakeRight"), Get(controllers, "collective"), _sources.ContainsKey("collective"));
  }

  public double? Raw(Controllers controllers, string indicator) => Get(controllers, indicator);

  private double? Get(Controllers controllers, string indicator) => _sources.TryGetValue(indicator, out var source) ? controllers.Read(source) : null;
}
