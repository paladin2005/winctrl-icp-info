using System.Text.RegularExpressions;

namespace IcpInfo;

internal abstract record CockpitAxis(double Low, double High)
{
  public abstract string Label { get; }

  public abstract double? Raw(DcsState state);

  public double? Read(DcsState state) => Raw(state) is { } value ? Normalize(value) : null;

  public (double At, double Position)? Knee { get; init; }

  public double Normalize(double value)
  {
    if (Knee is not { } knee) return Math.Clamp((value - Low) / (High - Low), 0, 1);
    var upper = (value - knee.At) / (High - knee.At);
    var position = upper >= 0
      ? knee.Position + upper * (1 - knee.Position)
      : knee.Position * (value - Low) / (knee.At - Low);
    return Math.Clamp(position, 0, 1);
  }
}

internal sealed record ArgAxis(int Arg, double Low, double High) : CockpitAxis(Low, High)
{
  public override string Label => $"arg {Arg}";

  public override double? Raw(DcsState state) => state.Args.TryGetValue(Arg, out var value) ? value : null;
}

internal sealed record ParamAxis(string Name, double Low, double High) : CockpitAxis(Low, High)
{
  public override string Label => $"param {Name}";

  public override double? Raw(DcsState state) => state.Params.TryGetValue(Name, out var value) ? value : null;
}

internal sealed record ConstantAxis(double Value) : CockpitAxis(0, 1)
{
  public override string Label => $"constant {Value}";

  public override double? Raw(DcsState state) => Value;
}

internal sealed record DedSource(int Indicator, string Module);

internal enum LampKind
{
  Indicator,
  Dimmer,
  Moving,
  ButtonLed,
}

internal sealed record PanelLamp(int Led, int Arg, LampKind Kind = LampKind.Indicator, double Threshold = 0.5, bool Inverted = false, string? Value = null);

internal sealed record ArgSwitch(int Arg, bool OnWhenHigh = true)
{
  public bool IsOn(double value) => OnWhenHigh ? value > 0.5 : value < 0.5;
}

internal sealed record StabilizerScale(CockpitAxis Axis, double Zero)
{
  public double? Read(DcsState state) => Axis.Read(state) is { } value ? 0.5 - 0.5 * (value - Zero) / Math.Max(Zero, 1 - Zero) : null;
}

internal sealed record AircraftProfile(string? ShortName, CockpitAxis? Roll, CockpitAxis? Pitch, CockpitAxis? Rudder, CockpitAxis[] Throttles, CockpitAxis? Collective, CockpitAxis? BrakeLeft, CockpitAxis? BrakeRight)
{
  public CockpitAxis? AfterburnerDetent { get; init; }

  public bool ShowsControllerStick { get; init; }

  public bool HasCockpitControls => Roll is not null || Pitch is not null;

  public IEnumerable<(string Role, CockpitAxis Axis)> Axes()
  {
    if (Roll is not null) yield return ("roll", Roll);
    if (Pitch is not null) yield return ("pitch", Pitch);
    if (Rudder is not null) yield return ("rudder", Rudder);
    for (var i = 0; i < Throttles.Length; i++) yield return (AppSettings.Throttles[i], Throttles[i]);
    if (Collective is not null) yield return ("collective", Collective);
    if (BrakeLeft is not null) yield return ("brakeLeft", BrakeLeft);
    if (BrakeRight is not null) yield return ("brakeRight", BrakeRight);
  }
}

internal sealed record TrimSources(CockpitAxis Roll, CockpitAxis Pitch, CockpitAxis Rudder);

internal static class AircraftProfiles
{
  public const string RightEngineRpm = "BASE_SENSOR_RIGHT_ENGINE_RPM";

  private static readonly ParamAxis StickRoll = new("BASE_SENSOR_STICK_ROLL_POS", -1, 1);
  private static readonly ParamAxis StickPitch = new("BASE_SENSOR_STICK_PITCH_POS", -1, 1);
  private static readonly ParamAxis RudderPedals = new("BASE_SENSOR_RUDDER_POS", -1, 1);
  private static readonly ParamAxis LeftThrottle = new("BASE_SENSOR_LEFT_THROTTLE_POS", 0, 1);
  private static readonly ParamAxis RightThrottle = new("BASE_SENSOR_RIGHT_THROTTLE_POS", 0, 1);
  private static readonly ParamAxis HeliCollective = new("BASE_SENSOR_HELI_COLLECTIVE", 0, 1);
  private static readonly ParamAxis NormedRoll = new("BASE_SENSOR_STICK_ROLL_NORMED", -1, 1);
  private static readonly ParamAxis NormedPitch = new("BASE_SENSOR_STICK_PITCH_NORMED", -1, 1);
  private static readonly ParamAxis NormedRudder = new("BASE_SENSOR_RUDDER_NORMED", -1, 1);
  private static readonly ParamAxis ResultingRoll = new("stickResultingRollPos", -1, 1);
  private static readonly ParamAxis ResultingPitch = new("stickResultingPitchPos", -1, 1);
  private static readonly ParamAxis ResultingRudder = new("rudderPedalsResultingPos", -1, 1);
  private static readonly ParamAxis ResultingThrottle = new("throttleResultingPos", 0, 1);
  private static readonly ParamAxis ExternalRoll = new("ExternalFM:HumanInfo:StickR", -1, 1);
  private static readonly ParamAxis ExternalPitch = new("ExternalFM:HumanInfo:StickP", -1, 1);
  private static readonly ParamAxis LeftBrakePedal = new("leftWheelBrakePedalPos", 0, 1);
  private static readonly ParamAxis RightBrakePedal = new("rightWheelBrakePedalPos", 0, 1);

  public static readonly TrimSources Trim = new(new ParamAxis("BASE_SENSOR_FFB_STICK_NEUTRAL_X", -1, 1), new ParamAxis("BASE_SENSOR_FFB_STICK_NEUTRAL_Y", -1, 1), new ParamAxis("BASE_SENSOR_FFB_PEDALS_NEUTRAL", -1, 1));

  private static readonly (Regex Name, int? Seat, AircraftProfile Profile)[] Profiles =
  [
    (Name("^FA-18C"), null, new AircraftProfile("FA-18C", Roll: new ArgAxis(74, -1, 1), Pitch: new ArgAxis(71, -1, 1), Rudder: new ArgAxis(500, -1, 1), Throttles: [new ArgAxis(104, 0.1, 1), new ArgAxis(105, 0.1, 1)], Collective: null, BrakeLeft: new ArgAxis(501, 0, 1), BrakeRight: new ArgAxis(502, 0, 1))),
    (Name("^F-5E"), null, new AircraftProfile("F-5E", Roll: new ArgAxis(71, -1, 1), Pitch: new ArgAxis(74, -0.29, 1) { Knee = (0, 0.5) }, Rudder: new ArgAxis(500, -1, 1), Throttles: [new ArgAxis(104, 0.1, 1) { Knee = (0.83, 0.7778) }, new ArgAxis(105, 0.1, 1) { Knee = (0.83, 0.7778) }], Collective: null, BrakeLeft: new ArgAxis(501, 0, 1), BrakeRight: new ArgAxis(502, 0, 1))),
    (Name("^F-86F"), null, new AircraftProfile("F-86F", Roll: new ArgAxis(71, -1, 1), Pitch: new ArgAxis(74, -1, 1), Rudder: new ArgAxis(500, -1, 1), Throttles: [new ArgAxis(104, 0, 1)], Collective: null, BrakeLeft: new ArgAxis(215, 0, 1), BrakeRight: new ArgAxis(216, 0, 1))),
    (Name("^MiG-15bis"), null, new AircraftProfile("MIG-15", Roll: new ArgAxis(192, -1, 1), Pitch: new ArgAxis(191, 1, -1), Rudder: new ArgAxis(211, -1, 1), Throttles: [new ArgAxis(205, 0, 1)], Collective: null, BrakeLeft: new ArgAxis(121, 0, 1), BrakeRight: new ArgAxis(122, 0, 1))),
    (Name("^MiG-21Bis"), null, new AircraftProfile("MIG-21", Roll: new ArgAxis(3, -0.8, 0.8), Pitch: new ArgAxis(2, -1, 1), Rudder: new ArgAxis(4, -1, 1), Throttles: [], Collective: null, BrakeLeft: new ArgAxis(426, 0, 1), BrakeRight: new ArgAxis(426, 0, 1))),
    (Name("^MosquitoFBMkVI"), null, new AircraftProfile("MOSQUITO", Roll: NormedRoll with { Low = 1, High = -1 }, Pitch: NormedPitch with { Low = 1, High = -1 }, Rudder: new ArgAxis(249, -1, 1), Throttles: [LeftThrottle, RightThrottle], Collective: null, BrakeLeft: new ArgAxis(86, 0, 0.65), BrakeRight: new ArgAxis(87, 0, 0.65))),
    (Name("^OH58D"), null, new AircraftProfile("OH-58D", Roll: new ArgAxis(2, -1, 1), Pitch: new ArgAxis(1, -1, 1), Rudder: new ArgAxis(53, -1, 1), Throttles: [new ArgAxis(8, 0, 1)], Collective: new ArgAxis(3, 0, 1), BrakeLeft: null, BrakeRight: null)),
    (Name("^SA342"), null, new AircraftProfile("SA342", Roll: new ArgAxis(71, -1, 1), Pitch: new ArgAxis(74, 1, -1), Rudder: new ArgAxis(266, -1, 1), Throttles: [new ArgAxis(557, 0, 1)], Collective: new ArgAxis(104, 0, 1), BrakeLeft: null, BrakeRight: null)),
    (Name("^SpitfireLFMkIX"), null, new AircraftProfile("SPITFIRE", Roll: NormedRoll with { Low = 1, High = -1 }, Pitch: NormedPitch with { Low = 1, High = -1 }, Rudder: new ArgAxis(10, -1, 1), Throttles: [LeftThrottle], Collective: null, BrakeLeft: new ArgAxis(19, 0, 0.61), BrakeRight: new ArgAxis(20, 0, 0.61))),
    (Name("^Su-25T"), null, new AircraftProfile("SU-25T", Roll: NormedRoll, Pitch: NormedPitch, Rudder: RudderPedals with { Low = -100, High = 100 }, Throttles: [LeftThrottle, RightThrottle], Collective: null, BrakeLeft: null, BrakeRight: null)),
    (Name("^Su-25"), null, new AircraftProfile("SU-25", Roll: NormedRoll, Pitch: NormedPitch, Rudder: RudderPedals with { Low = -100, High = 100 }, Throttles: [LeftThrottle, RightThrottle], Collective: null, BrakeLeft: null, BrakeRight: null)),
    (Name("^Su-33"), null, new AircraftProfile("SU-33", Roll: NormedRoll, Pitch: NormedPitch, Rudder: NormedRudder, Throttles: [LeftThrottle with { High = 0.92 }, RightThrottle with { High = 0.92 }], Collective: null, BrakeLeft: null, BrakeRight: null)),
    (Name("^F-4E"), 0, new AircraftProfile("F-4E", Roll: new ArgAxis(1, -1, 1), Pitch: new ArgAxis(2, -1, 1), Rudder: new ArgAxis(54, -1, 1), Throttles: [new ArgAxis(752, 0.2, 1) { Knee = (0.6, 0.83) }, new ArgAxis(753, 0.2, 1) { Knee = (0.6, 0.83) }], Collective: null, BrakeLeft: new ArgAxis(6, 0, 1), BrakeRight: new ArgAxis(7, 0, 1)) { ShowsControllerStick = true }),
    (Name("^Mirage-F1"), null, new AircraftProfile("MIRAGE F1", Roll: StickRoll with { Low = 1, High = -1 }, Pitch: StickPitch with { Low = 1, High = -1 }, Rudder: RudderPedals, Throttles: [LeftThrottle with { Low = 0.1294 }], Collective: null, BrakeLeft: LeftBrakePedal, BrakeRight: RightBrakePedal) { AfterburnerDetent = new ParamAxis("throttle_AB_detentPos", 0, 1) }),
    (Name("^AH-64D"), 0, new AircraftProfile("AH-64D", Roll: new ArgAxis(471, -1, 1), Pitch: new ArgAxis(470, -1, 1), Rudder: new ArgAxis(476, -1, 1), Throttles: [new ArgAxis(398, 0, 1), new ArgAxis(399, 0, 1)], Collective: new ArgAxis(474, 0, 1), BrakeLeft: new ArgAxis(480, 0, 1), BrakeRight: new ArgAxis(481, 0, 1))),
    (Name("^AH-64D"), 1, new AircraftProfile("AH-64D CPG", Roll: new ArgAxis(473, -1, 1), Pitch: new ArgAxis(472, -1, 1), Rudder: new ArgAxis(478, -1, 1), Throttles: [new ArgAxis(628, 0, 1), new ArgAxis(629, 0, 1)], Collective: new ArgAxis(475, 0, 1), BrakeLeft: new ArgAxis(482, 0, 1), BrakeRight: new ArgAxis(483, 0, 1))),
    (Name("^UH-1H"), null, new AircraftProfile("UH-1H", Roll: new ArgAxis(187, -1, 1), Pitch: new ArgAxis(186, -1, 1), Rudder: new ArgAxis(184, -1, 1), Throttles: [new ArgAxis(250, -1, 0.4)], Collective: new ArgAxis(200, 0, 1), BrakeLeft: null, BrakeRight: null)),
    (Name("^P-51D"), null, new AircraftProfile("P-51D", Roll: new ArgAxis(51, -1, 1), Pitch: new ArgAxis(50, -1, 1), Rudder: new ArgAxis(54, -1, 1), Throttles: [new ArgAxis(43, 0, 1)], Collective: null, BrakeLeft: new ArgAxis(55, 0, 1), BrakeRight: new ArgAxis(56, 0, 1))),
    (Name("^TF-51D"), null, new AircraftProfile("TF-51D", Roll: new ArgAxis(51, -1, 1), Pitch: new ArgAxis(50, -1, 1), Rudder: new ArgAxis(54, -1, 1), Throttles: [new ArgAxis(43, 0, 1)], Collective: null, BrakeLeft: new ArgAxis(55, 0, 1), BrakeRight: new ArgAxis(56, 0, 1))),
    (Name("^P-47D"), null, new AircraftProfile("P-47D", Roll: new ArgAxis(51, 1, -1), Pitch: new ArgAxis(50, 1, -1), Rudder: new ArgAxis(54, -1, 1), Throttles: [new ArgAxis(43, 0, 1)], Collective: null, BrakeLeft: null, BrakeRight: null)),
  ];

  private static readonly (Regex Name, int? Seat, ArgSwitch Switch)[] ParkingBrakes =
  [
    (Name("^AH-64D"), null, new(634)),
    (Name("^AV8BNA"), null, new(489, OnWhenHigh: false)),
    (Name("^CH-47F"), null, new(741)),
    (Name("^FA-18C"), null, new(240)),
    (Name("^Mi-24P"), null, new(736)),
    (Name("^Mi-8MT"), null, new(930)),
    (Name("^Mirage-F1BE"), 1, new(100, OnWhenHigh: false)),
    (Name("^Mirage-F1"), null, new(84, OnWhenHigh: false)),
    (Name("^P-47D"), null, new(162)),
    (Name("^(P|TF)-51D"), null, new(84)),
  ];

  private static readonly (Regex Name, DedSource Source)[] DedSources =
  [
    (Name("^F-16C"), new(6, "F-16C")),
  ];

  private static readonly GaugeScale K4FuelLitres = new([0, 100, 150, 200, 250, 300, 350, 400], [0, 0.07, 0.175, 0.31, 0.52, 0.73, 0.88, 1]);
  private static readonly GaugeScale F5FuelPounds = new([0, 2500], [0, 1]);
  private static readonly GaugeScale F86FuelPounds = new([0, 100, 500, 1000, 2000, 3000, 3200], [0, 0.012, 0.141, 0.31, 0.625, 0.938, 1]);
  private static readonly GaugeScale Mig15FuelLitres = new([-100, 0, 100, 200, 300, 400, 500, 600, 700, 800, 1050], [0, 0.047, 0.136, 0.22, 0.38, 0.52, 0.631, 0.755, 0.869, 0.921, 1]);
  private static readonly GaugeScale Mig21FuelLitres = new([0, 1000, 2000, 3000, 4000, 6000], [0, 0.173, 0.33, 0.485, 0.642, 1]);
  private static readonly GaugeScale MosquitoInnerGallons = new([-1, 0, 20, 60, 100, 120, 146, 160], [-1, 0, 0.197, 0.485, 0.741, 0.867, 0.94, 1]);
  private static readonly GaugeScale MosquitoOuterGallons = new([-1, 0, 10, 20, 30, 40, 59, 70], [-1, 0, 0.129, 0.329, 0.558, 0.774, 0.918, 1]);
  private static readonly GaugeScale MosquitoCentralGallons = new([-1, 0, 10, 20, 30, 40, 53, 60], [-1, 0, 0.123, 0.306, 0.505, 0.686, 0.887, 1]);
  private static readonly GaugeScale MosquitoLongRangeGallons = new([-1, 0, 5, 10, 20, 30, 50, 70], [-1, 0, 0.08, 0.183, 0.37, 0.524, 0.815, 1]);
  private static readonly GaugeScale P47MainGallons = new([0, 40, 100, 150, 175, 200, 225, 250, 264, 270], [0, 0.144, 0.347, 0.506, 0.599, 0.666, 0.753, 0.828, 0.877, 1]);
  private static readonly GaugeScale P47AuxGallons = new([0, 10, 25, 50, 75, 100], [0, 0.103, 0.254, 0.506, 0.756, 1]);
  private static readonly GaugeScale P51WingGallons = new([0, 5, 15, 30, 45, 60, 75, 92], [0, 0.2, 0.36, 0.52, 0.65, 0.77, 0.92, 1]);
  private static readonly GaugeScale P51FuselageGallons = new([0, 10, 20, 30, 40, 50, 60, 70, 80, 85], [0, 0.12, 0.28, 0.4, 0.51, 0.62, 0.72, 0.83, 0.96, 1]);
  private static readonly GaugeScale GazelleFuelLitres = new([0, 16.3, 32.3, 75.3, 129.8, 187.4, 243.3, 301.3, 372.2, 465.5, 500], [0.093, 0.15, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 0.932]);
  private static readonly GaugeScale HueyFuelPounds = new([0, 1580], [0, 1]);
  private static readonly GaugeScale CorsairFuelGallons = new([0, 20, 40, 60, 80, 100, 120, 160, 200, 230], [0, 0.11, 0.214, 0.284, 0.358, 0.48, 0.618, 0.761, 0.912, 1]);

  private static readonly UfcField[] UfcLayout =
  [
    new("UFC_ScratchPadString1Display", UfcFill.Whole, [0]),
    new("UFC_ScratchPadString2Display", UfcFill.Whole, [1]),
    new("UFC_ScratchPadNumberDisplay", UfcFill.Right, [2, 3, 4, 5, 6, 7, 8]),
    .. Enumerable.Range(0, 5).SelectMany(i => new UfcField[]
    {
      new($"UFC_OptionCueing{i + 1}", UfcFill.Whole, [9 + i * 5]),
      new($"UFC_OptionDisplay{i + 1}", UfcFill.Left, [10 + i * 5, 11 + i * 5, 12 + i * 5, 13 + i * 5]),
    }),
    new("UFC_Comm1Display", UfcFill.Pair, [34]),
    new("UFC_Comm2Display", UfcFill.Pair, [35]),
  ];

  private static readonly (Regex Name, int? Seat, UfcSource Source)[] UfcSources =
  [
    (Name("^FA-18C"), null, new(6, UfcLayout, state => state.Ufc, [])),
    (Name("^AH-64D"), null, new(null, UfcLayout, UfcPages.FuelShare(1140), [])),
    (Name("^A-10A"), null, new(null, UfcLayout, UfcPages.Fuel, [])),
    (Name("^F-15C"), null, new(null, UfcLayout, UfcPages.Fuel, [])),
    (Name("^MiG-29"), null, new(null, UfcLayout, UfcPages.Fuel, [])),
    (Name("^Su-25"), null, new(null, UfcLayout, UfcPages.Fuel, [])),
    (Name("^(Su-27|J-11A|Su-33)"), null, new(null, UfcLayout, UfcPages.Fuel, [])),
    (Name("^MosquitoFBMkVI"), null, new(null, UfcLayout, UfcPages.FuelGauges((92, MosquitoInnerGallons), (93, MosquitoInnerGallons), (96, MosquitoOuterGallons), (97, MosquitoOuterGallons), (94, MosquitoCentralGallons), (95, MosquitoLongRangeGallons)), [92, 93, 94, 95, 96, 97])),
    (Name("^Mirage-F1"), null, new(null, UfcLayout, UfcPages.FuelCounter((1146, 1000), (1147, 100), (1148, 10), (1149, 1)), [1146, 1147, 1148, 1149])),
    (Name("^A-10C"), null, new(null, UfcLayout, UfcPages.FuelShare(5029), [])),
    (Name("^F-16C"), null, new(null, UfcLayout, UfcPages.WithSpeedBrake(UfcPages.FuelCounter((730, 10000), (731, 1000), (732, 100))), [730, 731, 732], [UfcPages.SpeedBrakeParam])),
    (Name("^AV8BNA"), null, new(null, UfcLayout, UfcPages.FuelShare(3519.423), [])),
    (Name("^CH-47F"), null, new(null, UfcLayout, UfcPages.FuelShare(3891.2 * 0.785), [])),
    (Name("^Bf-109K-4"), null, new(null, UfcLayout, UfcPages.FuelGauge(K4FuelLitres, 33), [33])),
    (Name("^F-5E"), null, new(null, UfcLayout, UfcPages.FuelGauge(F5FuelPounds, 22, 23), [22, 23])),
    (Name("^F-86F"), null, new(null, UfcLayout, UfcPages.FuelGauge(F86FuelPounds, 22), [22])),
    (Name("^F4U-1D"), null, new(null, UfcLayout, UfcPages.FuelGauge(CorsairFuelGallons, 7), [7])),
    (Name("^FW-190"), null, new(null, UfcLayout, UfcPages.FuelTotal, [], [UfcPages.FuelTotalParam])),
    (Name("^Ka-50"), null, new(null, UfcLayout, UfcPages.FuelShare(1450), [])),
    (Name("^Mi-24P"), null, new(null, UfcLayout, UfcPages.FuelTotal, [], [UfcPages.FuelTotalParam])),
    (Name("^Mi-8MT"), null, new(null, UfcLayout, UfcPages.FuelTotal, [], [UfcPages.FuelTotalParam])),
    (Name("^OH58D"), null, new(null, UfcLayout, UfcPages.FuelTotal, [], [UfcPages.FuelTotalParam])),
    (Name("^P-47D"), null, new(null, UfcLayout, UfcPages.FuelGauges((109, P47MainGallons), (110, P47AuxGallons)), [109, 110])),
    (Name("^P-51D"), null, new(null, UfcLayout, UfcPages.FuelGauges((155, P51WingGallons), (156, P51WingGallons), (160, P51FuselageGallons)), [155, 156, 160])),
    (Name("^TF-51D"), null, new(null, UfcLayout, UfcPages.FuelGauge(P51WingGallons, 155, 156), [155, 156])),
    (Name("^SA342"), null, new(null, UfcLayout, UfcPages.FuelGauge(GazelleFuelLitres, 137), [137])),
    (Name("^SpitfireLFMkIX"), null, new(null, UfcLayout, UfcPages.FuelTotal, [], [UfcPages.FuelTotalParam])),
    (Name("^UH-1H"), null, new(null, UfcLayout, UfcPages.FuelGauge(HueyFuelPounds, 239), [239])),
    (Name("^MiG-15bis"), null, new(null, UfcLayout, UfcPages.FuelGauge(Mig15FuelLitres, 47), [47])),
    (Name("^MiG-21Bis"), null, new(null, UfcLayout, UfcPages.FuelGauge(Mig21FuelLitres, 52), [52])),
    (Name("^F-4E"), null, new(null, UfcLayout, UfcPages.FuelCounter((722, 10000), (721, 1000), (720, 100), (719, 10)), [722, 721, 720, 719])),
  ];

  private static readonly PanelLamp[] HornetPanelLamps =
  [
    new(PtoProtocol.GearHandleLight, 227, LampKind.Dimmer),
    new(4, 13),
    new(5, 414, Threshold: 0.01),
    new(6, 152),
    new(7, 154),
    new(8, 156),
    new(9, 160),
    new(10, 158),
    new(11, 162),
    new(12, 166),
    new(13, 164),
    new(14, 167),
    new(15, 165),
    new(16, 163),
    new(17, 294),
  ];

  private static readonly PanelLamp[] FlamingCliffsLamps =
  [
    Mech(4, "mcpwarn"),
    Mech(11, "flaps", threshold: 0.02),
    Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving),
    Mech(12, "gear", threshold: 0.98),
    Mech(15, "gear", threshold: 0.98),
    Mech(14, "gear", threshold: 0.98),
  ];

  private static readonly (Regex Name, int? Seat, PanelLamp[] Lamps)[] PanelLampSources =
  [
    (Name("^FA-18C"), null, HornetPanelLamps),
    (Name("^F-16C"), null, [new(PtoProtocol.GearHandleLight, 369, LampKind.Dimmer), new(4, 117), new(12, 350), new(15, 351), new(14, 352), new(17, 645)]),
    (Name("^A-10C"), null, [new(PtoProtocol.GearHandleLight, 737, LampKind.Dimmer), new(4, 404), new(12, 659), new(15, 660), new(14, 661), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^AV8BNA"), null, [new(PtoProtocol.GearHandleLight, 446, LampKind.Dimmer), new(4, 196), new(12, 463), new(15, 465), new(14, 467), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^JF-17"), null, [new(PtoProtocol.GearHandleLight, 107, LampKind.Dimmer)]),
    (Name("^M-2000C"), null, [new(PtoProtocol.GearHandleLight, 405, LampKind.Dimmer, Inverted: true)]),
    (Name("^A-10A"), null, FlamingCliffsLamps),
    (Name("^F-15C"), null, FlamingCliffsLamps),
    (Name("^MiG-29"), null, FlamingCliffsLamps),
    (Name("^Su-25"), null, FlamingCliffsLamps),
    (Name("^(Su-27|J-11A)"), null, FlamingCliffsLamps),
    (Name("^Su-33"), null, [.. FlamingCliffsLamps, Mech(17, "hook", threshold: 0.02)]),
    (Name("^Bf-109K-4"), null, [new(4, 135), Mech(11, "flaps", threshold: 0.02), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(15, 57), new(14, 58), Mech(12, "gear", threshold: 0.98)]),
    (Name("^CH-47F"), null, [new(4, 1394), new(4, 1392)]),
    (Name("^F-5E"), null, [new(PtoProtocol.GearHandleLight, 96, LampKind.Dimmer), new(4, 169), new(12, 54), new(15, 53), new(14, 55), new(11, 51, Threshold: 0.01), new(17, 90)]),
    (Name("^F-86F"), null, [new(PtoProtocol.GearHandleLight, 222, LampKind.Dimmer), new(4, 615), new(4, 616), Mech(12, "gear", threshold: 0.98), Mech(15, "gear", threshold: 0.98), Mech(14, "gear", threshold: 0.98), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^F4U-1D"), null, [Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 257, Threshold: 0.98), new(15, 457, Threshold: 0.98), new(14, 357, Threshold: 0.98), Mech(11, "flaps", threshold: 0.02), new(11, 107, Threshold: 0.02), new(17, 202, Threshold: -0.5)]),
    (Name("^FW-190"), null, [new(4, 100), new(4, 101), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(15, 69), new(14, 71), Mech(12, "gear", threshold: 0.98), new(11, 73), new(11, 74)]),
    (Name("^Ka-50"), null, [new(4, 44, LampKind.ButtonLed), new(PtoProtocol.GearHandleLight, 48, LampKind.Dimmer), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 64), new(15, 60), new(14, 62)]),
    (Name("^Mi-24P"), 0, [new(4, 151), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 230), new(15, 231), new(14, 229)]),
    (Name("^Mi-24P"), 1, [new(4, 151), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 684), new(15, 683), new(14, 685)]),
    (Name("^Mi-8MT"), null, [new(4, 74)]),
    (Name("^MiG-15bis"), null, [new(4, 135), new(PtoProtocol.GearHandleLight, 53, LampKind.Dimmer), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(15, 75), new(12, 77), new(14, 79), new(11, 59)]),
    (Name("^MiG-21Bis"), null, [new(4, 542), new(PtoProtocol.GearHandleLight, 520, LampKind.Dimmer), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 12), new(15, 13), new(14, 14), new(11, 521), new(11, 600, Threshold: 0.02)]),
    (Name("^Mirage-F1"), null, [new(4, 921), new(4, 923), new(PtoProtocol.GearHandleLight, 929, LampKind.Dimmer), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(15, 1090), new(12, 1092), new(14, 1093), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^MosquitoFBMkVI"), null, [new(4, 277), new(4, 278), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(15, 78), new(14, 80), Mech(12, "gear", threshold: 0.98), new(11, 81, Threshold: 0.02)]),
    (Name("^P-47D"), null, [new(4, 69), new(4, 59), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 80), new(15, 80), new(14, 80), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^(P-51D|TF-51D)"), null, [Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 80), new(15, 80), new(14, 80), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^SA342"), null, [new(4, 303)]),
    (Name("^SpitfireLFMkIX"), null, [new(4, 45), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(12, 49), new(15, 49), new(14, 49), Mech(11, "flaps", threshold: 0.02)]),
    (Name("^UH-1H"), null, [new(4, 277)]),
    (Name("^F-4E"), null, [new(PtoProtocol.GearHandleLight, 66, LampKind.Dimmer), Mech(PtoProtocol.GearHandleLight, "gear", LampKind.Moving), new(4, 218), new(12, 51, Threshold: 0.75), new(15, 52, Threshold: 0.75), new(14, 50, Threshold: 0.75), new(11, 226, Threshold: 0.02), new(17, 2578)]),
    (Name("^AH-64D"), 0, [new(4, 425), new(8, 407), new(7, 408), new(10, 409), new(9, 410)]),
    (Name("^AH-64D"), 1, [new(4, 808), new(8, 430), new(7, 431), new(10, 432), new(9, 433)]),
  ];

  private static readonly (Regex Name, double Position)[] AfterburnerMarks =
  [
    (Name("^FA-18"), 0.77),
    (Name("^F-5E"), 0.83),
    (Name("^F-16C"), 0.775),
    (Name("^F-4E"), 0.6),
    (Name("^MiG-29"), 0.67),
    (Name("^(Su-27|J-11A|Su-33)"), 0.75),
    (Name("^MosquitoFBMkVI"), 0.75),
  ];

  private static readonly (Regex Name, StabilizerScale Scale)[] StabilizerTrims =
  [
    (Name("^Bf-109K-4"), new(new ArgAxis(162, -1, 1), 36.0 / 43)),
  ];

  private static readonly Regex Helicopters = Name("^(UH-1H|Mi-8|Mi-24|Ka-50|AH-64|SA342|CH-47|OH-58|UH-60)");
  private static readonly Regex[] HiddenBrakes = [Name("^MiG-29"), Name("^Su-25"), Name("^OH58D"), Name("^SA342"), Name("^UH-1H")];
  private static readonly Regex[] MetricAircraft = [Name("^MiG-"), Name("^Su-"), Name("^Ka-"), Name("^Mi-"), Name("^Yak-"), Name("^L-39"), Name("^J-11"), Name("^Bf-109"), Name("^FW-190"), Name("^I-16"), Name("^An-"), Name("^Il-"), Name("^Tu-")];
  private static readonly Regex[] MphAircraft = [Name("^P-51"), Name("^TF-51"), Name("^P-47"), Name("^Spitfire"), Name("^Mosquito")];

  public static AircraftProfile? Find(string? aircraft, int seat) => First(Profiles, aircraft, seat);

  public const string DefaultFamily = "base sensors";

  public static AircraftProfile Generic(string? aircraft, bool twin, string family = DefaultFamily)
  {
    var source = DisplayFamilies(twin).FirstOrDefault(f => f.Family == family).Profile ?? DisplayFamilies(twin).First().Profile;
    return source with
    {
      Collective = aircraft is not null && Helicopters.IsMatch(aircraft) ? HeliCollective : null,
      BrakeLeft = LeftBrakePedal,
      BrakeRight = RightBrakePedal,
      AfterburnerDetent = new ParamAxis("throttle_AB_detentPos", 0, 1),
    };
  }

  public static IEnumerable<(string Family, AircraftProfile Profile)> DisplayFamilies(bool twin) =>
  [
    (DefaultFamily, new AircraftProfile(null, NormedRoll, NormedPitch, NormedRudder, twin ? [LeftThrottle, RightThrottle] : [LeftThrottle], null, null, null)),
    ("resulting", new AircraftProfile(null, ResultingRoll, ResultingPitch, ResultingRudder, [ResultingThrottle], null, null, null)),
    ("external FM", new AircraftProfile(null, ExternalRoll, ExternalPitch, null, [], null, null, null)),
  ];

  public static IEnumerable<(string Family, AircraftProfile Profile)> GenericFamilies(bool twin) =>
  [
    .. DisplayFamilies(twin),
    ("base sensors pos", new AircraftProfile(null, StickRoll, StickPitch, RudderPedals, [], null, null, null)),
    ("brake pedals", new AircraftProfile(null, null, null, null, [], null, LeftBrakePedal, RightBrakePedal)),
  ];

  public static ArgSwitch? ParkingBrake(string? aircraft, int seat) => First(ParkingBrakes, aircraft, seat);

  public static StabilizerScale? StabilizerTrim(string? aircraft)
  {
    if (string.IsNullOrWhiteSpace(aircraft)) return null;
    foreach (var (name, scale) in StabilizerTrims)
    {
      if (name.IsMatch(aircraft)) return scale;
    }

    return null;
  }

  public static DedSource? Ded(string? aircraft)
  {
    if (string.IsNullOrWhiteSpace(aircraft)) return null;
    foreach (var (name, source) in DedSources)
    {
      if (name.IsMatch(aircraft)) return source;
    }

    return null;
  }

  public static UfcSource? Ufc(string? aircraft, int seat) => First(UfcSources, aircraft, seat);

  public static PanelLamp[]? PanelLamps(string? aircraft, int seat) => First(PanelLampSources, aircraft, seat);

  private static PanelLamp Mech(int led, string value, LampKind kind = LampKind.Indicator, double threshold = 0.5) => new(led, 0, kind, threshold, Value: value);

  public static bool HidesBrakes(string? aircraft) => aircraft is not null && HiddenBrakes.Any(r => r.IsMatch(aircraft));

  public static double? AfterburnerMark(string? aircraft)
  {
    if (string.IsNullOrWhiteSpace(aircraft)) return null;
    foreach (var (name, position) in AfterburnerMarks)
    {
      if (name.IsMatch(aircraft)) return position;
    }

    return null;
  }

  public static List<int> Args(string? aircraft, int seat)
  {
    var args = new List<int>();
    if (Find(aircraft, seat) is { } profile) args.AddRange(profile.Axes().Select(a => a.Axis).OfType<ArgAxis>().Select(a => a.Arg));
    if (ParkingBrake(aircraft, seat) is { } parking) args.Add(parking.Arg);
    if (StabilizerTrim(aircraft)?.Axis is ArgAxis stabilizer) args.Add(stabilizer.Arg);
    return [.. args.Distinct()];
  }

  public static List<string> Params(string? aircraft, int seat, bool checks = false)
  {
    var names = new List<string>();
    if (Find(aircraft, seat) is { } profile)
    {
      names.AddRange(profile.Axes().Select(a => a.Axis).OfType<ParamAxis>().Select(a => a.Name));
      if (profile.AfterburnerDetent is ParamAxis detent) names.Add(detent.Name);
    }

    names.AddRange((checks ? GenericFamilies(twin: true) : DisplayFamilies(twin: true)).SelectMany(f => f.Profile.Axes()).Select(a => a.Axis).OfType<ParamAxis>().Select(a => a.Name));
    names.AddRange([LeftBrakePedal.Name, RightBrakePedal.Name, "throttle_AB_detentPos"]);
    if (StabilizerTrim(aircraft)?.Axis is ParamAxis stabilizer) names.Add(stabilizer.Name);
    names.AddRange([HeliCollective.Name, RightEngineRpm]);
    names.AddRange(new[] { Trim.Roll, Trim.Pitch, Trim.Rudder }.OfType<ParamAxis>().Select(a => a.Name));
    return [.. names.Distinct()];
  }

  public static string ShortName(string aircraft, int seat) => Find(aircraft, seat)?.ShortName ?? aircraft.Split('_')[0];

  public static UnitSystem NativeUnits(string? aircraft)
  {
    if (string.IsNullOrWhiteSpace(aircraft)) return UnitSystem.Imperial;
    if (MetricAircraft.Any(r => r.IsMatch(aircraft))) return UnitSystem.Metric;
    if (MphAircraft.Any(r => r.IsMatch(aircraft))) return UnitSystem.ImperialMph;
    return UnitSystem.Imperial;
  }

  private static T? First<T>((Regex Name, int? Seat, T Value)[] table, string? aircraft, int seat) where T : class
  {
    if (string.IsNullOrWhiteSpace(aircraft)) return null;
    foreach (var (name, entrySeat, value) in table)
    {
      if (name.IsMatch(aircraft) && (entrySeat is null || entrySeat == seat)) return value;
    }

    return null;
  }

  private static Regex Name(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
