namespace IcpInfo;

internal enum UfcShape
{
  Alnum16,
  Digit7,
  Single,
}

internal enum UfcFill
{
  Whole,
  Pair,
  Left,
  Right,
}

internal sealed record UfcCell(UfcShape Shape, int[] Segments);

internal sealed record UfcField(string Element, UfcFill Fill, int[] Cells);

internal sealed record UfcSource(int? Indicator, UfcField[] Fields, Func<DcsState, IReadOnlyDictionary<string, string>?> Values, int[] Lamps, string[]? Params = null)
{
  public string[] CockpitParams => Params ?? [];
}

internal static class UfcGlass
{
  public const int BufferBytes = 96;

  public static int CellCount => Cells.Length;

  public static void Render(UfcSource source, IReadOnlyDictionary<string, string> values, Span<byte> buffer)
  {
    buffer[..BufferBytes].Clear();
    foreach (var field in source.Fields) DrawField(buffer, field.Fill, field.Cells, values.GetValueOrDefault(field.Element) ?? "");
  }

  public static void DrawField(Span<byte> buffer, UfcFill fill, int[] cells, string value)
  {
    switch (fill)
    {
      case UfcFill.Whole:
        Draw(buffer, cells[0], value);
        break;
      case UfcFill.Pair:
        Draw(buffer, cells[0], value.Length == 1 ? $" {value}" : value);
        break;
      case UfcFill.Left:
        for (var i = 0; i < cells.Length; i++) Draw(buffer, cells[i], i < value.Length ? value.AsSpan(i, 1) : []);
        break;
      case UfcFill.Right:
        for (var i = 0; i < cells.Length; i++)
        {
          var index = value.Length - cells.Length + i;
          Draw(buffer, cells[i], index >= 0 ? value.AsSpan(index, 1) : []);
        }

        break;
    }
  }

  public static void Draw(Span<byte> buffer, int cell, ReadOnlySpan<char> value)
  {
    var target = Cells[cell];
    var mask = Glyph(target.Shape, value);
    for (var slot = 0; slot < target.Segments.Length; slot++)
    {
      var bit = target.Segments[slot];
      if ((mask & (1 << slot)) != 0) buffer[bit / 8] |= (byte)(1 << (bit % 8));
      else buffer[bit / 8] &= (byte)~(1 << (bit % 8));
    }
  }

  public static ushort Glyph(UfcShape shape, ReadOnlySpan<char> value)
  {
    if (value.IsEmpty) return 0;
    var glyphs = shape switch
    {
      UfcShape.Alnum16 => Alnum16,
      UfcShape.Digit7 => Digit7,
      _ => Single,
    };
    if (glyphs.TryGetValue(value, out var mask)) return mask;

    Span<char> upper = stackalloc char[value.Length];
    value.ToUpperInvariant(upper);
    if (glyphs.TryGetValue(upper, out mask)) return mask;
    if (shape == UfcShape.Digit7 && Digit7Letters.TryGetValue(upper, out mask)) return mask;

    if (shape == UfcShape.Alnum16 && upper.Length == 2)
    {
      Span<char> right = [' ', upper[1]];
      if (glyphs.TryGetValue(upper[..1], out var left) && glyphs.TryGetValue(right, out var units)) return (ushort)(left | units);
    }

    var trimmed = value.Trim();
    return trimmed.Length > 0 && trimmed.Length < value.Length ? Glyph(shape, trimmed) : (ushort)0;
  }

  private static readonly UfcCell[] Cells =
  [
    new(UfcShape.Alnum16, [4, 8, 12, 15, 11, 3, 2, 0, 5, 9, 13, 14, 10, 6, 7, 1]),
    new(UfcShape.Alnum16, [20, 24, 28, 31, 27, 19, 18, 16, 21, 25, 29, 30, 26, 22, 23, 17]),
    new(UfcShape.Digit7, [36, 37, 38, 39, 34, 32, 33]),
    new(UfcShape.Digit7, [44, 45, 46, 47, 42, 40, 41]),
    new(UfcShape.Digit7, [52, 53, 54, 55, 50, 48, 49]),
    new(UfcShape.Digit7, [60, 61, 62, 63, 58, 56, 57]),
    new(UfcShape.Digit7, [68, 69, 70, 71, 66, 64, 65]),
    new(UfcShape.Digit7, [76, 77, 78, 79, 74, 72, 73]),
    new(UfcShape.Digit7, [84, 85, 86, 87, 82, 80, 81]),
    new(UfcShape.Single, [131]),
    new(UfcShape.Alnum16, [136, 140, 144, 147, 143, 135, 134, 132, 137, 141, 145, 146, 142, 138, 139, 133]),
    new(UfcShape.Alnum16, [152, 156, 160, 163, 159, 151, 150, 148, 153, 157, 161, 162, 158, 154, 155, 149]),
    new(UfcShape.Alnum16, [168, 172, 176, 179, 175, 167, 166, 164, 169, 173, 177, 178, 174, 170, 171, 165]),
    new(UfcShape.Alnum16, [184, 188, 192, 195, 191, 183, 182, 180, 185, 189, 193, 194, 190, 186, 187, 181]),
    new(UfcShape.Single, [259]),
    new(UfcShape.Alnum16, [264, 268, 272, 275, 271, 263, 262, 260, 265, 269, 273, 274, 270, 266, 267, 261]),
    new(UfcShape.Alnum16, [280, 284, 288, 291, 287, 279, 278, 276, 281, 285, 289, 290, 286, 282, 283, 277]),
    new(UfcShape.Alnum16, [296, 300, 304, 307, 303, 295, 294, 292, 297, 301, 305, 306, 302, 298, 299, 293]),
    new(UfcShape.Alnum16, [312, 316, 320, 323, 319, 311, 310, 308, 313, 317, 321, 322, 318, 314, 315, 309]),
    new(UfcShape.Single, [387]),
    new(UfcShape.Alnum16, [392, 396, 400, 403, 399, 391, 390, 388, 393, 397, 401, 402, 398, 394, 395, 389]),
    new(UfcShape.Alnum16, [408, 412, 416, 419, 415, 407, 406, 404, 409, 413, 417, 418, 414, 410, 411, 405]),
    new(UfcShape.Alnum16, [424, 428, 432, 435, 431, 423, 422, 420, 425, 429, 433, 434, 430, 426, 427, 421]),
    new(UfcShape.Alnum16, [440, 444, 448, 451, 447, 439, 438, 436, 441, 445, 449, 450, 446, 442, 443, 437]),
    new(UfcShape.Single, [515]),
    new(UfcShape.Alnum16, [520, 524, 528, 531, 527, 519, 518, 516, 521, 525, 529, 530, 526, 522, 523, 517]),
    new(UfcShape.Alnum16, [536, 540, 544, 547, 543, 535, 534, 532, 537, 541, 545, 546, 542, 538, 539, 533]),
    new(UfcShape.Alnum16, [552, 556, 560, 563, 559, 551, 550, 548, 553, 557, 561, 562, 558, 554, 555, 549]),
    new(UfcShape.Alnum16, [568, 572, 576, 579, 575, 567, 566, 564, 569, 573, 577, 578, 574, 570, 571, 565]),
    new(UfcShape.Single, [643]),
    new(UfcShape.Alnum16, [648, 652, 656, 659, 655, 647, 646, 644, 649, 653, 657, 658, 654, 650, 651, 645]),
    new(UfcShape.Alnum16, [664, 668, 672, 675, 671, 663, 662, 660, 665, 669, 673, 674, 670, 666, 667, 661]),
    new(UfcShape.Alnum16, [680, 684, 688, 691, 687, 679, 678, 676, 681, 685, 689, 690, 686, 682, 683, 677]),
    new(UfcShape.Alnum16, [696, 700, 704, 707, 703, 695, 694, 692, 697, 701, 705, 706, 702, 698, 699, 693]),
    new(UfcShape.Alnum16, [720, 723, 719, 711, 710, 708, 712, 716, 721, 722, 718, 714, 715, 709, 713, 717]),
    new(UfcShape.Alnum16, [736, 739, 735, 727, 726, 724, 728, 732, 737, 738, 734, 730, 731, 725, 729, 733]),
  ];

  private static readonly Dictionary<string, ushort> Alnum16Glyphs = new(StringComparer.Ordinal)
  {
    ["A"] = 0x88CF,
    ["B"] = 0x2A3F,
    ["C"] = 0x00F3,
    ["D"] = 0x223F,
    ["E"] = 0x80F3,
    ["F"] = 0x80C3,
    ["G"] = 0x08FB,
    ["H"] = 0x88CC,
    ["I"] = 0x2233,
    ["J"] = 0x2263,
    ["K"] = 0x94C0,
    ["L"] = 0x00F0,
    ["M"] = 0x05CC,
    ["N"] = 0x11CC,
    ["O"] = 0x00FF,
    ["P"] = 0x88C7,
    ["Q"] = 0x10FF,
    ["R"] = 0x98C7,
    ["S"] = 0x88BB,
    ["T"] = 0x2203,
    ["U"] = 0x00FC,
    ["V"] = 0x44C0,
    ["W"] = 0x50CC,
    ["X"] = 0x5500,
    ["Y"] = 0x2500,
    ["Z"] = 0x4433,
    ["/"] = 0x4400,
    ["-"] = 0x8000,
    ["*"] = 0xFF00,
    ["@"] = 0x8281,
    [" 1"] = 0x000C,
    ["a"] = 0x00E1,
    ["b"] = 0x20E1,
    ["c"] = 0x02E1,
    ["e"] = 0x8021,
    ["f"] = 0xA021,
    ["g"] = 0x8221,
    ["h"] = 0x8080,
    ["i"] = 0xA080,
    ["j"] = 0x8280,
    ["k"] = 0x80A1,
    ["l"] = 0x80E0,
    ["m"] = 0x0001,
    ["n"] = 0x2001,
    ["o"] = 0x0201,
    ["p"] = 0x80E1,
    ["q"] = 0xA0E1,
    ["s"] = 0x82E1,
    ["t"] = 0x8081,
    ["v"] = 0xA081,
    ["x"] = 0xA2C1,
    [" 2"] = 0x2816,
    [" 3"] = 0x081E,
    [" 4"] = 0x0A0C,
    [" 5"] = 0x0A1A,
    [" 6"] = 0x2A18,
    [" 7"] = 0x000E,
    [" 8"] = 0x2A1E,
    [" 9"] = 0x0A0E,
    ["`0"] = 0x22DE,
    ["`1"] = 0x00CC,
    ["`2"] = 0x28D6,
    ["`3"] = 0x08DE,
    ["`4"] = 0x0ACC,
    ["`5"] = 0x0ADA,
    ["`6"] = 0x2AD8,
    ["`7"] = 0x00CE,
    ["`8"] = 0x2ADE,
    ["`9"] = 0x0ACE,
    ["~0"] = 0xA27F,
    [" "] = 0x0000,
    ["0"] = 0x22E1,
    ["1"] = 0x2200,
    ["2"] = 0x8261,
    ["3"] = 0xA221,
    ["4"] = 0xA280,
    ["5"] = 0xA0A1,
    ["6"] = 0xA0E0,
    ["7"] = 0x2201,
    ["8"] = 0xA2E1,
    ["9"] = 0xA281,
    ["_"] = 0x8800,
    [" 0"] = 0x221E,
    ["~"] = 0x8061,
    ["  "] = 0x0000,
    ["d"] = 0x0503,
  };

  private static readonly Dictionary<string, ushort> Digit7Glyphs = new(StringComparer.Ordinal)
  {
    ["0"] = 0x003F,
    ["1"] = 0x0006,
    ["2"] = 0x005B,
    ["3"] = 0x004F,
    ["4"] = 0x0066,
    ["5"] = 0x006D,
    ["6"] = 0x007C,
    ["7"] = 0x0007,
    ["8"] = 0x007F,
    ["9"] = 0x0067,
    [" "] = 0x0000,
    ["."] = 0x005C,
    ["p"] = 0x0079,
    ["w"] = 0x0077,
    ["-"] = 0x0040,
    ["@"] = 0x0063,
    ["'"] = 0x0002,
  };

  private static readonly Dictionary<string, ushort> SingleGlyphs = new(StringComparer.Ordinal)
  {
    [":"] = 0x0001,
    [" "] = 0x0000,
  };

  private static readonly Dictionary<string, ushort> OwnDigit7Letters = new(StringComparer.Ordinal)
  {
    ["A"] = 0x0077,
    ["B"] = 0x007C,
    ["C"] = 0x0039,
    ["D"] = 0x005E,
    ["E"] = 0x0079,
    ["F"] = 0x0071,
    ["H"] = 0x0076,
    ["L"] = 0x0038,
    ["N"] = 0x0054,
    ["O"] = 0x005C,
    ["P"] = 0x0073,
    ["R"] = 0x0050,
    ["T"] = 0x0078,
    ["U"] = 0x003E,
    ["Y"] = 0x006E,
  };

  private static readonly Dictionary<string, ushort>.AlternateLookup<ReadOnlySpan<char>> Digit7Letters = OwnDigit7Letters.GetAlternateLookup<ReadOnlySpan<char>>();
  private static readonly Dictionary<string, ushort>.AlternateLookup<ReadOnlySpan<char>> Alnum16 = Alnum16Glyphs.GetAlternateLookup<ReadOnlySpan<char>>();
  private static readonly Dictionary<string, ushort>.AlternateLookup<ReadOnlySpan<char>> Digit7 = Digit7Glyphs.GetAlternateLookup<ReadOnlySpan<char>>();
  private static readonly Dictionary<string, ushort>.AlternateLookup<ReadOnlySpan<char>> Single = SingleGlyphs.GetAlternateLookup<ReadOnlySpan<char>>();
}
