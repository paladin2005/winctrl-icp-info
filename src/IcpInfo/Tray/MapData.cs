using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace IcpInfo;

internal sealed record MapPoint(string Name, string Kind, string Info, double Latitude, double Longitude, double? Direction = null);

internal sealed partial record MapData(IReadOnlyList<MapPoint> Airfields, IReadOnlyList<MapPoint> Beacons)
{
  private const double EarthRadius = 6371000;

  private static readonly Dictionary<string, string> Kinds = new(StringComparer.Ordinal)
  {
    ["BEACON_TYPE_VOR"] = "VOR",
    ["BEACON_TYPE_VOR_DME"] = "VOR",
    ["BEACON_TYPE_VORDME"] = "VOR",
    ["BEACON_TYPE_VORTAC"] = "VORTAC",
    ["BEACON_TYPE_TACAN"] = "TCN",
    ["BEACON_TYPE_AIRPORT_TACAN"] = "TCN",
    ["BEACON_TYPE_RSBN"] = "RSBN",
    ["BEACON_TYPE_HOMER"] = "NDB",
    ["BEACON_TYPE_AIRPORT_HOMER"] = "NDB",
    ["BEACON_TYPE_AIRPORT_HOMER_WITH_MARKER"] = "NDB",
    ["BEACON_TYPE_DME"] = "DME",
  };

  private static readonly string[] AirfieldPreference = ["TCN", "VORTAC", "VOR", "RSBN", "NDB", "DME"];

  public static string? InstallFolder()
  {
    try
    {
      foreach (var process in Process.GetProcessesByName("DCS"))
      {
        using (process)
        {
          if (process.MainModule?.FileName is { } file && Path.GetDirectoryName(Path.GetDirectoryName(file)) is { } folder) return folder;
        }
      }
    }
    catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
    {
    }

    return null;
  }

  public static MapData Load(string installFolder)
  {
    var airfields = new List<MapPoint>();
    var beacons = new List<MapPoint>();
    var terrains = Path.Combine(installFolder, "Mods", "terrains");
    if (!Directory.Exists(terrains)) return new MapData(airfields, beacons);
    foreach (var terrain in Directory.EnumerateDirectories(terrains))
    {
      var file = Path.Combine(terrain, "Beacons.lua");
      if (!File.Exists(file)) continue;
      var (terrainAirfields, terrainBeacons) = Parse(File.ReadAllText(file));
      airfields.AddRange(terrainAirfields);
      beacons.AddRange(terrainBeacons);
    }

    return new MapData(airfields, beacons);
  }

  public static (List<MapPoint> Airfields, List<MapPoint> Beacons) Parse(string text)
  {
    var beacons = new List<MapPoint>();
    var groups = new Dictionary<string, List<MapPoint>>(StringComparer.Ordinal);
    foreach (Match match in BeaconEntry().Matches(text))
    {
      var type = match.Groups[3].Value;
      var runway = type.Contains("LOCALIZER", StringComparison.Ordinal);
      var airfield = AirfieldId().Match(match.Groups[2].Value);
      var known = Kinds.TryGetValue(type, out var kind);
      if (!known && !(runway && airfield.Success)) continue;
      if (!double.TryParse(match.Groups[5].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var frequency)) continue;
      if (!double.TryParse(match.Groups[8].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)) continue;
      if (!double.TryParse(match.Groups[9].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)) continue;
      double? direction = runway && double.TryParse(match.Groups[7].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees) ? degrees : null;
      var point = known
        ? new MapPoint(match.Groups[1].Value, kind!, $"{match.Groups[4].Value} {Info(kind!, frequency, match.Groups[6].Value)}".Trim(), latitude, longitude)
        : new MapPoint(match.Groups[1].Value, "ILS", "", latitude, longitude, direction);
      if (!airfield.Success)
      {
        beacons.Add(point);
        continue;
      }

      if (!groups.TryGetValue(airfield.Value, out var group)) groups[airfield.Value] = group = [];
      group.Add(point);
    }

    var airfields = new List<MapPoint>();
    foreach (var group in groups.Values)
    {
      var best = group.Where(p => p.Kind != "ILS").OrderBy(p => Array.IndexOf(AirfieldPreference, p.Kind)).FirstOrDefault();
      var direction = group.FirstOrDefault(p => p.Direction is not null)?.Direction;
      airfields.Add(new MapPoint(group.Select(p => p.Name).FirstOrDefault(n => n.Length > 0) ?? "", "AIRFIELD", best is null ? "" : $"{best.Kind} {best.Info}", group.Average(p => p.Latitude), group.Average(p => p.Longitude), direction));
    }

    return (airfields, beacons);
  }

  public static IReadOnlyList<MapPoint> Merge(IReadOnlyList<MapPoint>? sent, MapData? data)
  {
    if (sent is not { Count: > 0 }) return data?.Airfields ?? [];
    var named = sent.Where(a => !a.Name.EndsWith("Runway", StringComparison.OrdinalIgnoreCase)).ToList();
    var centres = sent.Where(a => a.Name.EndsWith("Runway", StringComparison.OrdinalIgnoreCase)).ToList();
    var unique = new List<MapPoint>(sent.Count);
    foreach (var airfield in named)
    {
      var centre = centres.Where(c => Distance(c.Latitude, c.Longitude, airfield.Latitude, airfield.Longitude) < 6000).MinBy(c => Distance(c.Latitude, c.Longitude, airfield.Latitude, airfield.Longitude));
      unique.Add(centre is null ? airfield : airfield with { Latitude = centre.Latitude, Longitude = centre.Longitude });
    }

    unique.AddRange(centres.Where(c => !named.Any(n => Distance(n.Latitude, n.Longitude, c.Latitude, c.Longitude) < 6000)));
    if (data is null) return unique;
    unique.AddRange(data.Airfields.Where(a => !unique.Any(u => Distance(u.Latitude, u.Longitude, a.Latitude, a.Longitude) < 6000) && unique.Any(u => Distance(u.Latitude, u.Longitude, a.Latitude, a.Longitude) < 400_000)).ToList());
    var merged = new List<MapPoint>(unique.Count);
    foreach (var airfield in unique)
    {
      var known = data.Airfields.Where(a => Distance(a.Latitude, a.Longitude, airfield.Latitude, airfield.Longitude) < 6000).MinBy(a => Distance(a.Latitude, a.Longitude, airfield.Latitude, airfield.Longitude));
      merged.Add(known is null ? airfield : airfield with { Info = known.Info, Direction = airfield.Direction is 0 or null ? known.Direction : airfield.Direction });
    }

    return merged;
  }

  public static double Distance(double latitude1, double longitude1, double latitude2, double longitude2)
  {
    var (phi1, phi2) = (latitude1 * Math.PI / 180, latitude2 * Math.PI / 180);
    var (dPhi, dLambda) = (phi2 - phi1, (longitude2 - longitude1) * Math.PI / 180);
    var a = Math.Sin(dPhi / 2) * Math.Sin(dPhi / 2) + Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(dLambda / 2) * Math.Sin(dLambda / 2);
    return 2 * EarthRadius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
  }

  public static double Bearing(double latitude1, double longitude1, double latitude2, double longitude2)
  {
    var (phi1, phi2) = (latitude1 * Math.PI / 180, latitude2 * Math.PI / 180);
    var dLambda = (longitude2 - longitude1) * Math.PI / 180;
    var degrees = Math.Atan2(Math.Sin(dLambda) * Math.Cos(phi2), Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLambda)) * 180 / Math.PI;
    return (degrees + 360) % 360;
  }

  private static string Info(string kind, double frequency, string channel) => kind switch
  {
    "TCN" or "VORTAC" when channel.Length > 0 => channel + "X",
    "RSBN" when channel.Length > 0 => "CH " + channel,
    "NDB" => (frequency / 1000).ToString("0.#", CultureInfo.InvariantCulture),
    _ => (frequency / 1_000_000).ToString("0.00", CultureInfo.InvariantCulture),
  };

  [GeneratedRegex(@"display_name = _\('([^']*)'\);\s*beaconId = '([^']*)';\s*type = (\w+);\s*callsign = '([^']*)';\s*frequency = ([\d.]+);(?:\s*channel = (\d+);)?\s*position = \{[^}]*\};\s*(?:direction = ([-\d.]+);\s*)?positionGeo = \{ latitude = ([-\d.]+), longitude = ([-\d.]+) \}")]
  private static partial Regex BeaconEntry();

  [GeneratedRegex(@"^airfield\d+")]
  private static partial Regex AirfieldId();
}
