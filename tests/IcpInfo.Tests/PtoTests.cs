namespace IcpInfo.Tests;

public class PtoTests
{
  private static readonly PanelLamp[] Hornet = AircraftProfiles.PanelLamps("FA-18C_hornet")!;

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
    Assert.Null(AircraftProfiles.PanelLamps("F-16C_50"));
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
