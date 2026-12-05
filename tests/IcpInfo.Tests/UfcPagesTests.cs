namespace IcpInfo.Tests;

public class UfcPagesTests
{
  private static DcsState State(string aircraft, params string[] lines) => DcsState.Parse(string.Join('\n', ["icpinfo 1", $"aircraft {aircraft}", .. lines]))!;

  private static IReadOnlyDictionary<string, string> Page(string aircraft, params string[] lines) => AircraftProfiles.Ufc(aircraft, 0)!.Values(State(aircraft, lines))!;

  [Fact]
  public void TheApacheShowsOnlyItsFuelInOptionOne()
  {
    var page = Page("AH-64D_BLK_II", "ralt 13.7160", "hdg 4.7997", "fuelint 0.5000", "tas 61.7333", "vs -6.3500", "lamps 425:1.0000");

    Assert.Equal("1256", page["UFC_OptionDisplay1"]);
    Assert.Single(page);
  }

  [Fact]
  public void WithoutFuelTheApachePageIsBlank()
  {
    Assert.Empty(Page("AH-64D_BLK_II", "ralt 13.7160"));
  }

  [Theory]
  [InlineData(0, "0")]
  [InlineData(420.7, "420")]
  [InlineData(9999.9, "9999")]
  [InlineData(10450, "10K")]
  [InlineData(11087, "11K")]
  [InlineData(250000, "99K")]
  [InlineData(-5, "0")]
  public void FuelFitsTheFourCharacterWindow(double amount, string text)
  {
    Assert.Equal(text, UfcPages.FuelText(amount));
  }

  [Fact]
  public void TheA10AShowsItsFuelInPounds()
  {
    var page = Page("A-10A", "fuel 4467.0000");

    Assert.Equal("9848", page["UFC_OptionDisplay1"]);
    Assert.Single(page);
  }

  [Theory]
  [InlineData("A-10C", "0.4000", "4434")]
  [InlineData("A-10C_2", "0.9500", "10K")]
  [InlineData("A-10C_2", "1.0000", "11K")]
  public void TheWarthogFuelIsAShareOfItsTank(string aircraft, string share, string text)
  {
    Assert.Equal(text, Page(aircraft, $"fuelint {share}", "fuel 9.9000")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("0.5000", "3879")]
  [InlineData("1.0000", "7758")]
  [InlineData("3519.4230", "7758")]
  [InlineData("1200.0000", "2645")]
  public void TheHarrierFuelIsReadAsAShareOrAsKilograms(string fuel, string text)
  {
    Assert.Equal(text, Page("AV8BNA", $"fuelint {fuel}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("0.0000", "0")]
  [InlineData("0.3100", "200")]
  [InlineData("0.4150", "225")]
  [InlineData("1.0000", "400")]
  public void TheBf109K4ShowsTheLitresOfItsFuelGauge(string needle, string litres)
  {
    Assert.Equal(litres, Page("Bf-109K-4", $"lamps 33:{needle}")["UFC_OptionDisplay1"]);
  }

  [Fact]
  public void TheBf109K4AsksForItsFuelGaugeAndWaitsForIt()
  {
    Assert.Equal([33], AircraftProfiles.Ufc("Bf-109K-4", 0)!.Lamps);
    Assert.Empty(Page("Bf-109K-4", "fuelint 0.5000"));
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
