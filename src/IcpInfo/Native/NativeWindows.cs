using System.Runtime.InteropServices;

namespace IcpInfo;

internal static unsafe partial class Native
{
  public const uint WmNull = 0x0000;
  public const uint WmDestroy = 0x0002;
  public const uint WmClose = 0x0010;
  public const uint WmEndSession = 0x0016;
  public const uint WmLButtonUp = 0x0202;
  public const uint WmRButtonUp = 0x0205;
  public const uint WmApp = 0x8000;

  public const uint NimAdd = 0;
  public const uint NimModify = 1;
  public const uint NimDelete = 2;
  public const uint NifMessage = 0x01;
  public const uint NifIcon = 0x02;
  public const uint NifTip = 0x04;

  public const uint MfString = 0x0000;
  public const uint MfGrayed = 0x0001;
  public const uint MfChecked = 0x0008;
  public const uint MfSeparator = 0x0800;
  public const uint MfPopup = 0x0010;
  public const uint TpmRightButton = 0x0002;
  public const uint TpmNoNotify = 0x0080;
  public const uint TpmReturnCmd = 0x0100;

  public const int SmCxSmIcon = 49;
  public const int StdOutputHandle = -11;
  public const uint AttachParentProcess = 0xFFFFFFFF;

  [StructLayout(LayoutKind.Sequential)]
  public struct WndClassEx
  {
    public uint Size;
    public uint Style;
    public delegate* unmanaged<nint, uint, nint, nint, nint> WindowProc;
    public int ClassExtra;
    public int WindowExtra;
    public nint Instance;
    public nint Icon;
    public nint Cursor;
    public nint Background;
    public char* MenuName;
    public char* ClassName;
    public nint SmallIcon;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct Msg
  {
    public nint Window;
    public uint Message;
    public nint WParam;
    public nint LParam;
    public uint Time;
    public int X;
    public int Y;
    public uint Private;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct Point
  {
    public int X;
    public int Y;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct NotifyIconData
  {
    public uint Size;
    public nint Window;
    public uint Id;
    public uint Flags;
    public uint CallbackMessage;
    public nint Icon;
    public fixed char Tip[128];
    public uint State;
    public uint StateMask;
    public fixed char Info[256];
    public uint TimeoutOrVersion;
    public fixed char InfoTitle[64];
    public uint InfoFlags;
    public Guid Item;
    public nint BalloonIcon;
  }

  [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
  public static partial ushort RegisterClassEx(WndClassEx* windowClass);

  [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true)]
  public static partial nint CreateWindowEx(uint exStyle, char* className, char* windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

  [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
  public static partial nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
  public static partial int GetMessage(Msg* message, nint window, uint filterMin, uint filterMax);

  [LibraryImport("user32.dll")]
  public static partial int TranslateMessage(Msg* message);

  [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
  public static partial nint DispatchMessage(Msg* message);

  [LibraryImport("user32.dll")]
  public static partial void PostQuitMessage(int exitCode);

  [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
  public static partial int PostMessage(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll")]
  public static partial int DestroyWindow(nint window);

  [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW")]
  public static partial uint RegisterWindowMessage(char* name);

  [LibraryImport("user32.dll")]
  public static partial nint CreatePopupMenu();

  [LibraryImport("user32.dll", EntryPoint = "AppendMenuW")]
  public static partial int AppendMenu(nint menu, uint flags, nuint id, char* text);

  [LibraryImport("user32.dll")]
  public static partial int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rect);

  [LibraryImport("user32.dll")]
  public static partial int DestroyMenu(nint menu);

  [LibraryImport("user32.dll")]
  public static partial int SetForegroundWindow(nint window);

  [LibraryImport("user32.dll")]
  public static partial int GetCursorPos(Point* point);

  [LibraryImport("user32.dll")]
  public static partial int GetSystemMetrics(int index);

  [LibraryImport("user32.dll")]
  public static partial nint CreateIconFromResourceEx(byte* data, uint size, int isIcon, uint version, int width, int height, uint flags);

  [LibraryImport("user32.dll")]
  public static partial int DestroyIcon(nint icon);

  [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
  public static partial int ShellNotifyIcon(uint message, NotifyIconData* data);

  [LibraryImport("shell32.dll", EntryPoint = "ShellExecuteW")]
  public static partial nint ShellExecute(nint window, char* operation, char* file, char* parameters, char* directory, int show);

  [LibraryImport("shell32.dll")]
  public static partial int SHGetKnownFolderPath(Guid* folderId, uint flags, nint token, char** path);

  [LibraryImport("ole32.dll")]
  public static partial void CoTaskMemFree(void* memory);

  public static string? SavedGamesFolder()
  {
    var savedGames = new Guid("4C5C32FF-BB9D-43b0-B5B4-2D72E54EAAA4");
    char* path = null;
    try
    {
      return SHGetKnownFolderPath(&savedGames, 0, 0, &path) == 0 ? new string(path) : null;
    }
    finally
    {
      if (path != null) CoTaskMemFree(path);
    }
  }

  [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
  public static partial nint GetModuleHandle(nint name);

  [LibraryImport("kernel32.dll")]
  public static partial int AttachConsole(uint processId);

  [LibraryImport("kernel32.dll")]
  public static partial nint GetStdHandle(int handle);

  [LibraryImport("kernel32.dll")]
  public static partial int SetStdHandle(int handle, nint value);
}
