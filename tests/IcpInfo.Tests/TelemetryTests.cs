namespace IcpInfo.Tests;

public class TelemetryTests
{
  private const string Hornet = "icpinfo 1\naircraft FA-18C_hornet\nseat 0.0000\nias 180.0000\ntas 200.0000\nalt 3048.0000\nhdg 4.7124\ng 4.5000\naoa 0.1484\nvs -5.0800\nfuel 4536.0000\nrpm1 98.0000\nrpm2 97.0000\ngear 1.0000\nflaps 0.5000\nclock 50700.0000\nargs 71:0.2500 74:-1.0000 104:0.7500";

  [Fact]
  public void StateIsParsed()
  {
    var state = DcsState.Parse(Hornet)!;

    Assert.Equal("FA-18C_hornet", state.Aircraft);
    Assert.Equal(0, state.Seat);
    Assert.Equal(180, state.Value("ias"));
    Assert.Equal(0.25, state.Args[71]);
    Assert.Equal(-1, state.Args[74]);
    Assert.False(state.Stopped);
  }

  [Theory]
  [InlineData("hello")]
  [InlineData("")]
  public void ForeignPacketsAreIgnored(string text)
  {
    Assert.Null(DcsState.Parse(text));
  }

  [Fact]
  public void IdleAndStopMeanNoAircraft()
  {
    Assert.Null(DcsState.Parse("icpinfo 1\nidle")!.Aircraft);
    Assert.True(DcsState.Parse("icpinfo 1\nstop")!.Stopped);
  }

  [Theory]
  [InlineData("ias", "IAS     350")]
  [InlineData("tas", "TAS     389")]
  [InlineData("alt", "ALT   10000")]
  [InlineData("hdg", "HDG    270^")]
  [InlineData("g", "G      +4.5")]
  [InlineData("aoa", "AOA     8.5")]
  [InlineData("vs", "VS    -1000")]
  [InlineData("fuel", "FUEL  10000")]
  [InlineData("rpm", "RPM   98/97")]
  [InlineData("gear", "GEAR   DOWN")]
  [InlineData("flaps", "FLAP    50%")]
  [InlineData("time", "TIME  14:05")]
  [InlineData("mach", "M        --")]
  public void LinesUseImperialUnits(string key, string expected)
  {
    Assert.Equal(expected, TelemetryText.Line(key, DcsState.Parse(Hornet)!, UnitSystem.Imperial, 11));
  }

  [Fact]
  public void MetricUnits()
  {
    var state = DcsState.Parse(Hornet)!;

    Assert.Equal("IAS     648", TelemetryText.Line("ias", state, UnitSystem.Metric, 11));
    Assert.Equal("ALT    3048", TelemetryText.Line("alt", state, UnitSystem.Metric, 11));
    Assert.Equal("VS     -5.1", TelemetryText.Line("vs", state, UnitSystem.Metric, 11));
    Assert.Equal("FUEL   4536", TelemetryText.Line("fuel", state, UnitSystem.Metric, 11));
  }

  [Fact]
  public void NameIsShortAndMarkedWhenTheCockpitIsUnknown()
  {
    var state = DcsState.Parse(Hornet)!;
    var unknown = DcsState.Parse("icpinfo 1\naircraft F-14B")!;

    Assert.Equal("FA-18C", TelemetryText.Name(state, false, 11));
    Assert.Equal("F-14B *", TelemetryText.Name(unknown, true, 11));
  }

  [Theory]
  [InlineData("MiG-21Bis", "KilometersPerHour", "Meters")]
  [InlineData("Ka-50_3", "KilometersPerHour", "Meters")]
  [InlineData("Bf-109K-4", "KilometersPerHour", "Meters")]
  [InlineData("P-51D-30-NA", "MilesPerHour", "Feet")]
  [InlineData("FA-18C_hornet", "Knots", "Feet")]
  [InlineData("Mirage-F1EE", "Knots", "Feet")]
  public void AutoUnitsFollowTheAircraft(string aircraft, string speed, string altitude)
  {
    var units = UnitSystem.For(new UnitSettings(), aircraft);

    Assert.Equal(speed, units.Speed.ToString());
    Assert.Equal(altitude, units.Altitude.ToString());
  }

  [Fact]
  public void ChosenUnitsWin()
  {
    var units = UnitSystem.For(new UnitSettings { Speed = "kmh", Fuel = "kg" }, "FA-18C_hornet");

    Assert.Equal(SpeedUnit.KilometersPerHour, units.Speed);
    Assert.Equal(AltitudeUnit.Feet, units.Altitude);
    Assert.Equal(FuelUnit.Kilograms, units.Fuel);
  }

  [Fact]
  public void HornetControlsComeFromItsCockpit()
  {
    var state = DcsState.Parse(Hornet)!;
    var raw = new ControlValues(0.5, 0.5, 0.3, [0.1], 0.9, 0.8, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(0.625, values.Pitch);
    Assert.Equal(0, values.Roll);
    Assert.Equal(0.3, values.Rudder);
    Assert.Equal(2, values.Throttles.Length);
    Assert.Equal(0.7222, values.Throttles[0]!.Value, 4);
    Assert.False(values.ShowCollective);
    Assert.Null(values.ParkingBrake);
    Assert.Contains(71, AircraftProfiles.Args("FA-18C_hornet", 0));
    Assert.Contains(240, AircraftProfiles.Args("FA-18C_hornet", 0));
  }

  [Fact]
  public void ParkingBrakeComesFromItsHandle()
  {
    var set = DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet\nargs 240:1.0000")!;
    var released = DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet\nargs 240:0.0000")!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    Assert.True(DcsControls.Read(set, raw).ParkingBrake);
    Assert.False(DcsControls.Read(released, raw).ParkingBrake);
  }

  [Fact]
  public void UnknownCockpitKeepsTheControllersButShowsTheParkingBrake()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft Mirage-F1EE\nargs 84:0.0000")!;
    var raw = new ControlValues(0.2, 0.3, 0.4, [0.5], 0.6, 0.7, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.False(DcsControls.UsesCockpit(state));
    Assert.Equal(0.2, values.Roll);
    Assert.True(values.ParkingBrake);
    Assert.Equal("MIRAGE F1 *", TelemetryText.Name(state, true, 11));
  }

  [Fact]
  public void MirageUsesDcsBaseSensorsAndItsBrakePedals()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft Mirage-F1EE\nparams BASE_SENSOR_STICK_ROLL_POS:0.5000 BASE_SENSOR_STICK_PITCH_POS:-1.0000 BASE_SENSOR_LEFT_THROTTLE_POS:0.1294 leftWheelBrakePedalPos:1.0000 BASE_SENSOR_FFB_STICK_NEUTRAL_Y:0.1613")!;
    var raw = new ControlValues(0.2, 0.3, 0.4, [0.5], 0.6, 0.7, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.True(DcsControls.UsesCockpit(state));
    Assert.Equal(0.25, values.Roll);
    Assert.Equal(1, values.Pitch);
    Assert.Equal(0, values.Throttles.Single());
    Assert.Equal(1, values.BrakeLeft);
    Assert.Equal(0.7, values.BrakeRight);
    Assert.Equal(0.58065, values.TrimPitch!.Value, 4);
    Assert.Equal(0.5, values.TrimRoll ?? 0.5);
    Assert.Equal("MIRAGE F1", TelemetryText.Name(state, false, 11));
  }

  [Fact]
  public void TelemetryShowsTheAircraftsAfterburnerDetentInsteadOfThePhysicalOnes()
  {
    var mirage = DcsState.Parse("icpinfo 1NLaircraft Mirage-F1EENLparams throttle_AB_detentPos:0.5889".Replace("NL", "\n"))!;
    var hornet = DcsState.Parse("icpinfo 1NLaircraft FA-18C_hornet".Replace("NL", "\n"))!;
    var unknown = DcsState.Parse("icpinfo 1NLaircraft A-10A".Replace("NL", "\n"))!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    Assert.Equal(0.5278, DcsControls.Read(mirage, raw).Detents!.Single(), 4);
    Assert.Equal(0.7444, DcsControls.Read(hornet, raw).Detents!.Single(), 4);
    Assert.Empty(DcsControls.Read(unknown, raw).Detents!);
    Assert.Equal(0.7778, DcsControls.Read(DcsState.Parse("icpinfo 1\naircraft F-5E-3")!, raw).Detents!.Single(), 4);
    Assert.Null(raw.Detents);
    Assert.Equal(0.83, DcsControls.Read(DcsState.Parse("icpinfo 1" + (char)10 + "aircraft F-4E-45MC")!, raw).Detents!.Single(), 4);
    Assert.Equal(0.75, DcsControls.Read(DcsState.Parse("icpinfo 1\naircraft J-11A\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.1000 BASE_SENSOR_LEFT_THROTTLE_POS:0.5000")!, raw).Detents!.Single(), 4);
    Assert.Equal(0.67, DcsControls.Read(DcsState.Parse("icpinfo 1\naircraft MiG-29S\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.1000 BASE_SENSOR_LEFT_THROTTLE_POS:0.5000")!, raw).Detents!.Single(), 4);
    Assert.Contains("throttle_AB_detentPos", AircraftProfiles.Params("Mirage-F1CE", 0));
  }

  [Fact]
  public void AnyAircraftWithBaseSensorsGetsTheGenericProfile()
  {
    var jet = DcsState.Parse("icpinfo 1\naircraft F-14B\nrpm2 64.0000\nparams BASE_SENSOR_STICK_ROLL_NORMED:-1.0000 BASE_SENSOR_STICK_PITCH_NORMED:0.0000 BASE_SENSOR_RUDDER_NORMED:0.0000 BASE_SENSOR_LEFT_THROTTLE_POS:0.2000 BASE_SENSOR_RIGHT_THROTTLE_POS:0.3000")!;
    var helicopter = DcsState.Parse("icpinfo 1\naircraft Mi-8MT\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.0000 BASE_SENSOR_HELI_COLLECTIVE:0.4000")!;
    var raw = new ControlValues(0.9, 0.9, 0.9, [0.9], null, null, null, false);

    var jetValues = DcsControls.Read(jet, raw, DcsControls.ShowsTwinEngines(jet));
    var helicopterValues = DcsControls.Read(helicopter, raw);

    Assert.True(DcsControls.UsesCockpit(jet));
    Assert.Equal(0, jetValues.Roll);
    Assert.Equal(new double?[] { 0.2, 0.3 }, jetValues.Throttles);
    Assert.False(jetValues.ShowCollective);
    Assert.True(helicopterValues.ShowCollective);
    Assert.Equal(0.4, helicopterValues.Collective);
    Assert.Single(helicopterValues.Throttles);
  }

  [Fact]
  public void ModulesWithoutBaseSensorsUseTheFamilyThatMoves()
  {
    var f5 = DcsState.Parse("icpinfo 1NLaircraft Test-Module-1NLparams BASE_SENSOR_STICK_ROLL_POS:0.0000 BASE_SENSOR_STICK_PITCH_POS:0.0000 BASE_SENSOR_LEFT_THROTTLE_POS:0.0000 stickResultingRollPos:0.5000 stickResultingPitchPos:0.0000 throttleResultingPos:0.4000 leftWheelBrakePedalPos:0.3000 ExternalFM:HumanInfo:StickP:-1.0000".Replace("NL", "\n"))!;
    var raw = new ControlValues(0.9, 0.9, 0.9, [0.9], 0.9, 0.9, null, false);

    var family = DcsControls.MovingFamily(f5);
    var values = DcsControls.Read(f5, raw, false, family!);

    Assert.Equal("resulting", family);
    Assert.Equal(0.75, values.Roll);
    Assert.Equal(0.5, values.Pitch);
    Assert.Equal(0.4, values.Throttles.Single());
    Assert.Equal(0.3, values.BrakeLeft);
    Assert.Equal(-1, f5.Params["ExternalFM:HumanInfo:StickP"]);
    Assert.Contains("ExternalFM:HumanInfo:StickR", AircraftProfiles.Params("F-5E-3", 0));
  }

  [Fact]
  public void F5UsesItsCockpitArgumentsWithIdleAsZero()
  {
    var state = DcsState.Parse("icpinfo 1NLaircraft F-5E-3NLargs 71:1.0000 74:1.0000 104:0.1000 105:1.0000".Replace("NL", "\n"))!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(1, values.Roll);
    Assert.Equal(1, values.Pitch);
    Assert.Equal(new double?[] { 0, 1 }, values.Throttles);
    Assert.Contains(74, AircraftProfiles.Args("F-5E-3", 0));
  }

  [Theory]
  [InlineData("F-86F_FC", "args 71:1.0000 74:1.0000 500:-1.0000 104:0.5000 215:0.3000", 1, 1, 0, 0.5, 0.3)]
  [InlineData("MiG-15bis_FC", "args 192:1.0000 191:-1.0000 211:-1.0000 205:0.5000 121:0.3000", 1, 1, 0, 0.5, 0.3)]
  public void TheFlamingCliffsSabreAndMigUseTheirCockpitArguments(string aircraft, string args, double roll, double pitch, double rudder, double throttle, double brake)
  {
    var state = DcsState.Parse($"icpinfo 1\naircraft {aircraft}\n{args}")!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(roll, values.Roll);
    Assert.Equal(pitch, values.Pitch);
    Assert.Equal(rudder, values.Rudder);
    Assert.Equal(throttle, values.Throttles.Single());
    Assert.Equal(brake, values.BrakeLeft);
  }

  [Fact]
  public void TheMosquitoReversesItsGenericStickAndReadsItsRudderAndBrakesFromTheCockpit()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft MosquitoFBMkVI\nparams BASE_SENSOR_STICK_ROLL_NORMED:1.0000 BASE_SENSOR_STICK_PITCH_NORMED:-1.0000 BASE_SENSOR_LEFT_THROTTLE_POS:0.5000 BASE_SENSOR_RIGHT_THROTTLE_POS:0.6000\nargs 249:1.0000 86:0.6500 87:0.3250")!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(0, values.Roll);
    Assert.Equal(1, values.Pitch);
    Assert.Equal(1, values.Rudder);
    Assert.Equal([0.5, 0.6], values.Throttles);
    Assert.Equal(1, values.BrakeLeft!.Value, 4);
    Assert.Equal(0.5, values.BrakeRight!.Value, 4);
    Assert.Equal(0.75, values.Detents!.Single(), 4);
  }

  [Fact]
  public void TheKiowaReadsItsCyclicPedalsAndCollectiveFromTheCockpit()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft OH58D\nargs 1:-1.0000 2:1.0000 3:0.4000 8:1.0000 53:-0.4000")!;
    var raw = new ControlValues(null, null, 0.3, [null], 0.6, 0.4, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(1, values.Roll);
    Assert.Equal(0, values.Pitch);
    Assert.Equal(0.4, values.Collective);
    Assert.True(values.ShowCollective);
    Assert.Equal(0.3, values.Rudder!.Value, 4);
    Assert.Null(values.BrakeLeft);
  }

  [Fact]
  public void TheSpitfireHasOneThrottleAndReadsItsRudderAndBrakesFromTheCockpit()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft SpitfireLFMkIXCW\nparams BASE_SENSOR_STICK_ROLL_NORMED:-1.0000 BASE_SENSOR_STICK_PITCH_NORMED:1.0000 BASE_SENSOR_LEFT_THROTTLE_POS:0.7000 BASE_SENSOR_RIGHT_THROTTLE_POS:0.7000\nargs 10:1.0000 19:0.6100 20:0.0000")!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(1, values.Roll);
    Assert.Equal(0, values.Pitch);
    Assert.Equal(1, values.Rudder);
    Assert.Equal([0.7], values.Throttles);
    Assert.Equal(1, values.BrakeLeft!.Value, 4);
    Assert.Equal(0, values.BrakeRight);
  }

  [Fact]
  public void TheSu33ThrottleReachesFullAtItsOwnTopAndKeepsYourToeBrakes()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft Su-33\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.2000 BASE_SENSOR_LEFT_THROTTLE_POS:0.9200 BASE_SENSOR_RIGHT_THROTTLE_POS:0.4600 leftWheelBrakePedalPos:0.0000")!;
    var raw = new ControlValues(null, null, null, [null], 0.6, 0.4, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(1, values.Throttles[0]!.Value, 4);
    Assert.Equal(0.5, values.Throttles[1]!.Value, 4);
    Assert.Equal(0.6, values.BrakeLeft);
    Assert.Equal(0.75 / 0.92, values.Detents!.Single(), 4);
  }

  [Theory]
  [InlineData("Su-25")]
  [InlineData("Su-25T")]
  public void TheSu25ReadsItsRudderFromThePositionParamInPercent(string aircraft)
  {
    var state = DcsState.Parse($"icpinfo 1\naircraft {aircraft}\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.2000 BASE_SENSOR_RUDDER_NORMED:0.0000 BASE_SENSOR_RUDDER_POS:-50.0000")!;
    var raw = new ControlValues(null, null, 0.9, [null], 0.6, 0.4, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(0.25, values.Rudder!.Value, 4);
    Assert.Equal(0.6, values.Roll!.Value, 4);
    Assert.Null(values.BrakeLeft);
  }

  [Fact]
  public void TheMig21DrawsItsStickFromTheCockpitAndItsThrottleFromYourController()
  {
    var state = DcsState.Parse("icpinfo 1NLaircraft MiG-21BisNLargs 2:1.0000 3:-0.8000 4:0.0000 381:1.0000 426:0.5000".Replace("NL", "\n"))!;
    var raw = new ControlValues(null, null, null, [0.7], null, null, null, false);

    var values = DcsControls.Read(state, raw);

    Assert.Equal(1, values.Pitch);
    Assert.Equal(0, values.Roll);
    Assert.Equal(0.5, values.Rudder);
    Assert.Equal([0.7], values.Throttles);
    Assert.Equal(0.5, values.BrakeLeft);
    Assert.Equal(0.5, values.BrakeRight);
  }

  [Theory]
  [InlineData(0.2, 0)]
  [InlineData(0.4, 0.415)]
  [InlineData(0.6, 0.83)]
  [InlineData(0.8, 0.915)]
  [InlineData(1.0, 1)]
  public void F4ThrottleReachesTheAfterburnerMarkAtItsMilitaryGate(double arg, double expected)
  {
    var throttle = (ArgAxis)AircraftProfiles.Find("F-4E-45MC", 0)!.Throttles[0];

    Assert.Equal(expected, throttle.Normalize(arg), 4);
  }

  [Theory]
  [InlineData(-0.29, 0)]
  [InlineData(-0.145, 0.25)]
  [InlineData(0, 0.5)]
  [InlineData(0.5, 0.75)]
  [InlineData(1, 1)]
  public void AsymmetricStickTravelMapsEachSideToItsEnd(double arg, double expected)
  {
    Assert.Equal(expected, new ArgAxis(74, -0.29, 1) { Knee = (0, 0.5) }.Normalize(arg), 4);
  }

  [Theory]
  [InlineData("MiG-29A")]
  [InlineData("MiG-29S")]
  [InlineData("OH58D")]
  [InlineData("SA342L")]
  [InlineData("Su-25T")]
  [InlineData("UH-1H")]
  public void AircraftWithoutReadableBrakesDrawNone(string aircraft)
  {
    var state = DcsState.Parse($"icpinfo 1\naircraft {aircraft}\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.2000 leftWheelBrakePedalPos:0.0000")!;
    var raw = new ControlValues(null, null, null, [null], 0.6, 0.4, null, false);

    var values = DcsControls.Read(state, raw, brakesMove: false);

    Assert.Null(values.BrakeLeft);
    Assert.Null(values.BrakeRight);
  }

  [Fact]
  public void FlamingCliffsBrakesFallBackToTheControllersWhenTheirParamsNeverMove()
  {
    var a10 = DcsState.Parse("icpinfo 1NLaircraft A-10ANLparams BASE_SENSOR_STICK_ROLL_NORMED:0.2000 leftWheelBrakePedalPos:0.0000 rightWheelBrakePedalPos:0.0000".Replace("NL", "\n"))!;
    var raw = new ControlValues(null, null, null, [null], 0.6, 0.4, null, false);

    Assert.False(DcsControls.BrakesMove(a10));
    Assert.Equal(0.6, DcsControls.Read(a10, raw, brakesMove: false).BrakeLeft);
    Assert.Equal(0, DcsControls.Read(a10, raw, brakesMove: true).BrakeLeft);
  }

  [Fact]
  public void F4ShowsTheControllerStickAsASecondMarkerAndIgnoresItsPinnedTrim()
  {
    var f4 = DcsState.Parse("icpinfo 1NLaircraft F-4E-45MCNLargs 1:0.0000 2:0.0000NLparams BASE_SENSOR_FFB_STICK_NEUTRAL_Y:-1.0000".Replace("NL", ((char)10).ToString()))!;
    var hornet = DcsState.Parse("icpinfo 1NLaircraft FA-18C_hornetNLargs 74:0.0000".Replace("NL", ((char)10).ToString()))!;
    var raw = new ControlValues(0.9, 0.1, null, [null], null, null, null, false);

    var values = DcsControls.Read(f4, raw);

    Assert.Equal(0.5, values.Roll);
    Assert.Equal(0.9, values.InputRoll);
    Assert.Equal(0.1, values.InputPitch);
    Assert.Null(values.TrimPitch);
    Assert.Null(DcsControls.Read(hornet, raw).InputRoll);
  }

  [Theory]
  [InlineData("0.6744", 0.5)]
  [InlineData("-1.0000", 1.0)]
  [InlineData("1.0000", 0.4028)]
  public void Bf109ShowsItsStabilizerTrimFromTheCentre(string arg, double expected)
  {
    var k4 = DcsState.Parse("icpinfo 1" + (char)10 + "aircraft Bf-109K-4" + (char)10 + "args 162:" + arg)!;
    var hornet = DcsState.Parse("icpinfo 1" + (char)10 + "aircraft FA-18C_hornet" + (char)10 + "args 162:" + arg)!;
    var raw = new ControlValues(null, null, null, [null], null, null, null, false);

    Assert.Equal(expected, DcsControls.Read(k4, raw).StabilizerTrim!.Value, 3);
    Assert.Null(DcsControls.Read(hornet, raw).StabilizerTrim);
    Assert.Contains(162, AircraftProfiles.Args("Bf-109K-4", 0));
  }

  [Fact]
  public void CheckOnlyParamsAreRequestedOnlyForChecks()
  {
    Assert.DoesNotContain("BASE_SENSOR_STICK_ROLL_POS", AircraftProfiles.Params("F-14B", 0));
    Assert.Contains("BASE_SENSOR_STICK_ROLL_POS", AircraftProfiles.Params("F-14B", 0, checks: true));
    Assert.Contains("BASE_SENSOR_STICK_ROLL_POS", AircraftProfiles.Params("Mirage-F1EE", 0));
    Assert.Contains("leftWheelBrakePedalPos", AircraftProfiles.Params("F-14B", 0));
  }

  [Fact]
  public void ParamsAreParsedAndRequested()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft F-14B\nparams BASE_SENSOR_STICK_ROLL_POS:-0.2500 stickOwnSeatRollPos:0.1000")!;

    Assert.Equal(-0.25, state.Params["BASE_SENSOR_STICK_ROLL_POS"]);
    Assert.Contains("BASE_SENSOR_FFB_STICK_NEUTRAL_X", AircraftProfiles.Params("F-14B", 0));
    Assert.Contains("leftWheelBrakePedalPos", AircraftProfiles.Params("Mirage-F1EE", 0));
  }

  [Fact]
  public void ProbePacketsAreParsed()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft Mirage-F1EE\nprobing 1\nprobe 11:0.5000 12:-0.3000")!;

    Assert.True(state.Probing);
    Assert.Equal(-0.3, state.Probe[12]);
    Assert.Empty(state.Args);
  }

  [Fact]
  public void DiscoveryFindsTheArgumentThatFollowsTheController()
  {
    var recorder = new ProbeRecorder("Mirage-F1EE seat 0");
    var random = new Random(7);
    for (var i = 0; i <= 100; i++)
    {
      var roll = i / 100.0;
      recorder.Add(new Dictionary<int, double> { [12] = 1 - 2 * roll, [300] = random.NextDouble(), [301] = 0.25 }, role => role == "roll" ? roll : null);
    }

    var line = recorder.Report().Single(l => l.Contains(" roll:"));

    Assert.StartsWith("Discover Mirage-F1EE seat 0 roll: arg 12 r -1.00 seen -1.00 to 1.00", line);
    Assert.DoesNotContain("arg 301", line);
    var others = recorder.Report().Single(l => l.Contains(" other "));
    Assert.Contains("arg 300", others);
    Assert.DoesNotContain("arg 12 ", others);
    Assert.DoesNotContain("arg 301", others);
  }

  [Fact]
  public void ApacheSeatsHaveTheirOwnArguments()
  {
    Assert.Equal(474, ((ArgAxis)AircraftProfiles.Find("AH-64D_BLK_II", 0)!.Collective!).Arg);
    Assert.Equal(475, ((ArgAxis)AircraftProfiles.Find("AH-64D_BLK_II", 1)!.Collective!).Arg);
    Assert.Null(AircraftProfiles.Find("F-14B", 0));
  }

  [Fact]
  public void FuelLineUsesTheAircraftsOwnFuelReading()
  {
    var hog = DcsState.Parse("icpinfo 1\naircraft A-10C_2\nfuel 0.4200\nfuelint 0.4200")!;
    var unknown = DcsState.Parse("icpinfo 1\naircraft Some-Jet\nfuel 1000.0000")!;

    Assert.Equal("FUEL    4656", TelemetryText.Line("fuel", hog, UnitSystem.For(new UnitSettings(), "A-10C_2"), 12));
    Assert.Equal("FUEL    2205", TelemetryText.Line("fuel", unknown, UnitSystem.For(new UnitSettings(), "Some-Jet"), 12));
  }
}
