using System.Buffers.Binary;

namespace IcpInfo;

internal static class PtoProtocol
{
  public const string DefaultUsb = "4098:BF05";
  public const uint Part = 0xBF05;
  public const int ReportLength = 14;
  public const int LedCount = 18;
  public const int GearHandleLight = 1;

  public static readonly int[] MirroredLeds = [GearHandleLight, .. Enumerable.Range(4, 14)];

  private const byte ReportId = 0x02;
  private const byte SetLedx = 0x49;
  private const byte DataLength = 3;
  private const double MovingFrom = 0.02;
  private const double MovingTo = 0.98;

  public static void BuildLedReport(int led, byte value, Span<byte> report)
  {
    report[..ReportLength].Clear();
    report[0] = ReportId;
    BinaryPrimitives.WriteUInt32LittleEndian(report[1..], Part);
    report[5] = DataLength;
    report[6] = SetLedx;
    report[7] = (byte)led;
    report[8] = value;
  }

  public static void Evaluate(PanelLamp[] lamps, DcsState state, Span<byte> values)
  {
    values[..LedCount].Clear();
    foreach (var lamp in lamps)
    {
      var read = lamp.Value is { } key ? state.Value(key) : state.Lamps?.GetValueOrDefault(lamp.Arg);
      if (read is not { } value) continue;
      if (lamp.Inverted) value = 1 - value;
      var lit = lamp.Kind switch
      {
        LampKind.Dimmer => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255),
        LampKind.Moving => value is > MovingFrom and < MovingTo ? On(lamp.Led) : (byte)0,
        LampKind.ButtonLed => (int)Math.Round(value * 10) % 2 == 1 ? On(lamp.Led) : (byte)0,
        _ => value >= lamp.Threshold ? On(lamp.Led) : (byte)0,
      };
      values[lamp.Led] = Math.Max(values[lamp.Led], lit);
    }
  }

  public static int[] Args(PanelLamp[] lamps) => [.. lamps.Where(l => l.Value is null).Select(l => l.Arg).Distinct()];

  private static byte On(int led) => led == GearHandleLight ? (byte)255 : (byte)1;
}
