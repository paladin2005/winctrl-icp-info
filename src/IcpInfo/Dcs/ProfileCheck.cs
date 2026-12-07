using System.Globalization;

namespace IcpInfo;

internal sealed class ProfileCheck
{
  private readonly Dictionary<string, Track> _tracks = [];
  private readonly Dictionary<string, (double Min, double Max)> _ranges = [];
  private string? _session;

  public void Observe(DcsState? state, AircraftProfile? profile, Func<string, double?> controller)
  {
    var session = state?.Aircraft is { } aircraft ? $"{aircraft} seat {state.Seat}" : null;
    if (session != _session)
    {
      Flush();
      _session = session;
    }

    if (state is null || session is null) return;
    Range("wheel brakes value (LoGetMechInfo)", state.Value("wbrake"));
    Range("wheel brakes status (LoGetMechInfo)", state.Value("wbrakestatus"));
    Range("flaps value (LoGetMechInfo)", state.Value("flaps"));
    Range("gear value (LoGetMechInfo)", state.Value("gear"));
    if (AircraftProfiles.ParkingBrake(state.Aircraft, state.Seat) is { } parking && state.Args.TryGetValue(parking.Arg, out var parkingValue)) Range($"parking brake arg {parking.Arg}", parkingValue);

    Range("stick trim X (FFB neutral)", AircraftProfiles.Trim.Roll.Raw(state));
    Range("stick trim Y (FFB neutral)", AircraftProfiles.Trim.Pitch.Raw(state));
    Range("pedal trim (FFB neutral)", AircraftProfiles.Trim.Rudder.Raw(state));
    if (AircraftProfiles.StabilizerTrim(state.Aircraft) is { } stabilizer) Range($"stabilizer trim {stabilizer.Axis.Label}", stabilizer.Axis.Raw(state));

    if (profile is null) return;
    TrackAxes(profile.Axes(), "", state, controller);
    foreach (var (family, generic) in AircraftProfiles.GenericFamilies(twin: true)) TrackAxes(generic.Axes(), $"{family} ", state, controller);
  }

  private void TrackAxes(IEnumerable<(string Role, CockpitAxis Axis)> axes, string prefix, DcsState state, Func<string, double?> controller)
  {
    foreach (var (role, axis) in axes)
    {
      if (axis.Raw(state) is not { } value) continue;
      var key = prefix + role;
      if (!_tracks.TryGetValue(key, out var track) || track.Axis != axis) _tracks[key] = track = new Track(axis);
      track.Add(value, controller(role));
    }
  }

  private void Range(string name, double? value)
  {
    if (value is not { } v) return;
    var known = _ranges.TryGetValue(name, out var range) ? range : (double.MaxValue, double.MinValue);
    _ranges[name] = (Math.Min(known.Item1, v), Math.Max(known.Item2, v));
  }

  private void Flush()
  {
    if (_session is not null)
    {
      foreach (var (role, track) in _tracks) Log.Write($"Check {_session} {role}: {track.Describe()}");
      foreach (var (name, range) in _ranges) Log.Write(string.Create(CultureInfo.InvariantCulture, $"Check {_session} {name}: seen {range.Min:0.00} to {range.Max:0.00}"));
    }

    _tracks.Clear();
    _ranges.Clear();
  }

  internal sealed class Track(CockpitAxis axis)
  {
    private readonly Correlation _correlation = new();

    public CockpitAxis Axis => axis;
    public double Min { get; private set; } = double.MaxValue;
    public double Max { get; private set; } = double.MinValue;
    public double? R => _correlation.R;

    public void Add(double arg, double? controller)
    {
      Min = Math.Min(Min, arg);
      Max = Math.Max(Max, arg);
      if (controller is { } c) _correlation.Add(c, arg * Math.Sign(axis.High - axis.Low));
    }

    public string Describe()
    {
      var direction = R switch
      {
        > 0.5 => $"moves like your controller (r {R:+0.00;-0.00;+0.00})",
        < -0.5 => $"moves OPPOSITE to your controller (r {R:+0.00;-0.00;+0.00})",
        { } r => $"direction unclear (r {r:+0.00;-0.00;+0.00})",
        null => "direction not checked (it and its controller axis must both move)",
      };
      return string.Create(CultureInfo.InvariantCulture, $"{axis.Label} seen {Min:0.00} to {Max:0.00}, table expects {axis.Low:0.##} to {axis.High:0.##}; {direction}");
    }
  }
}

internal sealed class Correlation
{
  private const int MinimumSamples = 20;
  private const double MinimumSpread = 0.05;

  private long _count;
  private double _sumX;
  private double _sumY;
  private double _sumXX;
  private double _sumYY;
  private double _sumXY;
  private double _minX = double.MaxValue;
  private double _maxX = double.MinValue;

  public long Count => _count;
  public double SpreadX => _count == 0 ? 0 : _maxX - _minX;

  public void Add(double x, double y)
  {
    _count++;
    _sumX += x;
    _sumY += y;
    _sumXX += x * x;
    _sumYY += y * y;
    _sumXY += x * y;
    _minX = Math.Min(_minX, x);
    _maxX = Math.Max(_maxX, x);
  }

  public double? R
  {
    get
    {
      if (_count < MinimumSamples || _maxX - _minX < MinimumSpread) return null;
      var covariance = _count * _sumXY - _sumX * _sumY;
      var spreadX = _count * _sumXX - _sumX * _sumX;
      var spreadY = _count * _sumYY - _sumY * _sumY;
      if (spreadX <= 0 || spreadY <= 1e-12) return null;
      return covariance / Math.Sqrt(spreadX * spreadY);
    }
  }
}
