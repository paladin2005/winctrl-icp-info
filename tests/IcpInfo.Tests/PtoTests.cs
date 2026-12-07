namespace IcpInfo.Tests;

public class PtoTests
{
  private static readonly PanelLamp[] Hornet = AircraftProfiles.PanelLamps("FA-18C_hornet", 0)!;

  private static DcsState State(string aircraft, string line) => DcsState.Parse($"icpinfo 1\naircraft {aircraft}\n{line}")!;

  [Fact]
  public void ALampGoesOutAsOneSetLedxReportToThePtoPart()
  {
    var report = new byte[PtoProtocol.ReportLength];

    PtoProtocol.BuildLedReport(1, 0x89, report);

    Assert.Equal(new byte[] { 0x02, 0x05, 0xBF, 0x00, 0x00, 0x03, 0x49, 0x01, 0x89, 0x00, 0x00, 0x00, 0x00, 0x00 }, report);
  }

  [Fact]
  public void TheHornetDrivesEveryMirroredLedOnceAndNoDimmerButTheGearHandle()
  {
    Assert.Equal(PtoProtocol.MirroredLeds.Order(), Hornet.Select(l => l.Led).Order());
    Assert.DoesNotContain(Hornet, l => l.Led is 0 or 2 or 3);
    Assert.Equal(LampKind.Dimmer, Hornet.Single(l => l.Led == PtoProtocol.GearHandleLight).Kind);
    Assert.Null(AircraftProfiles.PanelLamps("F-14B", 0));
  }

  [Theory]
  [InlineData("F-16C_50", 369)]
  [InlineData("A-10C", 737)]
  [InlineData("A-10C_2", 737)]
  [InlineData("AV8BNA", 446)]
  [InlineData("JF-17", 107)]
  [InlineData("M-2000C", 405)]
  public void OtherAircraftLightTheGearHandle(string aircraft, int arg)
  {
    var lamp = Assert.Single(AircraftProfiles.PanelLamps(aircraft, 0)!, l => l.Led == PtoProtocol.GearHandleLight);

    Assert.Equal(arg, lamp.Arg);
    Assert.Equal(LampKind.Dimmer, lamp.Kind);
    Assert.Null(AircraftProfiles.PanelLamps("F-14B", 0));
  }

  [Theory]
  [InlineData("F-16C_50", 117, 350, 351, 352, 645)]
  [InlineData("A-10C_2", 404, 659, 660, 661, 0)]
  [InlineData("AV8BNA", 196, 463, 465, 467, 0)]
  public void SomeAircraftAlsoLightTheirCautionGearAndHook(string aircraft, int caution, int nose, int left, int right, int hook)
  {
    var lamps = AircraftProfiles.PanelLamps(aircraft, 0)!.Where(l => l.Value is null).ToDictionary(l => l.Led, l => l.Arg);

    Assert.Equal(caution, lamps[4]);
    Assert.Equal(nose, lamps[12]);
    Assert.Equal(left, lamps[15]);
    Assert.Equal(right, lamps[14]);
    Assert.Equal(hook, lamps.GetValueOrDefault(17));
    Assert.Equal(hook == 0 ? 5 : 6, lamps.Count);
  }

  [Theory]
  [InlineData("A-10C", "flaps 0.3500", 1)]
  [InlineData("A-10C_2", "flaps 0.3500", 1)]
  [InlineData("A-10C_2", "flaps 0.0000", 0)]
  [InlineData("AV8BNA", "flaps 0.2000", 1)]
  [InlineData("F-16C_50", "flaps 0.5000", 0)]
  [InlineData("AV8BNA", "flaps 0.0000", 0)]
  public void TheWarthogLightsFlapsFromTheFlapsValue(string aircraft, string line, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps(aircraft, 0)!, State(aircraft, line), values);

    Assert.Equal(lit, values[11]);
  }

  [Theory]
  [InlineData(0, 425, 407, 408, 409, 410)]
  [InlineData(1, 808, 430, 431, 432, 433)]
  public void EachApacheSeatLightsItsOwnCautionAndPylons(int seat, int caution, int leftOutboard, int leftInboard, int rightInboard, int rightOutboard)
  {
    var lamps = AircraftProfiles.PanelLamps("AH-64D_BLK_II", seat)!.ToDictionary(l => l.Led, l => l.Arg);

    Assert.Equal(caution, lamps[4]);
    Assert.Equal(leftOutboard, lamps[8]);
    Assert.Equal(leftInboard, lamps[7]);
    Assert.Equal(rightInboard, lamps[10]);
    Assert.Equal(rightOutboard, lamps[9]);
    Assert.Equal(5, lamps.Count);
  }

  [Fact]
  public void TheMirage2000GearHandleLightIsInverted()
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("M-2000C", 0)!, State("M-2000C", "lamps 405:0.0000"), values);

    Assert.Equal(255, values[PtoProtocol.GearHandleLight]);
  }

  [Fact]
  public void IndicatorsLightFromHalfAndTheGearHandleDims()
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(Hornet, State("FA-18C_hornet", "lamps 13:1 152:0.49 154:0.5 227:0.5 414:0.2 294:-1"), values);

    Assert.Equal(1, values[4]);
    Assert.Equal(0, values[6]);
    Assert.Equal(1, values[7]);
    Assert.Equal(128, values[PtoProtocol.GearHandleLight]);
    Assert.Equal(1, values[5]);
    Assert.Equal(0, values[17]);
    Assert.Equal(0, values[11]);
  }

  [Theory]
  [InlineData("mcpwarn 1.0000", 4, 1)]
  [InlineData("mcpwarn 0.0000", 4, 0)]
  [InlineData("flaps 0.3500", 11, 1)]
  [InlineData("flaps 0.0000", 11, 0)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("gear 0.5000", 12, 0)]
  [InlineData("gear 1.0000", 1, 0)]
  [InlineData("gear 1.0000", 12, 1)]
  [InlineData("gear 1.0000", 15, 1)]
  [InlineData("gear 1.0000", 14, 1)]
  [InlineData("gear 0.0000", 1, 0)]
  [InlineData("gear 0.0000", 14, 0)]
  public void TheA10ALightsFollowTheFlamingCliffsValues(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("A-10A", 0)!, State("A-10A", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Fact]
  public void TheMig29sAndSu25sUseTheFlamingCliffsLamps()
  {
    Assert.All(new[] { "MiG-29A", "MiG-29G", "MiG-29S", "Su-25", "Su-25T", "Su-27", "J-11A" }, aircraft => Assert.Same(AircraftProfiles.PanelLamps("A-10A", 0), AircraftProfiles.PanelLamps(aircraft, 0)));
  }

  [Theory]
  [InlineData("hook 1.0000", 17, 1)]
  [InlineData("hook 0.3000", 17, 1)]
  [InlineData("hook 0.0000", 17, 0)]
  [InlineData("mcpwarn 1.0000", 4, 1)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("flaps 0.5000", 11, 1)]
  public void TheSu33AddsItsHookToTheFlamingCliffsLamps(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("Su-33", 0)!, State("Su-33", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("hook 1.0000", 17, 0)]
  [InlineData("gear 1.0000", 12, 1)]
  [InlineData("mcpwarn 1.0000", 4, 1)]
  public void TheF15CUsesTheFlamingCliffsLampsWithoutAHook(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("F-15C", 0)!, State("F-15C", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 135:1.0000", 4, 1)]
  [InlineData("lamps 57:1.0000 58:0.0000", 15, 1)]
  [InlineData("lamps 57:1.0000 58:0.0000", 14, 0)]
  [InlineData("flaps 0.4000", 11, 1)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("gear 1.0000", 12, 1)]
  [InlineData("gear 1.0000", 1, 0)]
  public void TheBf109K4LightsFollowItsCockpitAndTheGearValue(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("Bf-109K-4", 0)!, State("Bf-109K-4", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 1394:1.0000 1392:0.0000", 1)]
  [InlineData("lamps 1394:0.0000 1392:1.0000", 1)]
  [InlineData("lamps 1394:0.0000 1392:0.0000", 0)]
  public void TheChinookCautionFollowsEitherPilotsMasterCaution(string line, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("CH-47F", 2)!, State("CH-47F", line), values);

    Assert.Equal(lit, values[4]);
  }

  [Theory]
  [InlineData("lamps 218:1.0000", 4, 1)]
  [InlineData("lamps 51:1.0000 52:0.5000 50:1.0000", 12, 1)]
  [InlineData("lamps 51:1.0000 52:0.5000 50:1.0000", 15, 0)]
  [InlineData("lamps 51:1.0000 52:0.5000 50:1.0000", 14, 1)]
  [InlineData("lamps 226:0.5000", 11, 1)]
  [InlineData("lamps 226:0.0000", 11, 0)]
  [InlineData("lamps 2578:1.0000", 17, 1)]
  [InlineData("lamps 66:1.0000", 1, 255)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("gear 1.0000", 1, 0)]
  public void ThePhantomLightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("F-4E-45MC", 0)!, State("F-4E-45MC", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 169:1.0000", 4, 1)]
  [InlineData("lamps 96:1.0000", 1, 255)]
  [InlineData("lamps 54:1.0000 53:1.0000 55:0.0000", 12, 1)]
  [InlineData("lamps 54:1.0000 53:1.0000 55:0.0000", 15, 1)]
  [InlineData("lamps 54:1.0000 53:1.0000 55:0.0000", 14, 0)]
  [InlineData("lamps 51:0.1200", 11, 1)]
  [InlineData("lamps 51:0.0000", 11, 0)]
  [InlineData("lamps 90:1.0000", 17, 1)]
  public void TheTigerLightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("F-5E-3", 0)!, State("F-5E-3", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 615:1.0000 616:0.0000", 4, 1)]
  [InlineData("lamps 615:0.0000 616:1.0000", 4, 1)]
  [InlineData("lamps 222:1.0000", 1, 255)]
  [InlineData("gear 1.0000", 15, 1)]
  [InlineData("gear 1.0000", 12, 1)]
  [InlineData("gear 1.0000", 14, 1)]
  [InlineData("gear 0.5000", 12, 0)]
  [InlineData("gear 0.0000", 14, 0)]
  [InlineData("lamps 39:1.0000 40:1.0000 41:1.0000", 12, 0)]
  [InlineData("flaps 0.5000", 11, 1)]
  [InlineData("flaps 0.0000", 11, 0)]
  public void TheSabreLightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("F-86F_FC", 0)!, State("F-86F_FC", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 202:-1.0000", 17, 0)]
  [InlineData("lamps 202:1.0000", 17, 1)]
  [InlineData("lamps 257:1.0000 457:1.0000 357:0.5000", 12, 1)]
  [InlineData("lamps 257:1.0000 457:1.0000 357:0.5000", 15, 1)]
  [InlineData("lamps 257:1.0000 457:1.0000 357:0.5000", 14, 0)]
  [InlineData("lamps 107:0.2000", 11, 1)]
  [InlineData("flaps 0.3000", 11, 1)]
  [InlineData("lamps 107:0.0000", 11, 0)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("gear 1.0000", 1, 0)]
  [InlineData("mcpwarn 1.0000", 4, 0)]
  public void TheCorsairLightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("F4U-1D", 0)!, State("F4U-1D", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("FW-190A8", "lamps 100:0.0000 101:1.0000", 4, 1)]
  [InlineData("FW-190D9", "lamps 100:1.0000 101:0.0000", 4, 1)]
  [InlineData("FW-190A8", "lamps 69:1.0000 71:0.0000", 15, 1)]
  [InlineData("FW-190A8", "lamps 69:1.0000 71:0.0000", 14, 0)]
  [InlineData("FW-190A8", "gear 1.0000", 12, 1)]
  [InlineData("FW-190A8", "gear 0.5000", 1, 255)]
  [InlineData("FW-190A8", "lamps 72:0.0000 73:1.0000 74:0.0000", 11, 1)]
  [InlineData("FW-190D9", "lamps 72:0.0000 73:0.0000 74:1.0000", 11, 1)]
  [InlineData("FW-190A8", "lamps 72:1.0000 73:0.0000 74:0.0000", 11, 0)]
  public void TheFw190LightsFollowItsCockpit(string aircraft, string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps(aircraft, 0)!, State(aircraft, line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("Ka-50", "lamps 44:0.1000", 4, 1)]
  [InlineData("Ka-50_3", "lamps 44:0.3000", 4, 1)]
  [InlineData("Ka-50_3", "lamps 44:0.2000", 4, 0)]
  [InlineData("Ka-50_3", "lamps 44:0.0000", 4, 0)]
  [InlineData("Ka-50_3", "lamps 48:1.0000", 1, 255)]
  [InlineData("Ka-50_3", "gear 0.5000", 1, 255)]
  [InlineData("Ka-50_3", "lamps 64:1.0000 60:1.0000 62:0.0000", 12, 1)]
  [InlineData("Ka-50_3", "lamps 64:1.0000 60:1.0000 62:0.0000", 15, 1)]
  [InlineData("Ka-50_3", "lamps 64:1.0000 60:1.0000 62:0.0000", 14, 0)]
  public void TheKa50LightsFollowItsCockpit(string aircraft, string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps(aircraft, 0)!, State(aircraft, line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData(0, "lamps 151:1.0000", 4, 1)]
  [InlineData(1, "lamps 151:1.0000", 4, 1)]
  [InlineData(0, "gear 0.5000", 1, 255)]
  [InlineData(0, "lamps 230:1.0000 231:1.0000 229:0.0000", 12, 1)]
  [InlineData(0, "lamps 230:1.0000 231:1.0000 229:0.0000", 15, 1)]
  [InlineData(0, "lamps 230:1.0000 231:1.0000 229:0.0000", 14, 0)]
  [InlineData(1, "lamps 684:1.0000 683:0.0000 685:1.0000", 12, 1)]
  [InlineData(1, "lamps 684:1.0000 683:0.0000 685:1.0000", 15, 0)]
  [InlineData(1, "lamps 684:1.0000 683:0.0000 685:1.0000", 14, 1)]
  public void EachMi24SeatLightsItsOwnGearLamps(int seat, string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("Mi-24P", seat)!, State("Mi-24P", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 135:1.0000", 4, 1)]
  [InlineData("lamps 53:1.0000", 1, 255)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("lamps 75:1.0000 77:1.0000 79:0.0000 74:0.0000", 15, 1)]
  [InlineData("lamps 75:1.0000 77:1.0000 79:0.0000 74:0.0000", 12, 1)]
  [InlineData("lamps 75:1.0000 77:1.0000 79:0.0000 74:0.0000", 14, 0)]
  [InlineData("lamps 59:1.0000", 11, 1)]
  [InlineData("lamps 59:0.0000", 11, 0)]
  public void TheMig15LightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("MiG-15bis_FC", 0)!, State("MiG-15bis_FC", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 542:1.0000", 4, 1)]
  [InlineData("lamps 520:1.0000", 1, 255)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("lamps 12:1.0000 13:1.0000 14:0.0000 9:1.0000", 12, 1)]
  [InlineData("lamps 12:1.0000 13:1.0000 14:0.0000 9:1.0000", 15, 1)]
  [InlineData("lamps 12:1.0000 13:1.0000 14:0.0000 9:1.0000", 14, 0)]
  [InlineData("lamps 521:1.0000 600:0.0000", 11, 1)]
  [InlineData("lamps 521:0.0000 600:0.5000", 11, 1)]
  [InlineData("lamps 521:0.0000 600:0.0000", 11, 0)]
  public void TheMig21LightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("MiG-21Bis", 0)!, State("MiG-21Bis", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 921:1.0000 923:0.0000", 4, 1)]
  [InlineData("lamps 921:0.0000 923:1.0000", 4, 1)]
  [InlineData("lamps 929:1.0000", 1, 255)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("lamps 1090:1.0000 1092:1.0000 1093:0.0000", 15, 1)]
  [InlineData("lamps 1090:1.0000 1092:1.0000 1093:0.0000", 12, 1)]
  [InlineData("lamps 1090:1.0000 1092:1.0000 1093:0.0000", 14, 0)]
  [InlineData("flaps 0.5000", 11, 1)]
  [InlineData("flaps 0.0000", 11, 0)]
  public void TheMirageF1LightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("Mirage-F1CE", 0)!, State("Mirage-F1CE", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 277:1.0000 278:0.0000", 4, 1)]
  [InlineData("lamps 277:0.0000 278:1.0000", 4, 1)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("lamps 78:1.0000 80:0.0000", 15, 1)]
  [InlineData("lamps 78:1.0000 80:0.0000", 14, 0)]
  [InlineData("gear 1.0000", 12, 1)]
  [InlineData("lamps 81:0.2500", 11, 1)]
  [InlineData("lamps 81:0.0000", 11, 0)]
  public void TheMosquitoLightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("MosquitoFBMkVI", 0)!, State("MosquitoFBMkVI", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("lamps 69:1.0000 59:0.0000", 4, 1)]
  [InlineData("lamps 69:0.0000 59:1.0000", 4, 1)]
  [InlineData("gear 0.5000", 1, 255)]
  [InlineData("lamps 80:1.0000", 12, 1)]
  [InlineData("lamps 80:1.0000", 15, 1)]
  [InlineData("lamps 80:1.0000", 14, 1)]
  [InlineData("lamps 80:0.0000 82:1.0000", 14, 0)]
  [InlineData("flaps 0.3000", 11, 1)]
  public void TheP47LightsFollowItsCockpit(string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("P-47D-40", 0)!, State("P-47D-40", line), values);

    Assert.Equal(lit, values[led]);
  }

  [Theory]
  [InlineData("P-51D", "gear 0.5000", 1, 255)]
  [InlineData("P-51D-30-NA", "lamps 80:1.0000", 12, 1)]
  [InlineData("TF-51D", "lamps 80:1.0000", 15, 1)]
  [InlineData("TF-51D", "lamps 80:0.0000 82:1.0000", 14, 0)]
  [InlineData("P-51D", "flaps 0.3000", 11, 1)]
  [InlineData("P-51D", "mcpwarn 1.0000", 4, 0)]
  public void TheMustangLightsFollowItsCockpit(string aircraft, string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps(aircraft, 0)!, State(aircraft, line), values);

    Assert.Equal(lit, values[led]);
  }

  [Fact]
  public void TheGazelleLightsOnlyCautionFromItsAlarmLamp()
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("SA342M", 0)!, State("SA342M", "lamps 303:1.0000"), values);

    Assert.Equal(1, values[4]);
    Assert.Equal([303], PtoProtocol.Args(AircraftProfiles.PanelLamps("SA342Minigun", 1)!));
  }

  [Theory]
  [InlineData("SpitfireLFMkIX", "lamps 45:1.0000", 4, 1)]
  [InlineData("SpitfireLFMkIX", "gear 0.5000", 1, 255)]
  [InlineData("SpitfireLFMkIXCW", "lamps 49:1.0000 48:0.0000", 12, 1)]
  [InlineData("SpitfireLFMkIXCW", "lamps 49:1.0000 48:0.0000", 15, 1)]
  [InlineData("SpitfireLFMkIX", "lamps 49:0.0000 48:1.0000", 14, 0)]
  [InlineData("SpitfireLFMkIX", "flaps 1.0000", 11, 1)]
  public void TheSpitfireLightsFollowItsCockpit(string aircraft, string line, int led, int lit)
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps(aircraft, 0)!, State(aircraft, line), values);

    Assert.Equal(lit, values[led]);
  }

  [Fact]
  public void TheHueyLightsOnlyCautionFromItsMasterCaution()
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("UH-1H", 0)!, State("UH-1H", "lamps 277:1.0000"), values);

    Assert.Equal(1, values[4]);
    Assert.Equal([277], PtoProtocol.Args(AircraftProfiles.PanelLamps("UH-1H", 1)!));
  }

  [Fact]
  public void TheMi8LightsOnlyCautionFromItsFireLamp()
  {
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("Mi-8MT", 0)!, State("Mi-8MT", "lamps 74:1.0000"), values);

    Assert.Equal(1, values[4]);
    Assert.Equal([74], PtoProtocol.Args(AircraftProfiles.PanelLamps("Mi-8MT", 2)!));
  }

  [Fact]
  public void ValueLampsAskDcsForNoCockpitArgs()
  {
    Assert.Empty(PtoProtocol.Args(AircraftProfiles.PanelLamps("A-10A", 0)!));
    Assert.Equal([369, 117, 350, 351, 352, 645], PtoProtocol.Args(AircraftProfiles.PanelLamps("F-16C_50", 0)!));
  }

  [Fact]
  public void LampLinesAreRead()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet\nlamps 13:1.0000 227:0.5000")!;

    Assert.Equal(1, state.Lamps![13]);
    Assert.Equal(0.5, state.Lamps[227]);
    Assert.Null(DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet")!.Lamps);
    Assert.Empty(DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet\nlamps")!.Lamps!);
  }
}
