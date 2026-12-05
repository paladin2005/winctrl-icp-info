using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal sealed record HidCollection(string Path, ushort VendorId, ushort ProductId, ushort UsagePage, ushort Usage, ushort InputReportLength, ushort OutputReportLength);

internal static unsafe class HidCollections
{
  public static List<HidCollection> Find(ushort vendorId, ushort productId)
  {
    var result = new List<HidCollection>();
    uint count = 0;
    var itemSize = (uint)sizeof(Native.RawInputDeviceList);
    if (Native.GetRawInputDeviceList(null, &count, itemSize) == uint.MaxValue || count == 0) return result;

    var list = new Native.RawInputDeviceList[count];
    fixed (Native.RawInputDeviceList* items = list)
    {
      count = Native.GetRawInputDeviceList(items, &count, itemSize);
      if (count == uint.MaxValue) return result;
    }

    for (var i = 0; i < count; i++)
    {
      if (list[i].Type != Native.RimTypeHid) continue;
      var info = new Native.RidDeviceInfo { Size = (uint)sizeof(Native.RidDeviceInfo) };
      var size = info.Size;
      if (Native.GetRawInputDeviceInfo(list[i].Device, Native.RidiDeviceInfo, &info, &size) == uint.MaxValue) continue;
      if (info.VendorId != vendorId || info.ProductId != productId) continue;
      if (ReadPath(list[i].Device) is not { } path) continue;
      var caps = ReadCaps(list[i].Device);
      result.Add(new HidCollection(path, vendorId, productId, info.UsagePage, info.Usage, caps.InputReportByteLength, caps.OutputReportByteLength));
    }

    return result;
  }

  public static bool Write(SafeFileHandle handle, ReadOnlySpan<byte> report, out int error)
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

  private static string? ReadPath(nint device)
  {
    uint chars = 0;
    Native.GetRawInputDeviceInfo(device, Native.RidiDeviceName, null, &chars);
    if (chars == 0) return null;
    var buffer = new char[chars];
    fixed (char* text = buffer)
    {
      if (Native.GetRawInputDeviceInfo(device, Native.RidiDeviceName, text, &chars) == uint.MaxValue) return null;
    }

    return new string(buffer).TrimEnd('\0');
  }

  private static Native.HidpCaps ReadCaps(nint device)
  {
    var caps = default(Native.HidpCaps);
    uint size = 0;
    Native.GetRawInputDeviceInfo(device, Native.RidiPreparsedData, null, &size);
    if (size == 0) return caps;
    var data = NativeMemory.Alloc(size);
    try
    {
      if (Native.GetRawInputDeviceInfo(device, Native.RidiPreparsedData, data, &size) == uint.MaxValue) return caps;
      Native.HidP_GetCaps((nint)data, &caps);
      return caps;
    }
    finally
    {
      NativeMemory.Free(data);
    }
  }
}
