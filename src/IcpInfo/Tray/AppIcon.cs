using System.Buffers.Binary;

namespace IcpInfo;

internal static unsafe class AppIcon
{
  private const uint IconVersion = 0x00030000;

  public static nint Load(int size)
  {
    using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("IcpInfo.app.ico") ?? throw new InvalidOperationException("The icon resource is missing");
    var bytes = new byte[stream.Length];
    stream.ReadExactly(bytes);

    var count = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(4));
    var chosen = -1;
    var chosenSize = int.MaxValue;
    var largest = 0;
    var largestSize = 0;
    for (var i = 0; i < count; i++)
    {
      var width = bytes[6 + i * 16] == 0 ? 256 : bytes[6 + i * 16];
      if (width >= size && width < chosenSize)
      {
        chosen = i;
        chosenSize = width;
      }

      if (width > largestSize)
      {
        largest = i;
        largestSize = width;
      }
    }

    var entry = 6 + (chosen >= 0 ? chosen : largest) * 16;
    var length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(entry + 8));
    var offset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(entry + 12));
    fixed (byte* data = bytes)
    {
      return Native.CreateIconFromResourceEx(data + offset, length, 1, IconVersion, size, size, 0);
    }
  }
}
