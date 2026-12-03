using Microsoft.Win32.SafeHandles;

namespace IcpInfo;

internal static class ParentConsole
{
  private static SafeFileHandle? _output;

  public static bool Attach()
  {
    if (Native.AttachConsole(Native.AttachParentProcess) == 0) return false;
    var current = Native.GetStdHandle(Native.StdOutputHandle);
    if (current != 0 && current != -1) return true;

    _output = Native.CreateFile("CONOUT$", Native.GenericRead | Native.GenericWrite, Native.FileShareReadWrite, 0, Native.OpenExisting, 0, 0);
    if (!_output.IsInvalid) Native.SetStdHandle(Native.StdOutputHandle, _output.DangerousGetHandle());
    return true;
  }
}
