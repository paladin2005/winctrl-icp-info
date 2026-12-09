namespace IcpInfo.Tests;

public class DcsDisplaysTests
{
  private const string Options = "options = {\n\t[\"VR\"] = {\n\t\t[\"enable\"] = false,\n\t\t[\"width\"] = 1280,\n\t},\n\t[\"format\"] = 1,\n\t[\"graphics\"] = {\n\t\t[\"AA\"] = \"DLAA\",\n\t\t[\"aspect\"] = 1.7777777777778,\n\t\t[\"fullScreen\"] = false,\n\t\t[\"height\"] = 2160,\n\t\t[\"multiMonitorSetup\"] = \"icpinfo\",\n\t\t[\"width\"] = 3840,\n\t},\n\t[\"miscellaneous\"] = {\n\t\t[\"headmove\"] = false,\n\t},\n}\n";

  private const string DcsAppSettings = "windowPlacement = {\n    [\"y\"] = 0,\n    [\"x\"] = 0,\n    [\"w\"] = 3840,\n    [\"h\"] = 2160,\n}\n\nmonitors = {\n    [1] = {\n        [\"rcMonitor\"] = {\n            [\"top\"] = 0,\n            [\"right\"] = 6400,\n        },\n        [\"dwFlags\"] = 0,\n    },\n}\n";

  private static readonly ScreenRect Window = new(0, 0, 3840, 3184);

  private static DcsDisplayLayout Layout() => new(
    new ScreenRect(0, 0, 3840, 2160),
    [new ScreenRect(0, 2160, 768, 1024), new ScreenRect(3060, 2160, 768, 1024)],
    [new DcsViewport("LEFT_MFCD", new ScreenRect(8, 2416, 752, 762)), new DcsViewport("RIGHT_MFCD", new ScreenRect(3068, 2416, 752, 762))]);

  private static List<DisplayScreen> Screens(bool cockpit) =>
  [
    new(@"\\.\DISPLAY2", new ScreenRect(0, 0, 3840, 2160), true, "NVIDIA GeForce RTX 4090"),
    new(@"\\.\DISPLAY1", new ScreenRect(3840, 0, 2560, 1440), false, "NVIDIA GeForce RTX 4090"),
    .. cockpit
      ? new DisplayScreen[] { new(@"\\.\DISPLAY7", new ScreenRect(0, 2160, 768, 1024), false, "DisplayLink USB Device"), new(@"\\.\DISPLAY8", new ScreenRect(3060, 2160, 768, 1024), false, "DisplayLink USB Device") }
      : [],
  ];

  [Theory]
  [InlineData("0,0,3840x2160", 0, 0, 3840, 2160)]
  [InlineData(" -1920 , 120 , 1920 X 1080 ", -1920, 120, 1920, 1080)]
  public void RectanglesParse(string text, int x, int y, int width, int height)
  {
    Assert.Equal(new ScreenRect(x, y, width, height), ScreenRect.Parse(text));
  }

  [Theory]
  [InlineData("0,0,3840")]
  [InlineData("0,0,0x2160")]
  [InlineData("a,0,10x10")]
  [InlineData(null)]
  public void BadRectanglesDoNotParse(string? text)
  {
    Assert.Null(ScreenRect.Parse(text));
  }

  [Fact]
  public void WindowCoversTheGameAndCockpitScreens()
  {
    Assert.Equal(Window, Layout().Window);
  }

  [Fact]
  public void SettingsAreOffByDefault()
  {
    var settings = SettingsFile.Parse(SettingsFile.DefaultText()).Settings!;

    Assert.False(settings.DcsDisplays.Enabled);
    Assert.Null(settings.DcsDisplays.Validate());
  }

  [Fact]
  public void SettingsGiveTheLayout()
  {
    var settings = Parse("""{ "dcsDisplays": { "check": "fix", "gameScreen": "0,0,3840x2160", "cockpitScreens": [ "0,2160,768x1024", "3060,2160,768x1024" ], "viewports": { "LEFT_MFCD": "8,2416,752x762", "RIGHT_MFCD": "3068,2416,752x762" } } }""");

    Assert.True(settings.DcsDisplays.AutoFix);
    Assert.Equal(Layout(), settings.DcsDisplays.Layout()!, LayoutComparer.Instance);
  }

  [Theory]
  [InlineData("""{ "check": "maybe" }""", "dcsDisplays.check must be off, warn or fix")]
  [InlineData("""{ "check": "fix" }""", "dcsDisplays.gameScreen is needed when check is warn or fix")]
  [InlineData("""{ "check": "fix", "gameScreen": "0,0,3840" }""", "dcsDisplays.gameScreen must look like \"0,0,3840x2160\" (x,y,width x height)")]
  [InlineData("""{ "check": "fix", "gameScreen": "0,0,3840x2160", "viewports": { "LEFT MFCD": "8,8,10x10" } }""", "dcsDisplays.viewports: \"LEFT MFCD\" is not a DCS viewport name")]
  [InlineData("""{ "check": "fix", "gameScreen": "0,0,3840x2160", "viewports": { "LEFT_MFCD": "8,2416,752x762" } }""", "dcsDisplays.viewports.LEFT_MFCD is not inside the game screen or one cockpit screen")]
  public void BadSettingsAreReported(string displays, string error)
  {
    var result = SettingsFile.Parse($$"""{ "dcsDisplays": {{displays}} }""");

    Assert.Equal(error, result.Error);
  }

  [Fact]
  public void MonitorSetupPlacesEveryViewportInTheWindow()
  {
    var lua = DcsDisplays.MonitorSetup(Layout());

    Assert.Contains("name = _('ICP Info');", lua);
    Assert.Contains("  Center =\r\n  {\r\n    x = 0;\r\n    y = 0;\r\n    width = 3840;\r\n    height = 2160;\r\n    viewDx = 0;\r\n    viewDy = 0;\r\n    aspect = 1.7777777777777777;\r\n  }", lua);
    Assert.Contains("LEFT_MFCD =\r\n{\r\n  x = 8;\r\n  y = 2416;\r\n  width = 752;\r\n  height = 762;\r\n}", lua);
    Assert.Contains("RIGHT_MFCD =\r\n{\r\n  x = 3068;\r\n  y = 2416;", lua);
    Assert.EndsWith("UIMainView = Viewports.Center\r\nGU_MAIN_VIEWPORT = Viewports.Center\r\n", lua);
  }

  [Fact]
  public void MonitorSetupIsRelativeToTheWindowCorner()
  {
    var layout = new DcsDisplayLayout(new ScreenRect(0, 0, 1920, 1080), [new ScreenRect(-768, 0, 768, 1024)], [new DcsViewport("LEFT_MFCD", new ScreenRect(-768, 0, 768, 1024))]);

    var lua = DcsDisplays.MonitorSetup(layout);

    Assert.Equal(new ScreenRect(-768, 0, 2688, 1080), layout.Window);
    Assert.Contains("  Center =\r\n  {\r\n    x = 768;\r\n    y = 0;", lua);
    Assert.Contains("LEFT_MFCD =\r\n{\r\n  x = 0;\r\n  y = 0;", lua);
  }

  [Fact]
  public void OptionsAreReadFromTheGraphicsTable()
  {
    var options = DcsDisplays.ReadOptions(Options);

    Assert.Equal(new DcsOptions("icpinfo", 3840, 2160, 1.7777777777778, false), options);
    Assert.False(DcsDisplays.OptionsMatch(options, Window));
  }

  [Fact]
  public void OptionsPatchChangesOnlyTheResolution()
  {
    var patched = DcsDisplays.PatchOptions(Options, Window);

    Assert.Equal(Options.Replace("[\"aspect\"] = 1.7777777777778", "[\"aspect\"] = 1.2060301507537687").Replace("[\"height\"] = 2160", "[\"height\"] = 3184"), patched);
    Assert.True(DcsDisplays.OptionsMatch(DcsDisplays.ReadOptions(patched), Window));
  }

  [Fact]
  public void OptionsPatchTurnsFullScreenOffAndAddsMissingValues()
  {
    var options = Options.Replace("\t\t[\"fullScreen\"] = false,\n", "").Replace("\t\t[\"aspect\"] = 1.7777777777778,\n", "\t\t[\"aspect\"] = 1.7777777777778,\n\t\t[\"fullScreen\"] = true,\n").Replace("\t\t[\"width\"] = 3840,\n", "");

    var patched = DcsDisplays.PatchOptions(options, Window);

    Assert.Contains("\t\t[\"fullScreen\"] = false,\n", patched);
    Assert.Contains("\t\t[\"multiMonitorSetup\"] = \"icpinfo\",\n\t\t[\"width\"] = 3840,\n\t},\n\t[\"miscellaneous\"]", patched);
    Assert.Contains("[\"width\"] = 1280,", patched);
    Assert.True(DcsDisplays.OptionsMatch(DcsDisplays.ReadOptions(patched), Window));
  }

  [Fact]
  public void WindowPlacementIsReadAndPatchedInPlace()
  {
    Assert.Equal(new ScreenRect(0, 0, 3840, 2160), DcsDisplays.WindowPlacement(DcsAppSettings));

    var patched = DcsDisplays.PatchAppSettings(DcsAppSettings, Window);

    Assert.Equal(DcsAppSettings.Replace("[\"h\"] = 2160", "[\"h\"] = 3184"), patched);
    Assert.Equal(Window, DcsDisplays.WindowPlacement(patched));
  }

  [Fact]
  public void WindowPlacementIsWrittenWhenMissing()
  {
    var created = DcsDisplays.PatchAppSettings(null, Window);
    var added = DcsDisplays.PatchAppSettings("monitors = {\n}\n", Window);

    Assert.Equal("windowPlacement = {\r\n    [\"y\"] = 0,\r\n    [\"x\"] = 0,\r\n    [\"w\"] = 3840,\r\n    [\"h\"] = 3184,\r\n}\r\n", created);
    Assert.Equal(Window, DcsDisplays.WindowPlacement(created));
    Assert.EndsWith("}\n\nmonitors = {\n}\n", added);
    Assert.Equal(Window, DcsDisplays.WindowPlacement(added));
  }

  [Fact]
  public void SuggestionUsesTheDisplayLinkScreensLeftToRight()
  {
    var layout = DcsDisplays.Suggest(Screens(true))!;

    Assert.Equal(Layout(), layout, LayoutComparer.Instance);
  }

  [Fact]
  public void ThirdScreenInTheMiddleGetsTheCentreDisplays()
  {
    var screens = Screens(true);
    screens.Add(new DisplayScreen(@"\\.\DISPLAY9", new ScreenRect(1536, 2160, 768, 1024), false, "DisplayLink USB Device"));

    var layout = DcsDisplays.Suggest(screens)!;

    Assert.Equal(["LEFT_MFCD", "CENTER_MFCD", "EHSI", "RIGHT_MFCD"], layout.Viewports.Select(v => v.Name));
    Assert.Equal(new ScreenRect(1544, 2416, 752, 762), layout.Viewports[1].Rect);
    Assert.Equal(layout.Viewports[1].Rect, layout.Viewports[2].Rect);
  }

  [Fact]
  public void SettingsBlockParsesBack()
  {
    var block = DcsDisplays.SettingsBlock(Layout(), "");

    var settings = Parse("{ " + block + " }");

    Assert.Equal(Layout(), settings.DcsDisplays.Layout()!, LayoutComparer.Instance);
  }

  [Fact]
  public void FixWritesTheSetupAndTheWindowThenAllIsRight()
  {
    using var dcs = new TemporaryDcs(Options, DcsAppSettings);

    var fixedResult = DcsDisplays.Check(Layout(), dcs.Folder, Screens(true), true);
    var after = DcsDisplays.Check(Layout(), dcs.Folder, Screens(true), false);

    Assert.Equal("OK (fixed: monitor setup, DCS resolution, DCS window)", fixedResult.Status);
    Assert.False(fixedResult.Warning);
    Assert.Equal("OK", after.Status);
    Assert.Equal(DcsDisplays.MonitorSetup(Layout()), dcs.Read("MonitorSetup", "IcpInfo.lua"));
    Assert.Equal(Window, DcsDisplays.WindowPlacement(dcs.Read("appSettings.lua")!));
    Assert.Equal(Options, dcs.Read(DcsDisplays.OptionsBackup));
  }

  [Fact]
  public void WarnReportsWithoutWriting()
  {
    using var dcs = new TemporaryDcs(Options, DcsAppSettings);

    var result = DcsDisplays.Check(Layout(), dcs.Folder, Screens(true), false);

    Assert.Equal("monitor setup out of date", result.Status);
    Assert.True(result.Warning);
    Assert.True(result.Fixable);
    Assert.Equal(3, result.Lines.Count);
    Assert.Null(dcs.Read("MonitorSetup", "IcpInfo.lua"));
    Assert.Equal(DcsAppSettings, dcs.Read("appSettings.lua"));
    Assert.Equal(Options, dcs.Read("options.lua"));
  }

  [Fact]
  public void AnotherMonitorSetupIsLeftAlone()
  {
    var vr = Options.Replace("\"icpinfo\"", "\"1camera\"");
    using var dcs = new TemporaryDcs(vr, DcsAppSettings);

    var result = DcsDisplays.Check(Layout(), dcs.Folder, Screens(true), true);

    Assert.Equal("not in use (DCS monitors: 1camera) (fixed: monitor setup)", result.Status);
    Assert.Equal(vr, dcs.Read("options.lua"));
    Assert.Equal(DcsAppSettings, dcs.Read("appSettings.lua"));
    Assert.Null(dcs.Read(DcsDisplays.OptionsBackup));
  }

  [Fact]
  public void CockpitScreensOffIsNotAProblem()
  {
    using var dcs = new TemporaryDcs(Options, DcsAppSettings);
    DcsDisplays.Check(Layout(), dcs.Folder, Screens(false), true);

    var result = DcsDisplays.Check(Layout(), dcs.Folder, Screens(false), true);

    Assert.Equal("OK, cockpit screens off", result.Status);
    Assert.False(result.Warning);
  }

  [Fact]
  public void OneMissingCockpitScreenIsAProblem()
  {
    using var dcs = new TemporaryDcs(Options, DcsAppSettings);
    var screens = Screens(true);
    screens.RemoveAt(3);

    var result = DcsDisplays.Check(Layout(), dcs.Folder, screens, true);

    Assert.Equal("cockpit screen missing", result.Status);
    Assert.True(result.Warning);
    Assert.False(result.Fixable);
  }

  [Theory]
  [InlineData("FA-18C_hornet", 0, true)]
  [InlineData("F-16C_50", 0, true)]
  [InlineData("AH-64D_BLK_II", 0, false)]
  [InlineData("AH-64D_BLK_II", 1, true)]
  [InlineData("MiG-21Bis", 0, true)]
  [InlineData("Ka-50_3", 0, false)]
  [InlineData("UH-1H", 0, false)]
  [InlineData("A-10C_2", 0, false)]
  public void MapHidesWhereTheAircraftDrawsOnItsScreen(string aircraft, int seat, bool uses)
  {
    var centre = new ScreenRect(1521, 2416, 752, 762);
    var layout = new DcsDisplayLayout(
      new ScreenRect(0, 0, 3840, 2160),
      [new ScreenRect(0, 2160, 768, 1024), new ScreenRect(1513, 2160, 768, 1024), new ScreenRect(3060, 2160, 768, 1024)],
      [new DcsViewport("LEFT_MFCD", new ScreenRect(8, 2416, 752, 762)), new DcsViewport("CENTER_MFCD", centre), new DcsViewport("EHSI", centre), new DcsViewport("RP22", centre), new DcsViewport("RIGHT_MFCD", new ScreenRect(3068, 2416, 752, 762))]);

    Assert.Equal(uses, DcsDisplays.UsesArea(aircraft, seat, layout, new ScreenRect(1529, 2416, 736, 752)));
  }

  [Fact]
  public void MapSettingsAreOffByDefaultAndChecked()
  {
    var settings = SettingsFile.Parse(SettingsFile.DefaultText()).Settings!;

    Assert.False(settings.DcsMap.Enabled);
    Assert.Equal(new[] { 47, 46, 45, 43, 44 }, settings.DcsMap.Buttons.All());
    Assert.Equal("dcsMap.area is needed when dcsMap is enabled", SettingsFile.Parse("""{ "dcsMap": { "enabled": true } }""").Error);
    Assert.Equal("dcsMap.view must be topographic, satellite, telemetry or off", SettingsFile.Parse("""{ "dcsMap": { "view": "radar" } }""").Error);
  }

  [Fact]
  public void AircraftDisplayListChoosesWhoKeepsTheScreen()
  {
    var all = new DcsMapSettings();
    var hornet = new DcsMapSettings { AircraftDisplayIn = ["fa-18c"] };

    Assert.True(all.KeepsAircraftDisplay("F-16C_50"));
    Assert.True(hornet.KeepsAircraftDisplay("FA-18C_hornet"));
    Assert.False(hornet.KeepsAircraftDisplay("F-16C_50"));
  }

  [Fact]
  public void BeaconsFileGivesAirfieldsAndBeacons()
  {
    const string Lua = """
      beacons = {
        {
          display_name = _('Batumi');
          beaconId = 'airfield22_2';
          type = BEACON_TYPE_TACAN;
          callsign = 'BTM';
          frequency = 977000000.000000;
          channel = 16;
          position = { -355664.406250, 10.044037, 617386.812500 };
          direction = 0.000000;
          positionGeo = { latitude = 41.610899, longitude = 41.600419 };
          sceneObjects = {'t:43295181'};
        };
        {
          display_name = _('Batumi');
          beaconId = 'airfield22_0';
          type = BEACON_TYPE_ILS_LOCALIZER;
          callsign = 'ILU';
          frequency = 110300000.000000;
          position = { -354524.0, 9.0, 616900.0 };
          direction = -54.0;
          positionGeo = { latitude = 41.620000, longitude = 41.590000 };
        };
        {
          display_name = _('Kutaisi');
          beaconId = 'world_4';
          type = BEACON_TYPE_VOR_DME;
          callsign = 'KTS';
          frequency = 113600000.000000;
          channel = 83;
          position = { -284889.0, 79.0, 683853.0 };
          direction = 0.0;
          positionGeo = { latitude = 42.178000, longitude = 42.495000 };
        };
      }
      """;

    var (airfields, beacons) = MapData.Parse(Lua);

    var batumi = Assert.Single(airfields);
    Assert.Equal(("Batumi", "AIRFIELD", "TCN BTM 16X", -54.0), (batumi.Name, batumi.Kind, batumi.Info, batumi.Direction));
    Assert.Equal(41.6154495, batumi.Latitude, 6);
    Assert.Equal(41.5952095, batumi.Longitude, 6);
    Assert.Equal(new MapPoint("Kutaisi", "VOR", "KTS 113.60", 42.178, 42.495), Assert.Single(beacons));
    Assert.Equal(63.1, MapData.Distance(41.610899, 41.600419, 42.178, 41.600419) / 1000, 1);
    Assert.Equal(90, MapData.Bearing(0, 10, 0, 11), 3);
  }

  [Fact]
  public void AirdromesFromDcsTakeTheCentreOfTheirUnnamedTwinAndTheBeacon()
  {
    var sent = new List<MapPoint> { new("Kutaisi", "AIRFIELD", "", 42.17915, 42.49568, 254), new("TwoRunway", "AIRFIELD", "", 42.1790, 42.4950, 0), new("NoRunway", "AIRFIELD", "", 45.0, 39.0, 30) };
    var data = new MapData([new MapPoint("Kutaisi", "AIRFIELD", "TCN KTS 44X", 42.178, 42.49, 74)], []);

    var merged = MapData.Merge(sent, data);

    Assert.Equal([new MapPoint("Kutaisi", "AIRFIELD", "TCN KTS 44X", 42.1790, 42.4950, 254), new MapPoint("NoRunway", "AIRFIELD", "", 45.0, 39.0, 30)], merged);
  }

  [Theory]
  [InlineData("F-16C_50", "fighter")]
  [InlineData("FA-18C_hornet", "fighter")]
  [InlineData("Su-27", "fighter")]
  [InlineData("A-10C_2", "a10")]
  [InlineData("A-10A", "a10")]
  [InlineData("MiG-15bis_FC", "coldWar")]
  [InlineData("F-86F_FC", "coldWar")]
  [InlineData("MiG-21Bis", "coldWar")]
  [InlineData("P-51D-30-NA", "warbird")]
  [InlineData("SpitfireLFMkIX", "warbird")]
  [InlineData("MosquitoFBMkVI", "warbird")]
  [InlineData("UH-1H", "helicopter")]
  [InlineData("AH-64D_BLK_II", "helicopter")]
  [InlineData("OH58D", "helicopter")]
  [InlineData("Some-New-Jet", "fighter")]
  public void EachAircraftGetsTheSymbolOfItsKind(string aircraft, string symbol)
  {
    Assert.Equal(symbol, MapSymbols.For(aircraft).Name);
  }

  private static AppSettings Parse(string json)
  {
    var result = SettingsFile.Parse(json);
    Assert.Null(result.Error);
    return result.Settings!;
  }

  private sealed class LayoutComparer : IEqualityComparer<DcsDisplayLayout>
  {
    public static readonly LayoutComparer Instance = new();

    public bool Equals(DcsDisplayLayout? x, DcsDisplayLayout? y) =>
      x is not null && y is not null && x.Game == y.Game && x.Cockpit.SequenceEqual(y.Cockpit) && x.Viewports.SequenceEqual(y.Viewports);

    public int GetHashCode(DcsDisplayLayout obj) => obj.Game.GetHashCode();
  }

  private sealed class TemporaryDcs : IDisposable
  {
    public TemporaryDcs(string options, string appSettings)
    {
      Folder = Path.Combine(Path.GetTempPath(), "IcpInfoTests-" + Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(Path.Combine(Folder, "Config"));
      File.WriteAllText(Path.Combine(Folder, "Config", "options.lua"), options);
      File.WriteAllText(Path.Combine(Folder, "Config", "appSettings.lua"), appSettings);
    }

    public string Folder { get; }

    public string? Read(params string[] parts)
    {
      var path = Path.Combine([Folder, "Config", .. parts]);
      return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public void Dispose() => Directory.Delete(Folder, true);
  }
}
