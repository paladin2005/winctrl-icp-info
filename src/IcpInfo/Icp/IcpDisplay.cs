using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal sealed unsafe class IcpDisplay : IDisposable
{
  private readonly SafeFileHandle _handle;
  private readonly Thread _writer;
  private readonly AutoResetEvent _wake = new(false);
  private readonly ManualResetEventSlim _idle = new(true);
  private readonly Lock _gate = new();
  private readonly byte[] _pending = new byte[IcpProtocol.FrameBytes];
  private bool _hasPending;
  private volatile bool _stopping;
  private byte _sequence = 1;
  private long _frames;
  private long _totalTicks;
  private long _maxTicks;

  private IcpDisplay(SafeFileHandle handle, string path, UsbId usb)
  {
    _handle = handle;
    Path = path;
    Usb = usb;
    _writer = new Thread(WriterLoop) { IsBackground = true, Name = "ICP writer" };
    _writer.Start();
  }

  public string Path { get; }
  public UsbId Usb { get; }
  public bool Failed { get; private set; }
  public string? Error { get; private set; }

  public static IcpDisplay? TryOpen(UsbId usb, out string message)
  {
    var collections = HidCollections.Find(usb.VendorId, usb.ProductId);
    if (collections.Count == 0)
    {
      message = $"ICP not found (USB {usb})";
      return null;
    }

    var target = collections.FirstOrDefault(c => c.OutputReportLength == IcpProtocol.ReportLength);
    if (target is null)
    {
      message = $"ICP found, but none of its {collections.Count} HID collections takes {IcpProtocol.ReportLength}-byte output reports";
      return null;
    }

    var handle = Native.CreateFile(target.Path, Native.GenericWrite, Native.FileShareReadWrite, 0, Native.OpenExisting, 0, 0);
    if (handle.IsInvalid)
    {
      message = $"Cannot open the ICP for writing (Windows error {Marshal.GetLastPInvokeError()})";
      handle.Dispose();
      return null;
    }

    Span<byte> init = stackalloc byte[IcpProtocol.ReportLength];
    IcpProtocol.BuildInitReport(init);
    if (!Write(handle, init, out var error))
    {
      message = $"The ICP refused the init report (Windows error {error})";
      handle.Dispose();
      return null;
    }

    message = $"ICP open: {target.Path}";
    return new IcpDisplay(handle, target.Path, usb);
  }

  public void Submit(ReadOnlySpan<byte> frame)
  {
    lock (_gate)
    {
      frame.CopyTo(_pending);
      _hasPending = true;
      _idle.Reset();
    }

    _wake.Set();
  }

  public bool WaitIdle(TimeSpan timeout) => _idle.Wait(timeout);

  public string Statistics()
  {
    var frames = Interlocked.Read(ref _frames);
    if (frames == 0) return "no frames sent";
    var average = Interlocked.Read(ref _totalTicks) * 1000.0 / Stopwatch.Frequency / frames;
    var max = Interlocked.Read(ref _maxTicks) * 1000.0 / Stopwatch.Frequency;
    return $"{frames} frames sent, {average:0.0} ms per frame on average, {max:0.0} ms at most";
  }

  public void Dispose()
  {
    _stopping = true;
    _wake.Set();
    _writer.Join(TimeSpan.FromSeconds(1));
    _handle.Dispose();
    _wake.Dispose();
    _idle.Dispose();
  }

  private void WriterLoop()
  {
    var frame = new byte[IcpProtocol.FrameBytes];
    var reports = new byte[IcpProtocol.FrameReports * IcpProtocol.ReportLength];

    while (true)
    {
      _wake.WaitOne();
      if (_stopping) return;

      lock (_gate)
      {
        if (!_hasPending) continue;
        _pending.CopyTo(frame, 0);
        _hasPending = false;
      }

      var count = IcpProtocol.BuildFrameReports(frame, Usb.ProductId, ref _sequence, reports);
      var start = Stopwatch.GetTimestamp();
      for (var i = 0; i < count; i++)
      {
        if (Write(_handle, reports.AsSpan(i * IcpProtocol.ReportLength, IcpProtocol.ReportLength), out var error)) continue;
        Error = $"Writing to the ICP failed (Windows error {error})";
        Failed = true;
        _idle.Set();
        return;
      }

      var elapsed = Stopwatch.GetTimestamp() - start;
      Interlocked.Increment(ref _frames);
      Interlocked.Add(ref _totalTicks, elapsed);
      if (elapsed > Interlocked.Read(ref _maxTicks)) Interlocked.Exchange(ref _maxTicks, elapsed);

      lock (_gate)
      {
        if (!_hasPending) _idle.Set();
      }
    }
  }

  private static bool Write(SafeFileHandle handle, ReadOnlySpan<byte> report, out int error)
  {
    uint written = 0;
    fixed (byte* data = report)
    {
      if (Native.WriteFile(handle, data, (uint)report.Length, &written, 0) != 0 && written == report.Length)
      {
        error = 0;
        return true;
      }
    }

    error = Marshal.GetLastPInvokeError();
    return false;
  }
}
