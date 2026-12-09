using System.Globalization;

namespace IcpInfo;

internal sealed class DcsState
{
  public const string Header = "icpinfo 1";

  public string? Aircraft { get; private init; }
  public int Seat { get; private init; }
  public bool Stopped { get; private init; }
  public Dictionary<string, double> Values { get; } = new(StringComparer.Ordinal);
  public Dictionary<int, double> Args { get; } = [];
  public Dictionary<int, double> Probe { get; } = [];
  public IReadOnlyDictionary<int, double>? Lamps { get; private init; }
  public Dictionary<string, double> Params { get; } = new(StringComparer.Ordinal);
  public bool Probing => Values.ContainsKey("probing");
  public DedText? Ded { get; private init; }
  public IReadOnlyDictionary<string, string>? Ufc { get; private init; }
  public IReadOnlyList<(double Latitude, double Longitude)>? Route { get; private init; }
  public IReadOnlyList<MapPoint>? Airdromes { get; private init; }

  public double? Value(string key) => Values.TryGetValue(key, out var value) ? value : null;

  public static DcsState? Parse(string text)
  {
    var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    if (lines.Length == 0 || lines[0].Trim() != Header) return null;

    string? aircraft = null;
    var stopped = false;
    var values = new Dictionary<string, double>(StringComparer.Ordinal);
    var args = new Dictionary<int, double>();
    var probe = new Dictionary<int, double>();
    Dictionary<int, double>? lamps = null;
    var parameters = new Dictionary<string, double>(StringComparer.Ordinal);
    string[]? dedRows = null;
    string[]? dedInverse = null;
    Dictionary<string, string>? ufc = null;
    List<(double Latitude, double Longitude)>? route = null;
    List<MapPoint>? airdromes = null;
    foreach (var raw in lines.Skip(1))
    {
      if (DedText.TryReadRow(raw.TrimEnd('\r'), out var dedRow, out var rowText, out var rowInverse))
      {
        dedRows ??= DedText.Blank();
        dedInverse ??= DedText.Blank('0');
        dedRows[dedRow] = rowText;
        dedInverse[dedRow] = rowInverse;
        continue;
      }

      if (TryReadUfc(raw.TrimEnd('\r'), out var element, out var elementValue))
      {
        ufc ??= new Dictionary<string, string>(StringComparer.Ordinal);
        if (element.Length > 0) ufc[element] = elementValue;
        continue;
      }

      var line = raw.Trim();
      if (line.Length == 0) continue;
      var space = line.IndexOf(' ');
      var key = space < 0 ? line : line[..space];
      var rest = space < 0 ? "" : line[(space + 1)..].Trim();
      switch (key)
      {
        case "aircraft":
          aircraft = rest.Length > 0 ? rest : null;
          break;
        case "stop":
          stopped = true;
          break;
        case "route":
          route = [];
          foreach (var pair in rest.Split(' ', StringSplitOptions.RemoveEmptyEntries))
          {
            var comma = pair.IndexOf(',');
            if (comma > 0 && TryNumber(pair[..comma], out var routeLatitude) && TryNumber(pair[(comma + 1)..], out var routeLongitude)) route.Add((routeLatitude, routeLongitude));
          }

          break;
        case "airdromes":
          airdromes = [];
          foreach (var entry in rest.Split(';', StringSplitOptions.RemoveEmptyEntries))
          {
            var fields = entry.Split('|', 4);
            if (fields.Length == 4 && TryNumber(fields[0], out var fieldLatitude) && TryNumber(fields[1], out var fieldLongitude) && TryNumber(fields[2], out var fieldHeading)) airdromes.Add(new MapPoint(fields[3].Trim(), "AIRFIELD", "", fieldLatitude, fieldLongitude, fieldHeading));
          }

          break;
        case "args":
          ReadPairs(rest, args);
          break;
        case "probe":
          ReadPairs(rest, probe);
          break;
        case "lamps":
          lamps ??= [];
          ReadPairs(rest, lamps);
          break;
        case "params":
          foreach (var pair in rest.Split(' ', StringSplitOptions.RemoveEmptyEntries))
          {
            var colon = pair.LastIndexOf(':');
            if (colon > 0 && TryNumber(pair[(colon + 1)..], out var parameter)) parameters[pair[..colon]] = parameter;
          }

          break;
        default:
          if (TryNumber(rest, out var value)) values[key] = value;
          break;
      }
    }

    var state = new DcsState
    {
      Aircraft = aircraft,
      Stopped = stopped,
      Seat = values.TryGetValue("seat", out var seat) ? (int)seat : 0,
      Ded = dedRows is null ? null : new DedText(dedRows, dedInverse!),
      Ufc = ufc,
      Lamps = lamps,
      Route = route,
      Airdromes = airdromes,
    };
    foreach (var (key, value) in values) state.Values[key] = value;
    foreach (var (arg, value) in args) state.Args[arg] = value;
    foreach (var (arg, value) in probe) state.Probe[arg] = value;
    foreach (var (name, value) in parameters) state.Params[name] = value;
    return state;
  }

  private static bool TryReadUfc(string line, out string element, out string value)
  {
    element = value = "";
    if (line == "ufc") return true;
    if (!line.StartsWith("ufc ", StringComparison.Ordinal)) return false;
    var rest = line[4..];
    var space = rest.IndexOf(' ');
    element = space < 0 ? rest : rest[..space];
    value = space < 0 ? "" : rest[(space + 1)..];
    return true;
  }

  private static void ReadPairs(string text, Dictionary<int, double> target)
  {
    foreach (var pair in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
      var colon = pair.IndexOf(':');
      if (colon > 0 && int.TryParse(pair[..colon], NumberStyles.Integer, CultureInfo.InvariantCulture, out var arg) && TryNumber(pair[(colon + 1)..], out var value)) target[arg] = value;
    }
  }

  private static bool TryNumber(string text, out double value) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
}
