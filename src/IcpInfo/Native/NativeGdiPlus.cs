using System.Runtime.InteropServices;

namespace IcpInfo;

internal static unsafe partial class Native
{
  public const int InterpolationBilinear = 3;
  public const int SmoothingAntiAlias = 4;
  public const int PixelFormat32bppPArgb = 0x000E200B;
  public const int PixelFormat32bppArgb = 0x0026200A;

  [StructLayout(LayoutKind.Sequential)]
  public struct GdiplusStartupInput
  {
    public uint Version;
    public nint DebugCallback;
    public int SuppressBackgroundThread;
    public int SuppressExternalCodecs;
  }

  [LibraryImport("gdiplus.dll")]
  public static partial int GdiplusStartup(nuint* token, GdiplusStartupInput* input, nint output);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipCreateFromHDC(nint dc, nint* graphics);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDeleteGraphics(nint graphics);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipLoadImageFromFile(char* file, nint* image);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipLoadImageFromStream(nint stream, nint* image);

  [LibraryImport("shlwapi.dll")]
  public static partial nint SHCreateMemStream(byte* data, uint length);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDisposeImage(nint image);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, nint scan0, nint* bitmap);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipBitmapGetPixel(nint bitmap, int x, int y, uint* argb);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipBitmapSetPixel(nint bitmap, int x, int y, uint argb);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipGetImageWidth(nint image, uint* width);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipGetImageHeight(nint image, uint* height);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipCloneBitmapAreaI(int x, int y, int width, int height, int format, nint source, nint* target);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDrawImageRectI(nint graphics, nint image, int x, int y, int width, int height);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDrawImageRectRectI(nint graphics, nint image, int x, int y, int width, int height, int sourceX, int sourceY, int sourceWidth, int sourceHeight, int sourceUnit, nint attributes, nint callback, nint callbackData);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipSetInterpolationMode(nint graphics, int mode);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipSetSmoothingMode(nint graphics, int mode);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipSetCompositingMode(nint graphics, int mode);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipSetPixelOffsetMode(nint graphics, int mode);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipTranslateWorldTransform(nint graphics, float x, float y, int order);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipRotateWorldTransform(nint graphics, float angle, int order);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipResetWorldTransform(nint graphics);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipCreateSolidFill(uint argb, nint* brush);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDeleteBrush(nint brush);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipFillRectangleI(nint graphics, nint brush, int x, int y, int width, int height);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipFillEllipseI(nint graphics, nint brush, int x, int y, int width, int height);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipCreatePen1(uint argb, float width, int unit, nint* pen);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDeletePen(nint pen);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDrawLineI(nint graphics, nint pen, int x1, int y1, int x2, int y2);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDrawEllipseI(nint graphics, nint pen, int x, int y, int width, int height);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipDrawPolygonI(nint graphics, nint pen, Point* points, int count);

  [LibraryImport("gdiplus.dll")]
  public static partial int GdipFillPolygon2I(nint graphics, nint brush, Point* points, int count);
}
