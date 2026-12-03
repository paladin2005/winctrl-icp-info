using System.Text;

namespace IcpInfo;

internal static class Snapshot
{
  public static void Write(AppSettings settings, string path)
  {
    using var controllers = new Controllers();
    controllers.Resolve(settings.Controllers);
    Thread.Sleep(500);
    controllers.Poll();
    var values = new ControlSources(settings).Read(controllers);

    var frame = new FrameBuffer();
    new ControlsLayout(settings, DedFont.Load()).Draw(frame, values, ControlsLayout.ControllerLines(values));
    WritePbm(frame, path);
  }

  public static void WritePbm(FrameBuffer frame, string path)
  {
    using var file = File.Create(path);
    file.Write(Encoding.ASCII.GetBytes($"P4\n{FrameBuffer.Width} {FrameBuffer.Height}\n"));
    var row = new byte[IcpProtocol.RowBytes];
    for (var y = 0; y < FrameBuffer.Height; y++)
    {
      Array.Clear(row);
      for (var x = 0; x < FrameBuffer.Width; x++)
      {
        if (frame.Get(x, y)) row[x >> 3] |= (byte)(0x80 >> (x & 7));
      }

      file.Write(row);
    }
  }
}
