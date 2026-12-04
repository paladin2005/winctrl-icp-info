namespace IcpInfo;

internal sealed class FrameBuffer
{
  public const int Width = IcpProtocol.Width;
  public const int Height = IcpProtocol.Height;

  private readonly byte[] _bits = new byte[IcpProtocol.FrameBytes];

  public ReadOnlySpan<byte> Bits => _bits;

  public void Clear() => Array.Clear(_bits);

  public bool Get(int x, int y)
  {
    if ((uint)x >= Width || (uint)y >= Height) return false;
    return (_bits[y * IcpProtocol.RowBytes + (x >> 3)] & (1 << (x & 7))) != 0;
  }

  public void Set(int x, int y, bool on = true)
  {
    if ((uint)x >= Width || (uint)y >= Height) return;
    var index = y * IcpProtocol.RowBytes + (x >> 3);
    var mask = (byte)(1 << (x & 7));
    if (on) _bits[index] |= mask;
    else _bits[index] &= (byte)~mask;
  }

  public void Invert(int x, int y)
  {
    if ((uint)x >= Width || (uint)y >= Height) return;
    _bits[y * IcpProtocol.RowBytes + (x >> 3)] ^= (byte)(1 << (x & 7));
  }

  public void HorizontalLine(int x, int y, int length, int step = 1)
  {
    for (var i = 0; i < length; i += step) Set(x + i, y);
  }

  public void VerticalLine(int x, int y, int length, int step = 1)
  {
    for (var i = 0; i < length; i += step) Set(x, y + i);
  }

  public void Rectangle(int x, int y, int width, int height)
  {
    HorizontalLine(x, y, width);
    HorizontalLine(x, y + height - 1, width);
    VerticalLine(x, y, height);
    VerticalLine(x + width - 1, y, height);
  }

  public void Fill(int x, int y, int width, int height)
  {
    for (var row = 0; row < height; row++) HorizontalLine(x, y + row, width);
  }

  public void InvertLine(int x, int y, int length)
  {
    for (var i = 0; i < length; i++) Invert(x + i, y);
  }

  public void InvertBlock(int x, int y, int width, int height)
  {
    for (var row = 0; row < height; row++) InvertLine(x, y + row, width);
  }

  public void Text(DedFont font, int x, int y, string text)
  {
    for (var i = 0; i < text.Length; i++)
    {
      var glyph = font.Glyph(text[i]);
      var left = x + i * DedFont.GlyphWidth;
      for (var row = 0; row < DedFont.GlyphHeight; row++)
      {
        var bits = glyph[row];
        for (var column = 0; column < DedFont.GlyphWidth; column++)
        {
          if ((bits & (1 << column)) != 0) Set(left + column, y + row);
        }
      }
    }
  }
}
