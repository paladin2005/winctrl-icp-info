using System.Buffers.Binary;

namespace IcpInfo;

internal static class IcpProtocol
{
  public const string DefaultUsb = "4098:BF06";
  public const int Width = 200;
  public const int Height = 65;
  public const int RowBytes = Width / 8;
  public const int FrameBytes = RowBytes * Height;
  public const int ReportLength = 64;
  public const int PayloadLength = ReportLength - 4;

  private const byte ReportId = 0xF0;
  private const byte InitOperation = 0x02;
  private const uint WriteDisplayMemory = 0x102;
  private const uint RefreshDisplay = 0x103;
  private const uint TimeStamp = 0xFFFF;
  private const int CommandHeaderLength = 17;
  private const int MemoryPrefixLength = 4;

  public const int CommandBytes = CommandHeaderLength + MemoryPrefixLength + FrameBytes + CommandHeaderLength + 1;
  public const int FrameReports = (CommandBytes + PayloadLength - 1) / PayloadLength;

  public static void BuildInitReport(Span<byte> report)
  {
    report[..ReportLength].Clear();
    report[0] = ReportId;
    report[1] = InitOperation;
    report[3] = 1;
  }

  public static int BuildFrameReports(ReadOnlySpan<byte> frame, ushort productId, ref byte sequence, Span<byte> reports)
  {
    Span<byte> commands = stackalloc byte[CommandBytes];
    commands.Clear();
    WriteCommandHeader(commands, productId, WriteDisplayMemory, MemoryPrefixLength + FrameBytes);
    frame[..FrameBytes].CopyTo(commands[(CommandHeaderLength + MemoryPrefixLength)..]);
    var refresh = CommandHeaderLength + MemoryPrefixLength + FrameBytes;
    WriteCommandHeader(commands[refresh..], productId, RefreshDisplay, 1);

    for (var i = 0; i < FrameReports; i++)
    {
      var report = reports.Slice(i * ReportLength, ReportLength);
      var payload = commands[(i * PayloadLength)..];
      var length = Math.Min(PayloadLength, payload.Length);
      report.Clear();
      report[0] = ReportId;
      report[2] = sequence++;
      report[3] = (byte)length;
      payload[..length].CopyTo(report[4..]);
    }

    return FrameReports;
  }

  private static void WriteCommandHeader(Span<byte> target, ushort productId, uint command, int dataLength)
  {
    BinaryPrimitives.WriteUInt32LittleEndian(target, productId);
    BinaryPrimitives.WriteUInt32LittleEndian(target[4..], command);
    BinaryPrimitives.WriteUInt32LittleEndian(target[8..], TimeStamp);
    BinaryPrimitives.WriteUInt32LittleEndian(target[13..], (uint)dataLength);
  }
}
