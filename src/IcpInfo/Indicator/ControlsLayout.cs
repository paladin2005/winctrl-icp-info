using System.Globalization;

namespace IcpInfo;

internal sealed class ControlsLayout(AppSettings settings, DedFont font)
{
  private const int ThrottleX = 1;
  private const int CollectiveWidth = 6;
  private const int BarGap = 2;
  private const int BoxGap = 5;
  private const int BoxSize = 57;
  private const int RudderY = 59;
  private const int RudderHeight = 6;
  private const int BrakeWidth = 7;
  private const int TextGap = 6;
  private const int LineHeight = DedFont.GlyphHeight;
  private const int InnerHeight = FrameBuffer.Height - 4;

  private readonly int _lanes = Math.Clamp(settings.ThrottleLanes().Count, 1, 4);
  private readonly bool _collective = settings.HasCollective();

  public int ThrottleWidth => _lanes switch
  {
    1 => 12,
    2 => 13,
    _ => 15,
  };

  public void Draw(FrameBuffer frame, ControlValues values)
  {
    Throttle(frame, values.Throttles);
    foreach (var detent in settings.ThrottleDetents) Detent(frame, ThrottleX, ThrottleWidth, detent / 100);

    var right = ThrottleX + ThrottleWidth;
    if (_collective)
    {
      var collectiveX = right + BarGap;
      VerticalBar(frame, collectiveX, CollectiveWidth, values.Collective);
      right = collectiveX + CollectiveWidth;
    }

    var boxX = right + BoxGap;
    Stick(frame, boxX, values.Roll, values.Pitch);
    Rudder(frame, boxX, values.Rudder);

    var brakeX = boxX + BoxSize + BoxGap;
    VerticalBar(frame, brakeX, BrakeWidth, values.BrakeLeft);
    VerticalBar(frame, brakeX + BrakeWidth + BarGap, BrakeWidth, values.BrakeRight);

    var textX = brakeX + 2 * BrakeWidth + BarGap + TextGap;
    frame.Text(font, textX, 0, $"PIT {Signed(values.Pitch)}");
    frame.Text(font, textX, LineHeight, $"ROL {Signed(values.Roll)}");
    frame.Text(font, textX, 2 * LineHeight, $"RUD {Signed(values.Rudder)}");
    frame.Text(font, textX, 3 * LineHeight, $"THR{ThrottleText(values.Throttles)}");
    frame.Text(font, textX, 4 * LineHeight, $"BRK{Percent(values.BrakeLeft),3} {Percent(values.BrakeRight),3}");
  }

  public static string ThrottleText(double?[] throttles)
  {
    var known = throttles.OfType<double>().Select(v => (int)Math.Round(v * 100)).ToList();
    if (known.Count == 0) return "    --";
    if (known.Max() - known.Min() <= 1) return $"{known[0],5}%";
    if (known.Count == 2) return $"{known[0],3}/{known[1]}";
    return $"{known.Min(),3}-{known.Max()}";
  }

  private void Throttle(FrameBuffer frame, double?[] throttles)
  {
    var width = ThrottleWidth;
    frame.Rectangle(ThrottleX, 0, width, FrameBuffer.Height);
    var lane = (width - 4 - (_lanes - 1)) / _lanes;
    var tops = new int[_lanes];
    for (var i = 0; i < _lanes; i++)
    {
      var x = ThrottleX + 2 + i * (lane + 1);
      tops[i] = FrameBuffer.Height;
      if (i >= throttles.Length || throttles[i] is not { } value) continue;
      var filled = (int)Math.Round(InnerHeight * value);
      tops[i] = 2 + InnerHeight - filled;
      frame.Fill(x, tops[i], lane, filled);
    }

    for (var i = 0; i < _lanes - 1; i++)
    {
      var x = ThrottleX + 2 + i * (lane + 1) + lane;
      for (var y = 1; y < FrameBuffer.Height - 1; y++)
      {
        if (y < tops[i] && y < tops[i + 1]) frame.Set(x, y);
      }
    }
  }

  private static void VerticalBar(FrameBuffer frame, int x, int width, double? value)
  {
    frame.Rectangle(x, 0, width, FrameBuffer.Height);
    if (value is not { } v) return;
    var filled = (int)Math.Round(InnerHeight * v);
    frame.Fill(x + 2, 2 + InnerHeight - filled, width - 4, filled);
  }

  private static void Detent(FrameBuffer frame, int x, int width, double position)
  {
    if (position <= 0 || position >= 1) return;
    var y = 2 + InnerHeight - (int)Math.Round(InnerHeight * position);
    frame.InvertLine(x + 1, y, width - 2);
    frame.Set(x - 1, y);
    frame.Set(x + width, y);
  }

  private static void Stick(FrameBuffer frame, int x, double? roll, double? pitch)
  {
    frame.Rectangle(x, 0, BoxSize, BoxSize);
    var center = BoxSize / 2;
    frame.HorizontalLine(x + 2, center, BoxSize - 4, 3);
    frame.VerticalLine(x + center, 2, BoxSize - 4, 3);
    if (roll is not { } r || pitch is not { } p) return;

    var travel = center - 5;
    var markerX = x + center + (int)Math.Round((r * 2 - 1) * travel);
    var markerY = center + (int)Math.Round((p * 2 - 1) * travel);
    frame.HorizontalLine(markerX - 4, markerY, 9);
    frame.VerticalLine(markerX, markerY - 4, 9);
    frame.Fill(markerX - 1, markerY - 1, 3, 3);
  }

  private static void Rudder(FrameBuffer frame, int x, double? rudder)
  {
    frame.Rectangle(x, RudderY, BoxSize, RudderHeight);
    var center = x + BoxSize / 2;
    frame.Set(center, RudderY - 1);
    if (rudder is not { } value) return;

    var end = center + (int)Math.Round((value * 2 - 1) * (BoxSize / 2 - 2));
    frame.Fill(Math.Min(center, end), RudderY + 2, Math.Abs(end - center) + 1, RudderHeight - 4);
  }

  private static string Signed(double? value) => value is { } v ? (v * 2 - 1).ToString("+0.00;-0.00;+0.00", CultureInfo.InvariantCulture) : "   --";

  private static string Percent(double? value) => value is { } v ? ((int)Math.Round(v * 100)).ToString(CultureInfo.InvariantCulture) : "--";
}
