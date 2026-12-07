using System.Runtime.InteropServices;

namespace IcpInfo;

internal static unsafe partial class Native
{
  public const uint WmDisplayChange = 0x007E;
  public const uint DisplayDeviceAttachedToDesktop = 0x1;
  public const uint DisplayDevicePrimary = 0x4;
  public const uint EnumCurrentSettings = 0xFFFFFFFF;

  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  public struct DisplayDevice
  {
    public uint Size;
    public fixed char DeviceName[32];
    public fixed char DeviceString[128];
    public uint StateFlags;
    public fixed char DeviceId[128];
    public fixed char DeviceKey[128];
  }

  [StructLayout(LayoutKind.Explicit, Size = 220)]
  public struct DevMode
  {
    [FieldOffset(68)] public ushort Size;
    [FieldOffset(76)] public int PositionX;
    [FieldOffset(80)] public int PositionY;
    [FieldOffset(172)] public uint PelsWidth;
    [FieldOffset(176)] public uint PelsHeight;
  }

  [LibraryImport("user32.dll", EntryPoint = "EnumDisplayDevicesW")]
  public static partial int EnumDisplayDevices(char* device, uint index, DisplayDevice* displayDevice, uint flags);

  [LibraryImport("user32.dll", EntryPoint = "EnumDisplaySettingsExW")]
  public static partial int EnumDisplaySettingsEx(char* device, uint mode, DevMode* devMode, uint flags);
}
