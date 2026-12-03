using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal static unsafe partial class Native
{
  public const uint GenericRead = 0x80000000;
  public const uint GenericWrite = 0x40000000;
  public const uint FileShareReadWrite = 3;
  public const uint OpenExisting = 3;
  public const uint RimTypeHid = 2;
  public const uint RidiPreparsedData = 0x20000005;
  public const uint RidiDeviceName = 0x20000007;
  public const uint RidiDeviceInfo = 0x2000000b;
  public const int HidpStatusSuccess = 0x00110000;

  [StructLayout(LayoutKind.Sequential)]
  public struct RawInputDeviceList
  {
    public nint Device;
    public uint Type;
  }

  [StructLayout(LayoutKind.Explicit, Size = 32)]
  public struct RidDeviceInfo
  {
    [FieldOffset(0)] public uint Size;
    [FieldOffset(4)] public uint Type;
    [FieldOffset(8)] public uint VendorId;
    [FieldOffset(12)] public uint ProductId;
    [FieldOffset(16)] public uint VersionNumber;
    [FieldOffset(20)] public ushort UsagePage;
    [FieldOffset(22)] public ushort Usage;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct HidpCaps
  {
    public ushort Usage;
    public ushort UsagePage;
    public ushort InputReportByteLength;
    public ushort OutputReportByteLength;
    public ushort FeatureReportByteLength;
    public fixed ushort Reserved[17];
    public ushort NumberLinkCollectionNodes;
    public ushort NumberInputButtonCaps;
    public ushort NumberInputValueCaps;
    public ushort NumberInputDataIndices;
    public ushort NumberOutputButtonCaps;
    public ushort NumberOutputValueCaps;
    public ushort NumberOutputDataIndices;
    public ushort NumberFeatureButtonCaps;
    public ushort NumberFeatureValueCaps;
    public ushort NumberFeatureDataIndices;
  }

  [LibraryImport("user32.dll", SetLastError = true)]
  public static partial uint GetRawInputDeviceList(RawInputDeviceList* list, uint* count, uint size);

  [LibraryImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")]
  public static partial uint GetRawInputDeviceInfo(nint device, uint command, void* data, uint* size);

  [LibraryImport("hid.dll")]
  public static partial int HidP_GetCaps(nint preparsedData, HidpCaps* caps);

  [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
  public static partial SafeFileHandle CreateFile(string fileName, uint access, uint share, nint security, uint creation, uint flags, nint template);

  [LibraryImport("kernel32.dll", SetLastError = true)]
  public static partial int WriteFile(SafeFileHandle file, byte* buffer, uint count, uint* written, nint overlapped);
}
