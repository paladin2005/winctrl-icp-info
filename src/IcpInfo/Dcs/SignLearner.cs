using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IcpInfo;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, List<string>>))]
internal sealed partial class LearnedSignsJson : JsonSerializerContext;

internal sealed class SignLearner(string? storePath = null)
{
  private const int MinimumSamples = 40;
  private const int MinimumSamplesToOverrule = 80;
  private const double MinimumTravel = 0.3;
  private const double Clear = 0.8;
  private const double VeryClear = 0.9;

  private static readonly string[] Roles = ["roll", "pitch", "rudder", "throttle", "collective"];

  private static readonly Dictionary<string, string[]> KnownSigns = new(StringComparer.Ordinal)
  {
    ["FW-190A8"] = ["pitch", "roll"],
    ["FW-190D9"] = ["pitch", "roll"],
    ["Mi-24P"] = ["pitch", "roll"],
    ["Mi-8MT"] = ["pitch", "roll"],
    ["Bf-109K-4"] = ["pitch", "roll"],
    ["CH-47Fbl1"] = ["pitch", "roll"],
  };

  private readonly Dictionary<string, Correlation> _correlations = [];
  private readonly HashSet<string> _decided = [];
  private readonly HashSet<string> _flipped = [];
  private Dictionary<string, List<string>>? _store;
  private string? _session;
  private string? _aircraft;

  public IReadOnlySet<string> Flipped => _flipped;

  public void Observe(string session, AircraftProfile? profile, DcsState state, Func<string, double?> controller)
  {
    if (session != _session)
    {
      _session = session;
      _aircraft = state.Aircraft;
      _correlations.Clear();
      _decided.Clear();
      _flipped.Clear();
      IEnumerable<string>? known = _aircraft is null ? null : Store().TryGetValue(_aircraft, out var stored) ? stored : KnownSigns.GetValueOrDefault(_aircraft);
      if (known is not null)
      {
        foreach (var role in known) _flipped.Add(role);
        _decided.UnionWith(Roles);
      }
    }

    if (profile is not { ShortName: null }) return;
    foreach (var (role, axis) in profile.Axes())
    {
      if (!Roles.Contains(role)) continue;
      if (axis.Read(state) is not { } value || controller(role) is not { } physical) continue;
      if (!_correlations.TryGetValue(role, out var correlation)) _correlations[role] = correlation = new Correlation();
      correlation.Add(physical, value);
      if (correlation.SpreadX < MinimumTravel || correlation.R is not { } r) continue;

      var reversed = r < 0;
      if (_decided.Contains(role))
      {
        if (correlation.Count < MinimumSamplesToOverrule || Math.Abs(r) < VeryClear || reversed == _flipped.Contains(role)) continue;
      }
      else if (correlation.Count < MinimumSamples || Math.Abs(r) < Clear)
      {
        continue;
      }

      _decided.Add(role);
      if (reversed) _flipped.Add(role);
      else _flipped.Remove(role);
      Save();
      Log.Write(string.Create(CultureInfo.InvariantCulture, $"{session} {role}: {axis.Label} moves {(reversed ? "opposite to" : "like")} your controller (r {r:+0.00;-0.00;+0.00}){(reversed ? ", reversed" : "")}"));
    }
  }

  private Dictionary<string, List<string>> Store()
  {
    if (_store is not null) return _store;
    _store = [];
    if (storePath is null || !File.Exists(storePath)) return _store;
    try
    {
      _store = JsonSerializer.Deserialize(File.ReadAllText(storePath), LearnedSignsJson.Default.DictionaryStringListString) ?? [];
    }
    catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
    {
      Log.Write($"Learned signs not read: {exception.Message}");
    }

    return _store;
  }

  private void Save()
  {
    if (_aircraft is null) return;
    Store()[_aircraft] = [.. _flipped.Order(StringComparer.Ordinal)];
    if (storePath is null) return;
    try
    {
      File.WriteAllText(storePath, JsonSerializer.Serialize(_store!, LearnedSignsJson.Default.DictionaryStringListString));
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Write($"Learned signs not saved: {exception.Message}");
    }
  }
}
