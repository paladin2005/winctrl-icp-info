namespace IcpInfo.Tests;

public class UfcPagesTests
{
  private static DcsState Apache(params string[] lines) => DcsState.Parse(string.Join('\n', ["icpinfo 1", "aircraft AH-64D_BLK_II", .. lines]))!;

  [Fact]
  public void TheApacheShowsOnlyItsFuelInOptionOne()
  {
    var page = UfcPages.Apache(Apache("ralt 13.7160", "hdg 4.7997", "fuelint 0.5000", "tas 61.7333", "vs -6.3500", "lamps 425:1.0000"));

    Assert.Equal("1258", page["UFC_OptionDisplay1"]);
    Assert.Single(page);
  }

  [Fact]
  public void WithoutFuelTheApachePageIsBlank()
  {
    Assert.Empty(UfcPages.Apache(Apache("ralt 13.7160")));
  }

  [Fact]
  public void BothApacheSeatsShareOnePageThatAsksDcsForNothingMore()
  {
    var pilot = AircraftProfiles.Ufc("AH-64D_BLK_II", 0)!;

    Assert.Same(pilot, AircraftProfiles.Ufc("AH-64D_BLK_II", 1));
    Assert.Null(pilot.Indicator);
    Assert.Empty(pilot.Lamps);
  }
}
