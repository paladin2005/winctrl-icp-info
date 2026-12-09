using System.Runtime.InteropServices;

namespace IcpInfo;

internal static unsafe partial class Native
{
  public const uint WmPaint = 0x000F;
  public const uint WmTimer = 0x0113;
  public const uint WsPopup = 0x80000000;
  public const uint WsExTopmost = 0x00000008;
  public const uint WsExTransparent = 0x00000020;
  public const uint WsExToolWindow = 0x00000080;
  public const uint WsExNoActivate = 0x08000000;
  public const int SwShowNoActivate = 4;
  public const int SwHide = 0;
  public const nint HwndTopmost = -1;
  public const uint SwpNoActivate = 0x0010;
  public const uint SwpShowWindow = 0x0040;
  public const uint SrcCopy = 0x00CC0020;
  public const int TransparentBackground = 1;

  [StructLayout(LayoutKind.Sequential)]
  public struct Rect
  {
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct PaintStruct
  {
    public nint Dc;
    public int Erase;
    public Rect Paint;
    public int Restore;
    public int IncUpdate;
    public fixed byte Reserved[32];
  }

  [LibraryImport("user32.dll")]
  public static partial int ShowWindow(nint window, int command);

  [LibraryImport("user32.dll")]
  public static partial nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);

  [LibraryImport("user32.dll")]
  public static partial int GetClientRect(nint window, Rect* rect);

  [LibraryImport("user32.dll")]
  public static partial nint BeginPaint(nint window, PaintStruct* paint);

  [LibraryImport("user32.dll")]
  public static partial int EndPaint(nint window, PaintStruct* paint);

  [LibraryImport("user32.dll")]
  public static partial int FillRect(nint dc, Rect* rect, nint brush);

  [LibraryImport("user32.dll")]
  public static partial int InvalidateRect(nint window, Rect* rect, int erase);

  [LibraryImport("user32.dll")]
  public static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

  [LibraryImport("gdi32.dll")]
  public static partial nint CreateCompatibleDC(nint dc);

  [LibraryImport("gdi32.dll")]
  public static partial nint CreateCompatibleBitmap(nint dc, int width, int height);

  [LibraryImport("gdi32.dll")]
  public static partial int BitBlt(nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);

  [LibraryImport("gdi32.dll")]
  public static partial int DeleteDC(nint dc);

  [LibraryImport("gdi32.dll")]
  public static partial nint CreateSolidBrush(uint color);

  [LibraryImport("gdi32.dll")]
  public static partial nint CreatePen(int style, int width, uint color);

  [LibraryImport("gdi32.dll", EntryPoint = "CreateFontW")]
  public static partial nint CreateFont(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, char* faceName);

  [LibraryImport("gdi32.dll")]
  public static partial nint SelectObject(nint dc, nint item);

  [LibraryImport("gdi32.dll")]
  public static partial int DeleteObject(nint item);

  [LibraryImport("gdi32.dll")]
  public static partial int MoveToEx(nint dc, int x, int y, nint previous);

  [LibraryImport("gdi32.dll")]
  public static partial int LineTo(nint dc, int x, int y);

  [LibraryImport("gdi32.dll", EntryPoint = "TextOutW")]
  public static partial int TextOut(nint dc, int x, int y, char* text, int length);

  [LibraryImport("gdi32.dll")]
  public static partial uint SetTextColor(nint dc, uint color);

  [LibraryImport("gdi32.dll")]
  public static partial int SetBkMode(nint dc, int mode);
}
