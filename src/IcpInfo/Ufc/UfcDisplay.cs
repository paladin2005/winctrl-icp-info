using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal sealed class UfcDisplay : IDisposable
{
  private readonly SafeFileHandle _handle;
  private readonly byte[] _shown = new byte[UfcGlass.BufferBytes];
  private bool _known;

  private UfcDisplay(SafeFileHandle handle, UsbId usb)
  {
    _handle = handle;
    Usb = usb;
  }

  public UsbId Usb { get; }

  public static UfcDisplay? TryOpen(UsbId usb, out string message)
  {
    var collections = HidCollections.Find(usb.VendorId, usb.ProductId);
    if (collections.Count == 0)
    {
      message = $"UFC not found (USB {usb})";
      return null;
    }

    var target = collections.FirstOrDefault(c => c.OutputReportLength == UfcProtocol.ReportLength);
    if (target is null)
    {
      message = $"UFC found, but none of its {collections.Count} HID collections takes {UfcProtocol.ReportLength}-byte output reports";
      return null;
    }

    var handle = Native.CreateFile(target.Path, Native.GenericWrite, Native.FileShareReadWrite, 0, Native.OpenExisting, 0, 0);
    if (handle.IsInvalid)
    {
      message = $"Cannot open the UFC for writing (Windows error {Marshal.GetLastPInvokeError()})";
      handle.Dispose();
      return null;
    }

    message = $"UFC open: {target.Path}";
    return new UfcDisplay(handle, usb);
  }

  public bool Show(ReadOnlySpan<byte> buffer, out string? error)
  {
    Span<byte> report = stackalloc byte[UfcProtocol.ReportLength];
    for (var group = 0; group < UfcProtocol.Groups; group++)
    {
      if (_known && !UfcProtocol.GroupChanged(_shown, buffer, group)) continue;
      UfcProtocol.BuildGroupReport(buffer, group, report);
      if (!HidCollections.Write(_handle, report, out var code))
      {
        _known = false;
        error = $"Writing to the UFC failed (Windows error {code})";
        return false;
      }

      buffer.Slice(group * UfcProtocol.GroupBytes, UfcProtocol.GroupBytes).CopyTo(_shown.AsSpan(group * UfcProtocol.GroupBytes));
    }

    _known = true;
    error = null;
    return true;
  }

  public void Forget() => _known = false;

  public void Dispose() => _handle.Dispose();
}
