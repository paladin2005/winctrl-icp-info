namespace IcpInfo.Tests;

public class PtoTests
{
  private static readonly PanelLamp[] Hornet = AircraftProfiles.PanelLamps("FA-18C_hornet", 0)!;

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
    Assert.Null(AircraftProfiles.PanelLamps("A-10A", 0));
  }

  [Theory]
  [InlineData("F-16C_50", 117, 350, 351, 352, 645)]
  [InlineData("A-10C_2", 404, 659, 660, 661, 0)]
  [InlineData("AV8BNA", 196, 463, 465, 467, 0)]
  public void SomeAircraftAlsoLightTheirCautionGearAndHook(string aircraft, int caution, int nose, int left, int right, int hook)
  {
    var lamps = AircraftProfiles.PanelLamps(aircraft, 0)!.ToDictionary(l => l.Led, l => l.Arg);

    Assert.Equal(caution, lamps[4]);
    Assert.Equal(nose, lamps[12]);
    Assert.Equal(left, lamps[15]);
    Assert.Equal(right, lamps[14]);
    Assert.Equal(hook, lamps.GetValueOrDefault(17));
    Assert.Equal(hook == 0 ? 5 : 6, lamps.Count);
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

    PtoProtocol.Evaluate(AircraftProfiles.PanelLamps("M-2000C", 0)!, new Dictionary<int, double> { [405] = 0 }, values);

    Assert.Equal(255, values[PtoProtocol.GearHandleLight]);
  }

  [Fact]
  public void IndicatorsLightFromHalfAndTheGearHandleDims()
  {
    var args = new Dictionary<int, double> { [13] = 1, [152] = 0.49, [154] = 0.5, [227] = 0.5, [414] = 0.2, [294] = -1 };
    var values = new byte[PtoProtocol.LedCount];

    PtoProtocol.Evaluate(Hornet, args, values);

    Assert.Equal(1, values[4]);
    Assert.Equal(0, values[6]);
    Assert.Equal(1, values[7]);
    Assert.Equal(128, values[PtoProtocol.GearHandleLight]);
    Assert.Equal(1, values[5]);
    Assert.Equal(0, values[17]);
    Assert.Equal(0, values[11]);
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
