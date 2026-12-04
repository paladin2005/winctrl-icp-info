using System.Globalization;
using System.Text;

namespace IcpInfo;

internal sealed class ProbeRecorder(string session)
{
  public static readonly string[] Roles = ["roll", "pitch", "rudder", "throttle", "throttle2", "collective", "brakeLeft", "brakeRight"];

  private const int Candidates = 3;
  private const int OtherCandidates = 12;
  private const double OtherMinimumRange = 0.05;
  private const double OtherMaximumR = 0.3;

  private readonly Dictionary<int, ArgTrack> _args = [];
  private readonly Dictionary<string, (double Min, double Max)> _controllers = [];

  public string Session => session;

  public void Add(IReadOnlyDictionary<int, double> args, Func<string, double?> controller)
  {
    var values = new double?[Roles.Length];
    for (var i = 0; i < Roles.Length; i++)
    {
      values[i] = controller(Roles[i]);
      if (values[i] is not { } v) continue;
      var range = _controllers.TryGetValue(Roles[i], out var known) ? known : (double.MaxValue, double.MinValue);
      _controllers[Roles[i]] = (Math.Min(range.Item1, v), Math.Max(range.Item2, v));
    }

    foreach (var (arg, value) in args)
    {
      if (!_args.TryGetValue(arg, out var track)) _args[arg] = track = new ArgTrack();
      track.Add(value, values);
    }
  }

  public IEnumerable<string> Report()
  {
    foreach (var role in Roles)
    {
      var index = Array.IndexOf(Roles, role);
      if (!_controllers.TryGetValue(role, out var range)) continue;
      if (range.Max - range.Min < 0.2)
      {
        yield return $"Discover {session} {role}: your controller hardly moved, nothing to compare";
        continue;
      }

      var best = _args
        .Select(a => (Arg: a.Key, Track: a.Value, R: a.Value.Correlations[index].R))
        .Where(a => a.R is not null)
        .OrderByDescending(a => Math.Abs(a.R!.Value))
        .Take(Candidates)
        .ToList();
      if (best.Count == 0)
      {
        yield return $"Discover {session} {role}: no cockpit argument followed it";
        continue;
      }

      var text = new StringBuilder($"Discover {session} {role}:");
      foreach (var (arg, track, r) in best) text.Append(CultureInfo.InvariantCulture, $" arg {arg} r {r:+0.00;-0.00;+0.00} seen {track.Min:0.00} to {track.Max:0.00};");
      yield return text.ToString().TrimEnd(';');
    }

    var others = _args
      .Where(a => a.Value.Max - a.Value.Min >= OtherMinimumRange && a.Value.Correlations.All(c => c.R is not { } r || Math.Abs(r) < OtherMaximumR))
      .OrderByDescending(a => a.Value.Max - a.Value.Min)
      .Take(OtherCandidates)
      .ToList();
    if (others.Count == 0)
    {
      yield return $"Discover {session} other: no argument moved without following a controller";
      yield break;
    }

    var list = new StringBuilder($"Discover {session} other (moved, following no controller):");
    foreach (var (arg, track) in others) list.Append(CultureInfo.InvariantCulture, $" arg {arg} seen {track.Min:0.00} to {track.Max:0.00};");
    yield return list.ToString().TrimEnd(';');
  }

  private sealed class ArgTrack
  {
    public Correlation[] Correlations { get; } = [.. Roles.Select(_ => new Correlation())];
    public double Min { get; private set; } = double.MaxValue;
    public double Max { get; private set; } = double.MinValue;

    public void Add(double value, double?[] controllers)
    {
      Min = Math.Min(Min, value);
      Max = Math.Max(Max, value);
      for (var i = 0; i < controllers.Length; i++)
      {
        if (controllers[i] is { } c) Correlations[i].Add(c, value);
      }
    }
  }
}
