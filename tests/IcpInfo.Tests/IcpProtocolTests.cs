using System.Buffers.Binary;

namespace IcpInfo.Tests;

public class IcpProtocolTests
{
  [Fact]
  public void InitReportMatchesDedSharp()
  {
    var report = new byte[IcpProtocol.ReportLength];
    IcpProtocol.BuildInitReport(report);
    Assert.Equal(new byte[] { 0xF0, 0x02, 0x00, 0x01, 0x00 }, report[..5]);
    Assert.All(report[5..], b => Assert.Equal(0, b));
  }

  [Fact]
  public void FrameIsSplitIntoTwentyEightReports()
  {
    var frame = new byte[IcpProtocol.FrameBytes];
    var reports = new byte[IcpProtocol.FrameReports * IcpProtocol.ReportLength];
    byte sequence = 1;

    var count = IcpProtocol.BuildFrameReports(frame, 0xBF06, ref sequence, reports);

    Assert.Equal(28, count);
    Assert.Equal(1664, IcpProtocol.CommandBytes);
    Assert.Equal(29, sequence);
    for (var i = 0; i < count; i++)
    {
      var report = reports.AsSpan(i * 64, 64);
      Assert.Equal(0xF0, report[0]);
      Assert.Equal(0x00, report[1]);
      Assert.Equal(i + 1, report[2]);
      Assert.Equal(i < count - 1 ? 60 : 44, report[3]);
    }
  }

  [Fact]
  public void CommandsCarryTheConfiguredProductId()
  {
    var reports = new byte[IcpProtocol.FrameReports * IcpProtocol.ReportLength];
    byte sequence = 1;

    IcpProtocol.BuildFrameReports(new byte[IcpProtocol.FrameBytes], 0xBF07, ref sequence, reports);

    Assert.Equal(0xBF07u, BinaryPrimitives.ReadUInt32LittleEndian(reports.AsSpan(4)));
  }

  [Fact]
  public void CommandsCarryProductIdTypeAndLength()
  {
    var frame = new byte[IcpProtocol.FrameBytes];
    frame[0] = 0x81;
    var commands = Payload(frame);

    Assert.Equal(0xBF06u, BinaryPrimitives.ReadUInt32LittleEndian(commands));
    Assert.Equal(0x102u, BinaryPrimitives.ReadUInt32LittleEndian(commands.AsSpan(4)));
    Assert.Equal(0xFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(commands.AsSpan(8)));
    Assert.Equal(0, commands[12]);
    Assert.Equal(1629u, BinaryPrimitives.ReadUInt32LittleEndian(commands.AsSpan(13)));
    Assert.Equal(new byte[4], commands[17..21]);
    Assert.Equal(0x81, commands[21]);

    var refresh = commands.AsSpan(17 + 1629);
    Assert.Equal(0xBF06u, BinaryPrimitives.ReadUInt32LittleEndian(refresh));
    Assert.Equal(0x103u, BinaryPrimitives.ReadUInt32LittleEndian(refresh[4..]));
    Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(refresh[13..]));
    Assert.Equal(18, refresh.Length);
  }

  [Fact]
  public void SequenceWrapsAround()
  {
    var frame = new byte[IcpProtocol.FrameBytes];
    var reports = new byte[IcpProtocol.FrameReports * IcpProtocol.ReportLength];
    byte sequence = 250;

    IcpProtocol.BuildFrameReports(frame, 0xBF06, ref sequence, reports);

    Assert.Equal(250, reports[2]);
    Assert.Equal(0, reports[6 * 64 + 2]);
    Assert.Equal(22, sequence);
  }

  private static byte[] Payload(byte[] frame)
  {
    var reports = new byte[IcpProtocol.FrameReports * IcpProtocol.ReportLength];
    byte sequence = 1;
    var count = IcpProtocol.BuildFrameReports(frame, 0xBF06, ref sequence, reports);
    var payload = new List<byte>();
    for (var i = 0; i < count; i++) payload.AddRange(reports.AsSpan(i * 64 + 4, reports[i * 64 + 3]).ToArray());
    return [.. payload];
  }
}
