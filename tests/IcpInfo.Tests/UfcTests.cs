namespace IcpInfo.Tests;

public class UfcTests
{
  private static readonly UfcSource Hornet = AircraftProfiles.Ufc("FA-18C_hornet", 0)!;

  [Fact]
  public void AGroupGoesOutAsOneSetLcdsReportToTheUfcPart()
  {
    var buffer = new byte[UfcGlass.BufferBytes];
    buffer[20] = 0x11;
    buffer[21] = 0x22;
    buffer[22] = 0x33;
    buffer[23] = 0x44;
    var report = new byte[UfcProtocol.ReportLength];

    UfcProtocol.BuildGroupReport(buffer, 5, report);

    Assert.Equal(new byte[] { 0x02, 0xD0, 0xBE, 0x00, 0x00, 0x06, 0x4C, 0x05, 0x11, 0x22, 0x33, 0x44, 0x00, 0x00 }, report);
  }

  [Fact]
  public void OnlyChangedGroupsAreChanged()
  {
    var shown = new byte[UfcGlass.BufferBytes];
    var next = new byte[UfcGlass.BufferBytes];
    next[9] = 1;

    Assert.False(UfcProtocol.GroupChanged(shown, next, 0));
    Assert.True(UfcProtocol.GroupChanged(shown, next, 2));
    Assert.Equal(24, UfcProtocol.Groups);
  }

  [Fact]
  public void GlyphsAreLookedUpByTheWholeValue()
  {
    Assert.Equal(UfcGlass.Glyph(UfcShape.Alnum16, "A"), UfcGlass.Glyph(UfcShape.Alnum16, "A"));
    Assert.NotEqual(0, UfcGlass.Glyph(UfcShape.Alnum16, "`2"));
    Assert.NotEqual(UfcGlass.Glyph(UfcShape.Alnum16, "`2"), (ushort)(UfcGlass.Glyph(UfcShape.Alnum16, "1") | UfcGlass.Glyph(UfcShape.Alnum16, " 2")));
    Assert.Equal(UfcGlass.Glyph(UfcShape.Alnum16, "R"), UfcGlass.Glyph(UfcShape.Alnum16, "r"));
    Assert.Equal((ushort)(UfcGlass.Glyph(UfcShape.Alnum16, "A") | UfcGlass.Glyph(UfcShape.Alnum16, " 3")), UfcGlass.Glyph(UfcShape.Alnum16, "A3"));
    Assert.Equal(UfcGlass.Glyph(UfcShape.Digit7, "7"), UfcGlass.Glyph(UfcShape.Digit7, " 7 "));
    Assert.Equal(0, UfcGlass.Glyph(UfcShape.Alnum16, "|"));
    Assert.Equal(0, UfcGlass.Glyph(UfcShape.Digit7, "K"));
    Assert.Equal(1, UfcGlass.Glyph(UfcShape.Single, ":"));
  }

  [Fact]
  public void TheHornetProfileCoversEveryCellOnce()
  {
    var cells = Hornet.Fields.SelectMany(f => f.Cells).Order().ToList();

    Assert.Equal(Enumerable.Range(0, UfcGlass.CellCount), cells);
    Assert.Equal(6, Hornet.Indicator);
    Assert.Null(AircraftProfiles.Ufc("F-16C_50", 0));
  }

  [Fact]
  public void TheHornetUfcLandsInItsCells()
  {
    var values = new Dictionary<string, string>
    {
      ["UFC_ScratchPadString1Display"] = "C",
      ["UFC_ScratchPadString2Display"] = "_",
      ["UFC_ScratchPadNumberDisplay"] = "12",
      ["UFC_OptionCueing2"] = ":",
      ["UFC_OptionDisplay2"] = "AM",
      ["UFC_Comm1Display"] = "`2",
      ["UFC_Comm2Display"] = "2",
      ["UFC_Unknown"] = "XXXX",
    };
    var buffer = new byte[UfcGlass.BufferBytes];

    UfcGlass.Render(Hornet, values, buffer);

    var expected = new byte[UfcGlass.BufferBytes];
    UfcGlass.Draw(expected, 0, "C");
    UfcGlass.Draw(expected, 1, "_");
    UfcGlass.Draw(expected, 7, "1");
    UfcGlass.Draw(expected, 8, "2");
    UfcGlass.Draw(expected, 14, ":");
    UfcGlass.Draw(expected, 15, "A");
    UfcGlass.Draw(expected, 16, "M");
    UfcGlass.Draw(expected, 34, "`2");
    UfcGlass.Draw(expected, 35, " 2");
    Assert.Equal(expected, buffer);
    Assert.Equal(1 << 3, buffer[259 / 8] & (1 << 3));
  }

  [Fact]
  public void TheScratchpadShowsItsLastSevenCharacters()
  {
    var buffer = new byte[UfcGlass.BufferBytes];

    UfcGlass.Render(Hornet, new Dictionary<string, string> { ["UFC_ScratchPadNumberDisplay"] = "1305.000" }, buffer);

    var expected = new byte[UfcGlass.BufferBytes];
    foreach (var (cell, text) in new[] { (2, "3"), (3, "0"), (4, "5"), (5, "."), (6, "0"), (7, "0"), (8, "0") }) UfcGlass.Draw(expected, cell, text);
    Assert.Equal(expected, buffer);
  }

  [Fact]
  public void RenderingStartsFromABlankGlass()
  {
    var buffer = Enumerable.Repeat((byte)0xFF, UfcGlass.BufferBytes).ToArray();

    UfcGlass.Render(Hornet, new Dictionary<string, string>(), buffer);

    Assert.All(buffer, b => Assert.Equal(0, b));
  }

  [Fact]
  public void TheScratchpadDigitsCanSpellReady()
  {
    var buffer = new byte[UfcGlass.BufferBytes];

    UfcGlass.DrawField(buffer, UfcFill.Right, UfcMirror.ScratchpadDigits, UfcMirror.ReadyText);

    var expected = new byte[UfcGlass.BufferBytes];
    foreach (var (cell, text) in new[] { (4, "R"), (5, "E"), (6, "A"), (7, "D"), (8, "Y") }) UfcGlass.Draw(expected, cell, text);
    Assert.Equal(expected, buffer);
    Assert.All(UfcMirror.ReadyText, c => Assert.NotEqual(0, UfcGlass.Glyph(UfcShape.Digit7, c.ToString())));
    Assert.Equal(UfcGlass.Glyph(UfcShape.Digit7, "R"), UfcGlass.Glyph(UfcShape.Digit7, "r"));
    Assert.Equal(0x0079, UfcGlass.Glyph(UfcShape.Digit7, "p"));
  }

  [Fact]
  public void UfcLinesKeepTheirSpaces()
  {
    var packet = string.Join('\n', "icpinfo 1", "aircraft FA-18C_hornet", "ufc", "ufc UFC_ScratchPadNumberDisplay    .  1", "ufc UFC_OptionDisplay1 ATTH", "ufc UFC_Comm1Display  2\r", "ias 100.0000");

    var state = DcsState.Parse(packet)!;

    Assert.Equal("   .  1", state.Ufc!["UFC_ScratchPadNumberDisplay"]);
    Assert.Equal("ATTH", state.Ufc["UFC_OptionDisplay1"]);
    Assert.Equal(" 2", state.Ufc["UFC_Comm1Display"]);
    Assert.Equal(100, state.Value("ias"));
  }

  [Fact]
  public void ABlankUfcIsNotAMissingOne()
  {
    Assert.Empty(DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet\nufc")!.Ufc!);
    Assert.Null(DcsState.Parse("icpinfo 1\naircraft FA-18C_hornet")!.Ufc);
  }
}
