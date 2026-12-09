using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace IcpInfo;

internal static unsafe class ScreenTest
{
  private const string ClassName = "IcpInfoScreenTest";
  private const int Step = 8;
  private const int LabelEvery = 16;
  private const uint Black = 0x000000;
  private const uint Green = 0x13FF79;
  private const uint Amber = 0x00BFFF;
  private const uint White = 0xFFFFFF;

  public static int Run(IReadOnlyList<ScreenRect> screens, int seconds)
  {
    var instance = Native.GetModuleHandle(0);
    fixed (char* className = ClassName)
    fixed (char* title = "ICP Info screen test")
    {
      var windowClass = new Native.WndClassEx { Size = (uint)sizeof(Native.WndClassEx), WindowProc = &WindowProc, Instance = instance, ClassName = className };
      if (Native.RegisterClassEx(&windowClass) == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
      nint first = 0;
      foreach (var screen in screens)
      {
        var window = Native.CreateWindowEx(Native.WsExTopmost | Native.WsExToolWindow | Native.WsExNoActivate | Native.WsExTransparent, className, title, Native.WsPopup, screen.X, screen.Y, screen.Width, screen.Height, 0, 0, instance, 0);
        if (window == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        Native.ShowWindow(window, Native.SwShowNoActivate);
        if (first == 0) first = window;
      }

      Native.SetTimer(first, 1, (uint)seconds * 1000, 0);
    }

    Native.Msg message;
    while (Native.GetMessage(&message, 0, 0, 0) > 0)
    {
      Native.TranslateMessage(&message);
      Native.DispatchMessage(&message);
    }

    return 0;
  }

  [UnmanagedCallersOnly]
  private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
  {
    switch (message)
    {
      case Native.WmPaint:
        Paint(window);
        return 0;
      case Native.WmTimer:
        Native.PostQuitMessage(0);
        return 0;
    }

    return Native.DefWindowProc(window, message, wParam, lParam);
  }

  private static void Paint(nint window)
  {
    Native.PaintStruct paint;
    var dc = Native.BeginPaint(window, &paint);
    Native.Rect client;
    Native.GetClientRect(window, &client);
    var width = client.Right;
    var height = client.Bottom;

    var background = Native.CreateSolidBrush(Black);
    Native.FillRect(dc, &client, background);
    Native.DeleteObject(background);

    nint font;
    fixed (char* face = "Consolas")
    {
      font = Native.CreateFont(-13, 0, 0, 0, 700, 0, 0, 0, 0, 0, 0, 0, 0, face);
    }

    var oldFont = Native.SelectObject(dc, font);
    Native.SetBkMode(dc, Native.TransparentBackground);
    var green = Native.CreatePen(0, 1, Green);
    var amber = Native.CreatePen(0, 1, Amber);
    var oldPen = Native.SelectObject(dc, green);

    for (var d = 0; d <= height / 2 - Step; d += Step)
    {
      var labelled = d % LabelEvery == 0;
      Native.SelectObject(dc, labelled ? green : amber);
      if (d <= width / 2 - Step)
      {
        Line(dc, d, d, d, height - 1 - d);
        Line(dc, width - 1 - d, d, width - 1 - d, height - 1 - d);
      }

      var left = d <= width / 2 - Step ? d : 0;
      Line(dc, left, d, width - 1 - left, d);
      Line(dc, left, height - 1 - d, width - 1 - left, height - 1 - d);
      if (!labelled) continue;

      var text = d.ToString(CultureInfo.InvariantCulture);
      var slot = d / LabelEvery % 4;
      Native.SetTextColor(dc, White);
      var x = width / 2 - 80 + slot * 44;
      Text(dc, x, d + 1, text);
      Text(dc, x, height - 15 - d, text);
      if (d > width / 2 - Step) continue;
      var y = height / 2 - 40 + slot * 22;
      Text(dc, d + 3, y, text);
      Text(dc, width - 3 - d - text.Length * 8, y, text);
    }

    Native.SelectObject(dc, oldPen);
    Native.SelectObject(dc, oldFont);
    Native.DeleteObject(green);
    Native.DeleteObject(amber);
    Native.DeleteObject(font);
    Native.EndPaint(window, &paint);
  }

  private static void Line(nint dc, int x1, int y1, int x2, int y2)
  {
    Native.MoveToEx(dc, x1, y1, 0);
    Native.LineTo(dc, x2, y2);
  }

  private static void Text(nint dc, int x, int y, string text)
  {
    fixed (char* characters = text)
    {
      Native.TextOut(dc, x, y, characters, text.Length);
    }
  }
}
