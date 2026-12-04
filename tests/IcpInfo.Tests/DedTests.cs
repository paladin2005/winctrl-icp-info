namespace IcpInfo.Tests;

public class DedTests
{
  private static readonly DedFont Font = DedFont.Load();

  private static string Row(int row, string text, string inverse = "") =>
    $"ded{row} {text.PadRight(DedText.Columns)}|{inverse.PadRight(DedText.Columns, '0')}";

  [Fact]
  public void RowsKeepTheirSpacesAndBars()
  {
    var packet = string.Join('\n', "icpinfo 1", "aircraft F-16C_50", Row(0, " UHF a305.00  STPT a  1 ", "01110"), Row(4, "  |  A", ""), "ias 100.0000");

    var state = DcsState.Parse(packet)!;

    Assert.Equal(100, state.Value("ias"));
    Assert.Equal(" UHF a305.00  STPT a  1 ", state.Ded!.Rows[0]);
    Assert.Equal("  |  A".PadRight(DedText.Columns), state.Ded.Rows[4]);
    Assert.Equal(new string(' ', DedText.Columns), state.Ded.Rows[2]);
    Assert.True(state.Ded.IsInverse(0, 1));
    Assert.False(state.Ded.IsInverse(0, 4));
  }

  [Fact]
  public void APacketWithoutDedRowsHasNoDed()
  {
    var state = DcsState.Parse("icpinfo 1\naircraft F-16C_50\nded9 broken")!;

    Assert.Null(state.Ded);
  }

  [Fact]
  public void TheDedIsCentredAndInverseCellsAreLit()
  {
    var frame = new FrameBuffer();
    var state = DcsState.Parse(string.Join('\n', "icpinfo 1", Row(1, "  ", "01")))!;

    DedScreen.Draw(frame, Font, state.Ded!);

    Assert.False(frame.Get(4, 13));
    Assert.True(frame.Get(12, 13));
    Assert.True(frame.Get(19, 25));
    Assert.False(frame.Get(20, 13));
  }

  [Fact]
  public void DcsSymbolsUseTheirGlyphs()
  {
    foreach (var symbol in "a*odu")
    {
      var glyph = Font.Glyph(DedScreen.FontCharacter(symbol)).ToArray();
      Assert.Contains(glyph, row => row != 0);
      Assert.NotEqual(Font.Glyph(char.ToUpperInvariant(symbol)).ToArray(), glyph);
    }
  }

  [Fact]
  public void TheF16HasADed()
  {
    Assert.Equal(new DedSource(6, "F-16C"), AircraftProfiles.Ded("F-16C_50"));
    Assert.Null(AircraftProfiles.Ded("FA-18C_hornet"));
  }
}
