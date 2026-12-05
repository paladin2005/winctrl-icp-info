using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal sealed class PtoPanel : IDisposable
{
  private readonly SafeFileHandle _handle;
  private readonly byte[] _shown = new byte[PtoProtocol.LedCount];
  private bool _known;

  private PtoPanel(SafeFileHandle handle, UsbId usb)
  {
    _handle = handle;
    Usb = usb;
  }

  public UsbId Usb { get; }

  public static PtoPanel? TryOpen(UsbId usb, out string message)
  {
    var collections = HidCollections.Find(usb.VendorId, usb.ProductId);
    if (collections.Count == 0)
    {
      message = $"PTO2 not found (USB {usb})";
      return null;
    }

    var target = collections.FirstOrDefault(c => c.OutputReportLength == PtoProtocol.ReportLength);
    if (target is null)
    {
      message = $"PTO2 found, but none of its {collections.Count} HID collections takes {PtoProtocol.ReportLength}-byte output reports";
      return null;
    }

    var handle = Native.CreateFile(target.Path, Native.GenericWrite, Native.FileShareReadWrite, 0, Native.OpenExisting, 0, 0);
    if (handle.IsInvalid)
    {
      message = $"Cannot open the PTO2 for writing (Windows error {Marshal.GetLastPInvokeError()})";
      handle.Dispose();
      return null;
    }

    message = $"PTO2 open: {target.Path}";
    return new PtoPanel(handle, usb);
  }

  public bool Show(ReadOnlySpan<byte> values, out string? error)
  {
    Span<byte> report = stackalloc byte[PtoProtocol.ReportLength];
    foreach (var led in PtoProtocol.MirroredLeds)
    {
      if (_known && _shown[led] == values[led]) continue;
      PtoProtocol.BuildLedReport(led, values[led], report);
      if (!HidCollections.Write(_handle, report, out var code))
      {
        _known = false;
        error = $"Writing to the PTO2 failed (Windows error {code})";
        return false;
      }

      _shown[led] = values[led];
    }

    _known = true;
    error = null;
    return true;
  }

  public void Forget() => _known = false;

  public void Dispose() => _handle.Dispose();
}
