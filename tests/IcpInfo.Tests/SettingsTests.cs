namespace IcpInfo.Tests;

public class SettingsTests
{
  private const string Rhino = """{ "name": "VPforce Rhino FFB Joystick", "guid": "2C384580-DFC6-11F1-8001-444553540000", "usb": "FFFF:2055", "axes": { "Roll": "joy_x", "pitch": "-JOY_Y" } }""";
  private const string Throttle = """{ "name": "S-TECS", "usb": "231D:012D", "axes": { "throttle2": "JOY_X", "throttle": "JOY_Y" } }""";

  [Fact]
  public void DefaultFileIsValidAndEmpty()
  {
    var result = SettingsFile.Parse(SettingsFile.DefaultText());

    Assert.Null(result.Error);
    var settings = Assert.IsType<AppSettings>(result.Settings);
    Assert.Equal(20, settings.RefreshRate);
    Assert.Equal(new[] { "Falcon BMS.exe" }, settings.PauseWhileRunning);
    Assert.Empty(settings.Controllers);
    Assert.Empty(settings.Sources());
    Assert.Empty(settings.ThrottleDetents);
  }

  [Fact]
  public void AxesBelongToTheirController()
  {
    var settings = Parse($$"""{ "controllers": [ {{Rhino}}, {{Throttle}} ] }""");

    var sources = settings.Sources();
    Assert.Equal(new AxisSource(0, "JOY_X", false), sources["roll"]);
    Assert.Equal(new AxisSource(0, "JOY_Y", true), sources["pitch"]);
    Assert.Equal(new AxisSource(1, "JOY_Y", false), sources["throttle"]);
    Assert.Equal(new AxisSource(1, "JOY_X", false), sources["throttle2"]);
    Assert.Equal(Guid.Parse("2C384580-DFC6-11F1-8001-444553540000"), settings.Controllers[0].ParsedGuid);
    Assert.Equal(new UsbId(0x231D, 0x012D), settings.Controllers[1].ParsedUsb);
    Assert.False(settings.HasCollective());
  }

  [Fact]
  public void ThrottleLanesFollowEngineOrder()
  {
    var settings = Parse("""{ "controllers": [ { "usb": "231D:012D", "axes": { "throttle3": "JOY_Z", "throttle": "JOY_Y", "throttle2": "JOY_X" } } ] }""");

    Assert.Equal(new[] { "throttle", "throttle2", "throttle3" }, settings.ThrottleLanes());
  }

  [Fact]
  public void UnknownKeyIsReportedWithItsLine()
  {
    var result = SettingsFile.Parse("{\n  \"refreshRate\": 20,\n  \"throtleDetents\": [ 80 ]\n}");

    Assert.Null(result.Settings);
    Assert.Equal(3, result.Line);
    Assert.Equal("unknown setting throtleDetents", result.Error);
  }

  [Fact]
  public void SyntaxErrorsKeepTheirLine()
  {
    var result = SettingsFile.Parse("{\n  \"refreshRate\": 20\n  \"pauseWhileRunning\": []\n}");

    Assert.Null(result.Settings);
    Assert.Equal(3, result.Line);
    Assert.DoesNotContain("Path:", result.Error);
  }

  [Theory]
  [InlineData("""{ "refreshRate": 0 }""", "refreshRate")]
  [InlineData("""{ "throttleDetents": [ 120 ] }""", "throttleDetents")]
  [InlineData("""{ "controllers": [ { "name": "Rhino" } ] }""", "\"Rhino\": guid or usb is needed")]
  [InlineData("""{ "controllers": [ { "guid": "not a guid" } ] }""", "controller 1: guid is not valid")]
  [InlineData("""{ "controllers": [ { "usb": "FFFF2055" } ] }""", "controller 1: usb must look like")]
  [InlineData("""{ "controllers": [ { "name": "Rhino", "usb": "FFFF:2055", "axes": { "rol": "JOY_X" } } ] }""", "\"Rhino\": unknown indicator \"rol\"")]
  [InlineData("""{ "controllers": [ { "name": "Rhino", "usb": "FFFF:2055", "axes": { "roll": "JOY_Q" } } ] }""", "\"Rhino\": unknown axis \"JOY_Q\" for roll")]
  [InlineData("""{ "controllers": [ { "name": "A", "usb": "FFFF:2055", "axes": { "roll": "JOY_X" } }, { "name": "B", "usb": "231D:0125", "axes": { "roll": "JOY_X" } } ] }""", "roll is on two controllers: \"A\" and \"B\"")]
  public void InvalidValuesAreRejected(string json, string expected)
  {
    var result = SettingsFile.Parse(json);

    Assert.Null(result.Settings);
    Assert.Contains(expected, result.Error);
  }

  [Fact]
  public void TheIcpUsbIdCanBeChanged()
  {
    Assert.Equal(new UsbId(0x4098, 0xBF06), Parse("{ }").Icp);
    Assert.Equal(new UsbId(0x4098, 0xBF07), Parse("""{ "icpUsb": "4098:bf07" }""").Icp);
    Assert.Equal("icpUsb must look like 4098:BF06", SettingsFile.Parse("""{ "icpUsb": "ICP" }""").Error);
  }

  [Fact]
  public void TheUfcUsbIdCanBeChanged()
  {
    Assert.Equal(new UsbId(0x4098, 0xBEDE), Parse("{ }").Ufc);
    Assert.Equal(new UsbId(0x4098, 0xBED0), Parse("""{ "ufcUsb": "4098:bed0" }""").Ufc);
    Assert.Equal("ufcUsb must look like 4098:BEDE", SettingsFile.Parse("""{ "ufcUsb": "UFC" }""").Error);
  }

  [Fact]
  public void ThePto2UsbIdCanBeChanged()
  {
    Assert.Equal(new UsbId(0x4098, 0xBF05), Parse("{ }").Pto2);
    Assert.Equal(new UsbId(0x4098, 0xBF07), Parse("""{ "pto2Usb": "4098:bf07" }""").Pto2);
    Assert.Equal("pto2Usb must look like 4098:BF05", SettingsFile.Parse("""{ "pto2Usb": "PTO" }""").Error);
    Assert.Equal("unknown setting ptoUsb", SettingsFile.Parse("""{ "ptoUsb": "4098:BF05" }""").Error);
  }

  private static AppSettings Parse(string json)
  {
    var result = SettingsFile.Parse(json);
    Assert.Null(result.Error);
    return result.Settings!;
  }
}
