namespace IcpInfo;

internal static class Log
{
  private const long MaxChars = 256 * 1024;

  private static readonly Lock Gate = new();
  private static StreamWriter? _writer;
  private static long _written;

  public static void Init(string path)
  {
    try
    {
      _writer = new StreamWriter(path, append: false) { AutoFlush = true };
    }
    catch (IOException)
    {
      _writer = null;
    }
    catch (UnauthorizedAccessException)
    {
      _writer = null;
    }
  }

  public static void Write(string message)
  {
    var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}";
    lock (Gate)
    {
      Console.Out.WriteLine(line);
      if (_writer is null || _written > MaxChars) return;
      _writer.WriteLine(line);
      _written += line.Length + 2;
      if (_written > MaxChars) _writer.WriteLine("(log size limit reached, nothing more is written)");
    }
  }
}
