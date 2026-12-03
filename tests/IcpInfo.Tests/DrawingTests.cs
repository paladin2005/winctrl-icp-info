namespace IcpInfo.Tests;

public class DrawingTests
{
  private static readonly DedFont Font = DedFont.Load();

  [Fact]
  public void FontHasGlyphs()
  {
    Assert.Contains(Font.Glyph('A').ToArray(), row => row != 0);
    Assert.Equal(Font.Glyph('A').ToArray(), Font.Glyph('a').ToArray());
    Assert.All(Font.Glyph(' ').ToArray(), row => Assert.Equal(0, row));
    Assert.All(Font.Glyph('é').ToArray(), row => Assert.Equal(0, row));
  }

  [Fact]
  public void PixelsUseLeastSignificantBitFirst()
  {
    var frame = new FrameBuffer();
    frame.Set(0, 0);
    frame.Set(9, 1);

    Assert.Equal(0x01, frame.Bits[0]);
    Assert.Equal(0x02, frame.Bits[IcpProtocol.RowBytes + 1]);
  }

  [Theory]
  [InlineData(0.0)]
  [InlineData(0.5)]
  [InlineData(1.0)]
  public void LayoutDrawsAtTheLimits(double value)
  {
    var settings = Settings("""{ "throttle": "JOY_X", "throttle2": "JOY_Y", "collective": "JOY_Z", "roll": "JOY_RX" }""");
    settings.ThrottleDetents = [80];
    var frame = new FrameBuffer();

    new ControlsLayout(settings, Font).Draw(frame, new ControlValues(value, value, value, [value, value], value, value, value));

    Assert.Contains(frame.Bits.ToArray(), b => b != 0);
  }

  [Fact]
  public void LayoutDrawsWithoutValues()
  {
    var frame = new FrameBuffer();

    new ControlsLayout(new AppSettings(), Font).Draw(frame, new ControlValues(null, null, null, [null], null, null, null));

    Assert.False(frame.Get(16, 30));
  }

  [Fact]
  public void CollectiveBarOnlyWhenConfigured()
  {
    var framed = new FrameBuffer();
    var plain = new FrameBuffer();
    var empty = new ControlValues(null, null, null, [null], null, null, null);

    new ControlsLayout(Settings("""{ "collective": "JOY_RZ" }"""), Font).Draw(framed, empty);
    new ControlsLayout(new AppSettings(), Font).Draw(plain, empty);

    Assert.True(framed.Get(15, 30));
    Assert.False(plain.Get(15, 30));
  }

  [Theory]
  [InlineData(1, 12)]
  [InlineData(2, 13)]
  [InlineData(3, 15)]
  [InlineData(4, 15)]
  public void ThrottleBoxGrowsLittleWithEngines(int engines, int width)
  {
    var axes = string.Join(", ", AppSettings.Throttles.Take(engines).Select((t, i) => $"\"{t}\": \"{Controller.KnownAxes.ElementAt(i)}\""));

    Assert.Equal(width, new ControlsLayout(Settings($"{{ {axes} }}"), Font).ThrottleWidth);
  }

  [Fact]
  public void EngineDividerShowsAsLineWhenEmptyAndGapWhenFull()
  {
    var settings = Settings("""{ "throttle": "JOY_X", "throttle2": "JOY_Y" }""");
    var frame = new FrameBuffer();

    new ControlsLayout(settings, Font).Draw(frame, new ControlValues(null, null, null, [0.5, 0.5], null, null, null));

    Assert.True(frame.Get(7, 10));
    Assert.False(frame.Get(7, 60));
    Assert.True(frame.Get(6, 60));
    Assert.True(frame.Get(8, 60));
  }

  [Theory]
  [InlineData(new[] { 0.72 }, "   72%")]
  [InlineData(new[] { 0.72, 0.725 }, "   72%")]
  [InlineData(new[] { 0.72, 0.68 }, " 72/68")]
  [InlineData(new[] { 1.0, 0.95, 0.9 }, " 90-100")]
  public void ThrottleTextShowsOneValueWhenLeversAreTogether(double[] levers, string expected)
  {
    Assert.Equal(expected, ControlsLayout.ThrottleText([.. levers.Select(l => (double?)l)]));
  }

  [Fact]
  public void LongMessagesWrapToTheScreen()
  {
    var lines = TextScreen.Wrap("The JSON value could not be converted to System.Int32 because it is far too long").ToList();

    Assert.All(lines, line => Assert.True(line.Length <= TextScreen.Columns));
    Assert.Equal("The JSON value could not", lines[0]);
  }

  private static AppSettings Settings(string axes)
  {
    var result = SettingsFile.Parse($$"""{ "controllers": [ { "usb": "231D:012D", "axes": {{axes}} } ] }""");
    Assert.Null(result.Error);
    return result.Settings!;
  }
}
