using System.Buffers.Binary;

namespace IcpInfo;

internal static class UfcProtocol
{
  public const string DefaultUsb = "4098:BEDE";
  public const uint Part = 0xBED0;
  public const int ReportLength = 14;
  public const int GroupBytes = 4;
  public const int Groups = UfcGlass.BufferBytes / GroupBytes;

  private const byte ReportId = 0x02;
  private const byte SetLcds = 0x4C;
  private const byte DataLength = 6;

  public static void BuildGroupReport(ReadOnlySpan<byte> buffer, int group, Span<byte> report)
  {
    report[..ReportLength].Clear();
    report[0] = ReportId;
    BinaryPrimitives.WriteUInt32LittleEndian(report[1..], Part);
    report[5] = DataLength;
    report[6] = SetLcds;
    report[7] = (byte)group;
    buffer.Slice(group * GroupBytes, GroupBytes).CopyTo(report[8..]);
  }

  public static bool GroupChanged(ReadOnlySpan<byte> shown, ReadOnlySpan<byte> next, int group) =>
    !shown.Slice(group * GroupBytes, GroupBytes).SequenceEqual(next.Slice(group * GroupBytes, GroupBytes));
}
