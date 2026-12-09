using System.Globalization;
using System.Text.RegularExpressions;

namespace IcpInfo;

internal readonly partial record struct ScreenRect(int X, int Y, int Width, int Height)
{
  public int Right => X + Width;

  public int Bottom => Y + Height;

  public double Aspect => (double)Width / Height;

  public static ScreenRect? Parse(string? text)
  {
    if (text is null || RectText().Match(text) is not { Success: true } match) return null;
    var values = new int[4];
    for (var i = 0; i < 4; i++)
    {
      if (!int.TryParse(match.Groups[i + 1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out values[i])) return null;
    }

    return values[2] > 0 && values[3] > 0 ? new ScreenRect(values[0], values[1], values[2], values[3]) : null;
  }

  public ScreenRect Union(ScreenRect other)
  {
    var x = Math.Min(X, other.X);
    var y = Math.Min(Y, other.Y);
    return new ScreenRect(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
  }

  public bool Intersects(ScreenRect other) => other.X < Right && other.Right > X && other.Y < Bottom && other.Bottom > Y;

  public bool Contains(ScreenRect other) => other.X >= X && other.Y >= Y && other.Right <= Right && other.Bottom <= Bottom;

  public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{X},{Y},{Width}x{Height}");

  [GeneratedRegex(@"^\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(\d+)\s*x\s*(\d+)\s*$", RegexOptions.IgnoreCase)]
  private static partial Regex RectText();
}

internal sealed record DisplayScreen(string Device, ScreenRect Bounds, bool Primary, string Adapter)
{
  public bool Portrait => Bounds.Height > Bounds.Width;

  public bool IsDisplayLink => Adapter.Contains("DisplayLink", StringComparison.OrdinalIgnoreCase);
}

internal static unsafe class DisplayScreens
{
  public static List<DisplayScreen> Current()
  {
    var screens = new List<DisplayScreen>();
    var device = new Native.DisplayDevice { Size = (uint)sizeof(Native.DisplayDevice) };
    for (uint i = 0; Native.EnumDisplayDevices(null, i, &device, 0) != 0; i++)
    {
      if ((device.StateFlags & Native.DisplayDeviceAttachedToDesktop) != 0)
      {
        var mode = new Native.DevMode { Size = 220 };
        if (Native.EnumDisplaySettingsEx(device.DeviceName, Native.EnumCurrentSettings, &mode, 0) != 0)
        {
          var bounds = new ScreenRect(mode.PositionX, mode.PositionY, (int)mode.PelsWidth, (int)mode.PelsHeight);
          screens.Add(new DisplayScreen(new string(device.DeviceName), bounds, (device.StateFlags & Native.DisplayDevicePrimary) != 0, new string(device.DeviceString)));
        }
      }

      device = new Native.DisplayDevice { Size = (uint)sizeof(Native.DisplayDevice) };
    }

    return screens;
  }
}
