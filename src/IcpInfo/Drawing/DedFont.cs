using System.Buffers.Binary;

namespace IcpInfo;

internal sealed class DedFont
{
  public const int GlyphWidth = 8;
  public const int GlyphHeight = 13;

  private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890\u0001()<>[]+-\u0002/=^|~\u007f.,!?:;&_'\"%#@{} ";

  private readonly byte[] _rows;
  private readonly int _space;

  private DedFont(byte[] rows)
  {
    _rows = rows;
    _space = Characters.IndexOf(' ');
  }

  public ReadOnlySpan<byte> Glyph(char character)
  {
    var index = Characters.IndexOf(char.ToUpperInvariant(character));
    if (index < 0 || character < ' ') index = _space;
    return _rows.AsSpan(index * GlyphHeight, GlyphHeight);
  }

  public static DedFont Load()
  {
    using var stream = typeof(DedFont).Assembly.GetManifestResourceStream("IcpInfo.ded_font.bmp") ?? throw new InvalidOperationException("The DED font resource is missing");
    using var memory = new MemoryStream();
    stream.CopyTo(memory);
    return new DedFont(ReadGlyphs(memory.ToArray()));
  }

  private static byte[] ReadGlyphs(byte[] bmp)
  {
    var pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(10));
    var headerSize = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(14));
    var width = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(18));
    var height = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(22));
    var bitsPerPixel = BinaryPrimitives.ReadUInt16LittleEndian(bmp.AsSpan(28));
    if (bitsPerPixel != 8 || Math.Abs(height) != GlyphHeight) throw new InvalidDataException("Unexpected DED font bitmap format");

    var palette = 14 + headerSize;
    var stride = (width + 3) & ~3;
    var glyphs = width / GlyphWidth;
    var rows = new byte[glyphs * GlyphHeight];

    for (var y = 0; y < GlyphHeight; y++)
    {
      var sourceRow = height > 0 ? GlyphHeight - 1 - y : y;
      for (var x = 0; x < glyphs * GlyphWidth; x++)
      {
        var color = bmp[pixelOffset + sourceRow * stride + x];
        var entry = palette + color * 4;
        if (bmp[entry] + bmp[entry + 1] + bmp[entry + 2] == 0) continue;
        rows[(x / GlyphWidth) * GlyphHeight + y] |= (byte)(1 << (x % GlyphWidth));
      }
    }

    return rows;
  }
}
