namespace IcpInfo;

internal static class DedScreen
{
  private const int Left = (FrameBuffer.Width - DedText.Columns * DedFont.GlyphWidth) / 2;

  public static void Draw(FrameBuffer frame, DedFont font, DedText ded)
  {
    for (var row = 0; row < DedText.RowCount; row++)
    {
      var y = row * DedFont.GlyphHeight;
      for (var column = 0; column < DedText.Columns; column++)
      {
        var x = Left + column * DedFont.GlyphWidth;
        frame.Text(font, x, y, FontCharacter(ded.Rows[row][column]).ToString());
        if (ded.IsInverse(row, column)) frame.InvertBlock(x, y, DedFont.GlyphWidth, DedFont.GlyphHeight);
      }
    }
  }

  public static char FontCharacter(char dcs) => dcs switch
  {
    'a' => '\u0001',
    '*' => '\u0002',
    'o' => '^',
    'd' => '~',
    'u' => '\u007f',
    _ => dcs,
  };
}
