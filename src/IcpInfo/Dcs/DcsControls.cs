namespace IcpInfo;

internal static class DcsControls
{
  private const double Moving = 0.05;
  private const double Plausible = 1.5;

  public static AircraftProfile? Profile(DcsState state, bool twin, string family = AircraftProfiles.DefaultFamily)
  {
    if (AircraftProfiles.Find(state.Aircraft, state.Seat) is { HasCockpitControls: true } profile) return profile;
    var generic = AircraftProfiles.Generic(state.Aircraft, twin, family);
    return generic.Roll!.Raw(state) is not null ? generic with { ShortName = AircraftProfiles.Find(state.Aircraft, state.Seat)?.ShortName } : null;
  }

  public static bool UsesCockpit(DcsState state, bool twin = false, string family = AircraftProfiles.DefaultFamily) => Profile(state, twin, family) is { } profile && profile.Roll?.Raw(state) is not null;

  public static string? MovingFamily(DcsState state)
  {
    foreach (var (family, profile) in AircraftProfiles.DisplayFamilies(twin: false))
    {
      if (new[] { profile.Roll, profile.Pitch }.Any(a => a?.Raw(state) is { } v && Math.Abs(v) > Moving && Math.Abs(v) <= Plausible)) return family;
    }

    return null;
  }

  public static bool ShowsTwinEngines(DcsState state) =>
    state.Value("rpm2") > 1
    || state.Params.GetValueOrDefault(AircraftProfiles.RightEngineRpm) > 0.01
    || state.Params.GetValueOrDefault("BASE_SENSOR_RIGHT_THROTTLE_POS") > 0.01;

  public static bool BrakesMove(DcsState state) =>
    state.Params.GetValueOrDefault("leftWheelBrakePedalPos") > 0.01 || state.Params.GetValueOrDefault("rightWheelBrakePedalPos") > 0.01;

  public static ControlValues Read(DcsState state, ControlValues raw, bool twin = false, string family = AircraftProfiles.DefaultFamily, bool brakesMove = true, IReadOnlySet<string>? reversed = null)
  {
    var profile = Profile(state, twin, family);
    if (profile is { ShortName: null } && !brakesMove) profile = profile with { BrakeLeft = null, BrakeRight = null };
    var values = profile is null ? raw : FromProfile(state, profile, raw);
    if (profile is { ShortName: null } && reversed is { Count: > 0 }) values = Reverse(values, reversed);
    if (AircraftProfiles.HasUnreadableBrakes(state.Aircraft)) values = values with { BrakeLeft = null, BrakeRight = null };
    var parking = AircraftProfiles.ParkingBrake(state.Aircraft, state.Seat);
    var mark = (profile?.AfterburnerDetent ?? new ParamAxis("throttle_AB_detentPos", 0, 1)).Raw(state) is { } published and > 0
      ? published
      : AircraftProfiles.AfterburnerMark(state.Aircraft);
    var afterburner = mark is { } position ? profile?.Throttles.FirstOrDefault()?.Normalize(position) ?? position : (double?)null;
    return values with
    {
      ParkingBrake = parking is not null && state.Args.TryGetValue(parking.Arg, out var value) ? parking.IsOn(value) : null,
      TrimRoll = Trim(AircraftProfiles.Trim.Roll, state),
      TrimPitch = Trim(AircraftProfiles.Trim.Pitch, state),
      TrimRudder = Trim(AircraftProfiles.Trim.Rudder, state),
      InputRoll = profile?.ShowsControllerStick == true ? raw.Roll : null,
      InputPitch = profile?.ShowsControllerStick == true ? raw.Pitch : null,
      StabilizerTrim = AircraftProfiles.StabilizerTrim(state.Aircraft)?.Read(state),
      Detents = afterburner is { } detent ? [detent] : [],
    };
  }

  private static double? Trim(CockpitAxis axis, DcsState state) => axis.Raw(state) is { } value && Math.Abs(value) < 0.999 ? axis.Normalize(value) : null;

  private static ControlValues Reverse(ControlValues values, IReadOnlySet<string> reversed) => values with
  {
    Roll = reversed.Contains("roll") ? 1 - values.Roll : values.Roll,
    Pitch = reversed.Contains("pitch") ? 1 - values.Pitch : values.Pitch,
    Rudder = reversed.Contains("rudder") ? 1 - values.Rudder : values.Rudder,
    Throttles = reversed.Contains("throttle") ? [.. values.Throttles.Select(t => 1 - t)] : values.Throttles,
    Collective = reversed.Contains("collective") ? 1 - values.Collective : values.Collective,
  };

  private static ControlValues FromProfile(DcsState state, AircraftProfile profile, ControlValues raw)
  {
    var throttles = profile.Throttles.Length > 0 ? [.. profile.Throttles.Select((t, i) => t.Read(state) ?? raw.Throttles.ElementAtOrDefault(i))] : raw.Throttles;
    return new ControlValues(
      profile.Roll?.Read(state) ?? raw.Roll,
      profile.Pitch?.Read(state) ?? raw.Pitch,
      profile.Rudder?.Read(state) ?? raw.Rudder,
      throttles,
      profile.BrakeLeft?.Read(state) ?? raw.BrakeLeft,
      profile.BrakeRight?.Read(state) ?? raw.BrakeRight,
      profile.Collective?.Read(state) ?? (profile.Collective is null ? null : raw.Collective),
      profile.Collective is not null);
  }
}
