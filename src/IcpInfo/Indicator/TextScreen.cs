namespace IcpInfo;

internal static class TextScreen
{
  public const int Columns = FrameBuffer.Width / DedFont.GlyphWidth;
  public const int Rows = FrameBuffer.Height / DedFont.GlyphHeight;

  public static void Draw(FrameBuffer frame, DedFont font, IEnumerable<string> lines)
  {
    var row = 0;
    foreach (var line in lines.SelectMany(Wrap).Take(Rows))
    {
      frame.Text(font, 0, row * DedFont.GlyphHeight, line);
      row++;
    }
  }

  public static IEnumerable<string> Wrap(string text)
  {
    var line = "";
    foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
      var piece = word;
      while (piece.Length > Columns)
      {
        if (line.Length > 0) yield return line;
        line = "";
        yield return piece[..Columns];
        piece = piece[Columns..];
      }

      if (line.Length == 0) line = piece;
      else if (line.Length + 1 + piece.Length <= Columns) line += " " + piece;
      else
      {
        yield return line;
        line = piece;
      }
    }

    if (line.Length > 0) yield return line;
  }
}
