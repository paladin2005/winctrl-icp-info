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
    Assert.Equal("1256", page[UfcPages.FuelKey]);
    Assert.Equal(2, page.Count);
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
    Assert.Equal("9848", page[UfcPages.FuelKey]);
    Assert.Equal(2, page.Count);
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

  [Theory]
  [InlineData("730:0.0000 731:0.7000 732:0.1000", "7100")]
  [InlineData("730:0.1000 731:0.2000 732:0.5000", "12K")]
  [InlineData("730:0.0000 731:0.2999 732:0.8999", "3900")]
  [InlineData("730:0.0000 731:0.0000 732:0.0000", "0")]
  public void TheViperShowsItsFuelTotalizer(string drums, string text)
  {
    Assert.Equal(text, Page("F-16C_50", $"lamps {drums}", "fuelint 1.5000")["UFC_OptionDisplay1"]);
  }

  [Fact]
  public void AnOpenViperSpeedBrakeShowsOnTheScratchpad()
  {
    var page = Page("F-16C_50", "lamps 730:0.0000 731:0.7000 732:0.1000", "speedbrake 0.4500");

    Assert.Equal("7100", page["UFC_OptionDisplay1"]);
    Assert.Equal("S", page["UFC_ScratchPadString1Display"]);
    Assert.Equal("B", page["UFC_ScratchPadString2Display"]);
    Assert.Equal("45", page["UFC_ScratchPadNumberDisplay"]);
  }

  [Fact]
  public void TheViperSpeedBrakeComesFromItsCockpitParam()
  {
    var page = Page("F-16C_50", "lamps 730:0.0000 731:0.7000 732:0.1000", "params BASE_SENSOR_SPEED_BRAKE_POS:0.6000", "speedbrake 0.0000");

    Assert.Equal("60", page["UFC_ScratchPadNumberDisplay"]);
    Assert.Equal([UfcPages.SpeedBrakeParam], AircraftProfiles.Ufc("F-16C_50", 0)!.CockpitParams);
  }

  [Theory]
  [InlineData("params BASE_SENSOR_SPEED_BRAKE_POS:0.0000")]
  [InlineData("speedbrake 0.0000")]
  [InlineData("speedbrake 0.0100")]
  [InlineData("ias 120.0000")]
  public void AClosedViperSpeedBrakeLeavesTheScratchpadBlank(string line)
  {
    var page = Page("F-16C_50", "lamps 730:0.0000 731:0.7000 732:0.1000", line);

    Assert.False(page.ContainsKey("UFC_ScratchPadNumberDisplay"));
    Assert.Equal("7100", page["UFC_OptionDisplay1"]);
  }

  [Fact]
  public void TheViperWaitsForItsTotalizer()
  {
    Assert.Equal([730, 731, 732], AircraftProfiles.Ufc("F-16C_50", 0)!.Lamps);
    Assert.Empty(Page("F-16C_50", "lamps 730:0.0000 731:0.7000", "speedbrake 0.0000"));
  }

  [Theory]
  [InlineData("F-5E-3", "lamps 22:0.5000 23:0.4000", "2250")]
  [InlineData("F-5E-3_FC", "lamps 22:1.0000 23:1.0000", "5000")]
  [InlineData("F-5E-3", "lamps 22:0.5000", null)]
  public void TheTigerAddsItsTwoFuelNeedles(string aircraft, string line, string? text)
  {
    Assert.Equal(text, Page(aircraft, line).GetValueOrDefault("UFC_OptionDisplay1"));
    Assert.Equal([22, 23], AircraftProfiles.Ufc(aircraft, 0)!.Lamps);
  }

  [Theory]
  [InlineData("0.3100", "1000")]
  [InlineData("0.4675", "1500")]
  [InlineData("1.0000", "3200")]
  [InlineData("-0.2000", "0")]
  public void TheSabreShowsThePoundsOfItsFuelGauge(string needle, string text)
  {
    Assert.Equal(text, Page("F-86F_FC", $"lamps 22:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("FW-190A8", "params BASE_SENSOR_FUEL_TOTAL:388.0000", "388")]
  [InlineData("FW-190D9", "params BASE_SENSOR_FUEL_TOTAL:120.6000", "120")]
  [InlineData("Mi-24P", "params BASE_SENSOR_FUEL_TOTAL:1191.0000", "1191")]
  [InlineData("Mi-8MT", "params BASE_SENSOR_FUEL_TOTAL:772.0000", "772")]
  [InlineData("OH58D", "params BASE_SENSOR_FUEL_TOTAL:340.0000", "749")]
  [InlineData("SpitfireLFMkIXCW", "params BASE_SENSOR_FUEL_TOTAL:278.0000", "612")]
  public void TheTotalFuelDcsPublishesShowsInTheAircraftsOwnUnits(string aircraft, string line, string text)
  {
    Assert.Equal(text, Page(aircraft, line, "fuelint 0.5000")["UFC_OptionDisplay1"]);
    Assert.Equal([UfcPages.FuelTotalParam], AircraftProfiles.Ufc(aircraft, 0)!.CockpitParams);
    Assert.Empty(Page(aircraft, "fuelint 0.5000"));
  }

  [Theory]
  [InlineData("Ka-50", "1.0000", "1450")]
  [InlineData("Ka-50_3", "0.5000", "725")]
  public void TheKa50FuelIsAShareOfItsTanksInKilograms(string aircraft, string share, string text)
  {
    Assert.Equal(text, Page(aircraft, $"fuelint {share}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("0.0470", "0")]
  [InlineData("0.0200", "0")]
  [InlineData("0.5200", "400")]
  [InlineData("1.0000", "1050")]
  public void TheMig15ShowsTheLitresOfItsFuelGauge(string needle, string text)
  {
    Assert.Equal(text, Page("MiG-15bis_FC", $"lamps 47:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("0.3300", "2000")]
  [InlineData("0.8210", "5000")]
  public void TheMig21ShowsTheLitresOfItsFuelGauge(string needle, string text)
  {
    Assert.Equal(text, Page("MiG-21Bis", $"lamps 52:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("F4U-1D", "1.0000", "230")]
  [InlineData("F4U-1D_CW", "0.4800", "100")]
  [InlineData("F4U-1D", "0.0000", "0")]
  public void TheCorsairShowsTheGallonsOfItsMainTankGauge(string aircraft, string needle, string text)
  {
    Assert.Equal(text, Page(aircraft, $"lamps 7:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("Mirage-F1EE", "1146:0.2000 1147:0.6000 1148:0.8000 1149:0.5000", "2685")]
  [InlineData("Mirage-F1BE", "1146:0.0000 1147:0.9000 1148:0.0000 1149:0.0000", "900")]
  public void TheMirageF1ShowsItsFuelRemainingCounter(string aircraft, string drums, string text)
  {
    Assert.Equal(text, Page(aircraft, $"lamps {drums}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("92:1.0000 93:1.0000 96:1.0000 97:1.0000 94:1.0000 95:1.0000", "590")]
  [InlineData("92:0.4850 93:0.4850 96:0.0000 97:0.0000 94:0.0000 95:-1.0000", "120")]
  public void TheMosquitoAddsItsSixTankGaugesInGallons(string needles, string text)
  {
    Assert.Equal(text, Page("MosquitoFBMkVI", $"lamps {needles}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("P-47D-30", "109:1.0000 110:1.0000", "370")]
  [InlineData("P-47D-40", "109:0.5060 110:0.0000", "150")]
  [InlineData("P-47D-30bl1", "109:0.3470 110:0.5060", "150")]
  public void TheP47AddsItsMainAndAuxiliaryTankGauges(string aircraft, string needles, string text)
  {
    Assert.Equal(text, Page(aircraft, $"lamps {needles}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("P-51D", "155:1.0000 156:1.0000 160:1.0000", "269")]
  [InlineData("P-51D-30-NA", "155:0.5200 156:0.5200 160:0.0000", "60")]
  [InlineData("TF-51D", "155:1.0000 156:1.0000 160:1.0000", "184")]
  public void TheMustangAddsItsTankGauges(string aircraft, string needles, string text)
  {
    Assert.Equal(text, Page(aircraft, $"lamps {needles}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("SA342M", "0.0930", "0")]
  [InlineData("SA342L", "0.5000", "187")]
  [InlineData("SA342Minigun", "0.9320", "500")]
  public void TheGazelleShowsTheLitresOfItsFuelGauge(string aircraft, string needle, string text)
  {
    Assert.Equal(text, Page(aircraft, $"lamps 137:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("1.0000", "1580")]
  [InlineData("0.5000", "790")]
  public void TheHueyShowsThePoundsOfItsFuelGauge(string needle, string text)
  {
    Assert.Equal(text, Page("UH-1H", $"lamps 239:{needle}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("722:0.0000 721:0.5000 720:0.4000 719:0.8000", "5480")]
  [InlineData("722:0.1000 721:0.2000 720:0.5000 719:0.3000", "12K")]
  public void ThePhantomShowsItsFuelCounter(string drums, string text)
  {
    Assert.Equal(text, Page("F-4E-45MC", $"lamps {drums}")["UFC_OptionDisplay1"]);
    Assert.Equal([722, 721, 720, 719], AircraftProfiles.Ufc("F-4E-45MC", 1)!.Lamps);
  }

  [Theory]
  [InlineData("1.0000", "6734")]
  [InlineData("0.2500", "1683")]
  public void TheChinookFuelIsAShareOfItsTank(string share, string text)
  {
    Assert.Equal(text, Page("CH-47F", $"fuelint {share}")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("MiG-29A")]
  [InlineData("MiG-29G")]
  [InlineData("MiG-29S")]
  [InlineData("Su-25")]
  [InlineData("Su-25T")]
  [InlineData("Su-27")]
  [InlineData("J-11A")]
  [InlineData("Su-33")]
  public void RussianFlamingCliffsJetsShowTheirFuelInKilograms(string aircraft)
  {
    Assert.Equal("3380", Page(aircraft, "fuel 3380.4000")["UFC_OptionDisplay1"]);
  }

  [Theory]
  [InlineData("6103.0000", "13K")]
  [InlineData("2000.0000", "4409")]
  public void TheF15CShowsItsFuelInPounds(string kilograms, string text)
  {
    Assert.Equal(text, Page("F-15C", $"fuel {kilograms}")["UFC_OptionDisplay1"]);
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
