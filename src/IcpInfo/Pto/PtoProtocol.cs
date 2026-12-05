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

  public static void Evaluate(PanelLamp[] lamps, IReadOnlyDictionary<int, double> args, Span<byte> values)
  {
    values[..LedCount].Clear();
    foreach (var lamp in lamps)
    {
      if (!args.TryGetValue(lamp.Arg, out var value)) continue;
      if (lamp.Inverted) value = 1 - value;
      values[lamp.Led] = lamp.Kind == LampKind.Dimmer
        ? (byte)Math.Round(Math.Clamp(value, 0, 1) * 255)
        : value >= lamp.Threshold ? (byte)1 : (byte)0;
    }
  }
}
