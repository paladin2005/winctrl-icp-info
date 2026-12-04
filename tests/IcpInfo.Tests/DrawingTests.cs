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

    var values = new ControlValues(value, value, value, [value, value], value, value, value, true);
    new ControlsLayout(settings, Font).Draw(frame, values, ControlsLayout.ControllerLines(values));

    Assert.Contains(frame.Bits.ToArray(), b => b != 0);
  }

  [Fact]
  public void LayoutDrawsWithoutValues()
  {
    var frame = new FrameBuffer();

    var values = new ControlValues(null, null, null, [null], null, null, null, false);
    new ControlsLayout(new AppSettings(), Font).Draw(frame, values, ControlsLayout.ControllerLines(values));

    Assert.False(frame.Get(16, 30));
  }

  [Fact]
  public void CollectiveBarOnlyWhenConfigured()
  {
    var framed = new FrameBuffer();
    var plain = new FrameBuffer();
    new ControlsLayout(new AppSettings(), Font).Draw(framed, new ControlValues(null, null, null, [null], null, null, null, true), []);
    new ControlsLayout(new AppSettings(), Font).Draw(plain, new ControlValues(null, null, null, [null], null, null, null, false), []);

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
    Assert.Equal(width, ControlsLayout.ThrottleWidth(engines));
  }

  [Fact]
  public void TextMovesRightWithMoreEnginesAndACollective()
  {
    Assert.Equal(12, ControlsLayout.TextColumns(new ControlValues(null, null, null, [null], null, null, null, false)));
    Assert.Equal(11, ControlsLayout.TextColumns(new ControlValues(null, null, null, [null, null, null, null], null, null, null, true)));
  }

  [Fact]
  public void ParkingBrakeShowsATinyBInTheStickBox()
  {
    var set = new FrameBuffer();
    var released = new FrameBuffer();
    var values = new ControlValues(null, null, null, [null], null, null, null, false);

    new ControlsLayout(new AppSettings(), Font).Draw(set, values with { ParkingBrake = true }, []);
    new ControlsLayout(new AppSettings(), Font).Draw(released, values with { ParkingBrake = false }, []);

    Assert.True(set.Get(20, 50));
    Assert.False(set.Get(22, 50));
    Assert.True(set.Get(22, 51));
    Assert.False(released.Get(20, 50));
  }

  [Fact]
  public void TrimShowsAsASmallXOnlyWhenOffCenter()
  {
    var trimmed = new FrameBuffer();
    var centered = new FrameBuffer();
    var values = new ControlValues(null, null, null, [null], null, null, null, false);

    new ControlsLayout(new AppSettings(), Font).Draw(trimmed, values with { TrimRoll = 0.5, TrimPitch = 0.0, TrimRudder = 1.0 }, []);
    new ControlsLayout(new AppSettings(), Font).Draw(centered, values with { TrimRoll = 0.5, TrimPitch = 0.5, TrimRudder = 0.5 }, []);

    Assert.True(trimmed.Get(44, 3));
    Assert.True(trimmed.Get(48, 7));
    Assert.True(trimmed.Get(44, 7));
    Assert.True(trimmed.Get(72, 61));
    Assert.False(centered.Get(44, 26));
    Assert.False(centered.Get(46, 61));
  }

  [Fact]
  public void ControllerStickIsASmallHollowSquare()
  {
    var frame = new FrameBuffer();

    new ControlsLayout(new AppSettings(), Font).Draw(frame, new ControlValues(null, null, null, [null], null, null, null, false) with { InputRoll = 0.5, InputPitch = 0.0 }, []);

    Assert.True(frame.Get(44, 3));
    Assert.True(frame.Get(48, 7));
    Assert.False(frame.Get(45, 4));
  }

  [Fact]
  public void StabilizerTrimIsATickOnTheRightEdgeOfTheStickBox()
  {
    var frame = new FrameBuffer();

    new ControlsLayout(new AppSettings(), Font).Draw(frame, new ControlValues(null, null, null, [null], null, null, null, false) with { StabilizerTrim = 0.75 }, []);

    Assert.True(frame.Get(70, 40));
    Assert.True(frame.Get(73, 40));
    Assert.False(frame.Get(69, 40));
    Assert.False(frame.Get(73, 39));
  }

  [Fact]
  public void ToeBrakesShareOneBox()
  {
    var frame = new FrameBuffer();

    new ControlsLayout(new AppSettings(), Font).Draw(frame, new ControlValues(null, null, null, [null], 1.0, 1.0, null, false), []);

    Assert.True(frame.Get(80, 0));
    Assert.True(frame.Get(92, 30));
    Assert.False(frame.Get(86, 30));
    Assert.True(frame.Get(85, 30));
    Assert.True(frame.Get(87, 30));
    Assert.True(frame.Get(86, 1));
  }

  [Fact]
  public void EngineDividerShowsAsLineWhenEmptyAndGapWhenFull()
  {
    var settings = Settings("""{ "throttle": "JOY_X", "throttle2": "JOY_Y" }""");
    var frame = new FrameBuffer();

    new ControlsLayout(settings, Font).Draw(frame, new ControlValues(null, null, null, [0.5, 0.5], null, null, null, false), []);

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
