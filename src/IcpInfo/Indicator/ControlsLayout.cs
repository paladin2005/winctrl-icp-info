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
  private const int TextGap = 6;
  private const int LineHeight = DedFont.GlyphHeight;
  private const int InnerHeight = FrameBuffer.Height - 4;
  private const double TrimDeadband = 0.005;

  public static int ThrottleWidth(int lanes) => Math.Clamp(lanes, 1, 4) switch
  {
    1 => 12,
    2 => 13,
    _ => 15,
  };

  public static int TextColumns(ControlValues values) => (FrameBuffer.Width - TextX(values)) / DedFont.GlyphWidth;

  public static string[] ControllerLines(ControlValues values) =>
  [
    $"PIT {Signed(values.Pitch)}",
    $"ROL {Signed(values.Roll)}",
    $"RUD {Signed(values.Rudder)}",
    $"THR{ThrottleText(values.Throttles)}",
    $"BRK{Percent(values.BrakeLeft),3} {Percent(values.BrakeRight),3}",
  ];

  public void Draw(FrameBuffer frame, ControlValues values, IReadOnlyList<string> lines)
  {
    var lanes = Math.Clamp(values.Throttles.Length, 1, 4);
    var throttleWidth = ThrottleWidth(lanes);
    LaneBox(frame, ThrottleX, values.Throttles, lanes);
    foreach (var detent in values.Detents ?? [.. settings.ThrottleDetents.Select(d => d / 100)]) Detent(frame, ThrottleX, throttleWidth, detent);

    var right = ThrottleX + throttleWidth;
    if (values.ShowCollective)
    {
      var collectiveX = right + BarGap;
      VerticalBar(frame, collectiveX, CollectiveWidth, values.Collective);
      right = collectiveX + CollectiveWidth;
    }

    var boxX = right + BoxGap;
    Stick(frame, boxX, values.Roll, values.Pitch);
    StickTrim(frame, boxX, values.TrimRoll, values.TrimPitch);
    ControllerStick(frame, boxX, values.InputRoll, values.InputPitch);
    StabilizerTrimMark(frame, boxX, values.StabilizerTrim);
    if (values.ParkingBrake == true) ParkingBrakeMark(frame, boxX + 2, BoxSize - 7);
    Rudder(frame, boxX, values.Rudder);
    RudderTrim(frame, boxX, values.TrimRudder);

    LaneBox(frame, boxX + BoxSize + BoxGap, [values.BrakeLeft, values.BrakeRight], 2);

    var textX = TextX(values);
    for (var i = 0; i < Math.Min(lines.Count, 5); i++) frame.Text(font, textX, i * LineHeight, lines[i]);
  }

  private static int TextX(ControlValues values)
  {
    var right = ThrottleX + ThrottleWidth(values.Throttles.Length);
    if (values.ShowCollective) right += BarGap + CollectiveWidth;
    return right + BoxGap + BoxSize + BoxGap + ThrottleWidth(2) + TextGap;
  }

  public static string ThrottleText(double?[] throttles)
  {
    var known = throttles.OfType<double>().Select(v => (int)Math.Round(v * 100)).ToList();
    if (known.Count == 0) return "    --";
    if (known.Max() - known.Min() <= 1) return $"{known[0],5}%";
    if (known.Count == 2) return $"{known[0],3}/{known[1]}";
    return $"{known.Min(),3}-{known.Max()}";
  }

  private static void LaneBox(FrameBuffer frame, int left, double?[] values, int lanes)
  {
    var width = ThrottleWidth(lanes);
    frame.Rectangle(left, 0, width, FrameBuffer.Height);
    var lane = (width - 4 - (lanes - 1)) / lanes;
    var tops = new int[lanes];
    for (var i = 0; i < lanes; i++)
    {
      var x = left + 2 + i * (lane + 1);
      tops[i] = FrameBuffer.Height;
      if (i >= values.Length || values[i] is not { } value) continue;
      var filled = (int)Math.Round(InnerHeight * value);
      tops[i] = 2 + InnerHeight - filled;
      frame.Fill(x, tops[i], lane, filled);
    }

    for (var i = 0; i < lanes - 1; i++)
    {
      var x = left + 2 + i * (lane + 1) + lane;
      for (var y = 1; y < FrameBuffer.Height - 1; y++)
      {
        if (y < tops[i] && y < tops[i + 1]) frame.Set(x, y);
      }
    }
  }

  private static void StickTrim(FrameBuffer frame, int x, double? roll, double? pitch)
  {
    if (roll is not { } r || pitch is not { } p || (Math.Abs(r - 0.5) < TrimDeadband && Math.Abs(p - 0.5) < TrimDeadband)) return;
    var center = BoxSize / 2;
    var travel = center - 5;
    var trimX = x + center + (int)Math.Round((r * 2 - 1) * travel);
    var trimY = center + (int)Math.Round((p * 2 - 1) * travel);
    for (var d = -2; d <= 2; d++)
    {
      frame.Set(trimX + d, trimY + d);
      frame.Set(trimX + d, trimY - d);
    }
  }

  private static void ControllerStick(FrameBuffer frame, int x, double? roll, double? pitch)
  {
    if (roll is not { } r || pitch is not { } p) return;
    var center = BoxSize / 2;
    var travel = center - 5;
    var markerX = x + center + (int)Math.Round((r * 2 - 1) * travel);
    var markerY = center + (int)Math.Round((p * 2 - 1) * travel);
    frame.Rectangle(markerX - 2, markerY - 2, 5, 5);
  }

  private static void StabilizerTrimMark(FrameBuffer frame, int x, double? trim)
  {
    if (trim is not { } value) return;
    var center = BoxSize / 2;
    var y = center + (int)Math.Round((value * 2 - 1) * (center - 5));
    frame.HorizontalLine(x + BoxSize - 5, y, 4);
  }

  private static void RudderTrim(FrameBuffer frame, int x, double? rudder)
  {
    if (rudder is not { } value || Math.Abs(value - 0.5) < TrimDeadband) return;
    var trimX = x + BoxSize / 2 + (int)Math.Round((value * 2 - 1) * (BoxSize / 2 - 2));
    for (var y = RudderY + 1; y < RudderY + RudderHeight - 1; y++) frame.Invert(trimX, y);
  }

  private static void ParkingBrakeMark(FrameBuffer frame, int x, int y)
  {
    ReadOnlySpan<byte> rows = [0b011, 0b101, 0b011, 0b101, 0b011];
    for (var row = 0; row < rows.Length; row++)
    {
      for (var column = 0; column < 3; column++)
      {
        if ((rows[row] & (1 << column)) != 0) frame.Set(x + column, y + row);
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
