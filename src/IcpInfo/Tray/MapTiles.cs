using System.Collections.Concurrent;
using System.Globalization;

namespace IcpInfo;

internal sealed record MapSource(string Name, string Url, string Attribution, int MaxZoom);

internal sealed class MapTiles(string folder, long cacheBytes, Action changed) : IDisposable
{
  public const int TileSize = 256;
  private const int MemoryTiles = 72;
  private const int Downloads = 4;
  private const long RetryMilliseconds = 60_000;

  private static readonly HttpClient Http = CreateClient();

  private readonly Dictionary<(string Source, int Z, int X, int Y), (nint Image, long Used)> _images = [];
  private readonly ConcurrentDictionary<(string Source, int Z, int X, int Y), bool> _pending = new();
  private readonly ConcurrentDictionary<(string Source, int Z, int X, int Y), long> _failed = new();
  private long _clock;
  private bool _trimmed;

  public static (double X, double Y) Project(double latitude, double longitude, int zoom)
  {
    var scale = Math.Pow(2, zoom);
    var radians = Math.Clamp(latitude, -85.0511, 85.0511) * Math.PI / 180;
    return ((longitude + 180) / 360 * scale, (1 - Math.Asinh(Math.Tan(radians)) / Math.PI) / 2 * scale);
  }

  public static string TileUrl(string template, int z, int x, int y) => template
    .Replace("{z}", z.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
    .Replace("{x}", x.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
    .Replace("{y}", y.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

  public unsafe nint Get(MapSource source, int z, int x, int y, bool request)
  {
    var count = 1 << z;
    if (y < 0 || y >= count) return 0;
    x = ((x % count) + count) % count;
    var key = (source.Name, z, x, y);
    if (_images.TryGetValue(key, out var cached))
    {
      _images[key] = (cached.Image, ++_clock);
      return cached.Image;
    }

    var path = TilePath(source, z, x, y);
    if (File.Exists(path))
    {
      nint image = 0;
      fixed (char* file = path)
      {
        nint loaded = 0;
        if (Native.GdipLoadImageFromFile(file, &loaded) == 0)
        {
          if (Native.GdipCloneBitmapAreaI(0, 0, TileSize, TileSize, Native.PixelFormat32bppPArgb, loaded, &image) != 0) image = 0;
          Native.GdipDisposeImage(loaded);
        }
      }

      if (image != 0)
      {
        Evict();
        _images[key] = (image, ++_clock);
        return image;
      }
    }

    if (request) Request(source, key, path);
    return 0;
  }

  public void Dispose()
  {
    foreach (var (image, _) in _images.Values) Native.GdipDisposeImage(image);
    _images.Clear();
  }

  private void Evict()
  {
    while (_images.Count >= MemoryTiles)
    {
      var oldest = _images.MinBy(i => i.Value.Used);
      Native.GdipDisposeImage(oldest.Value.Image);
      _images.Remove(oldest.Key);
    }
  }

  private void Request(MapSource source, (string Source, int Z, int X, int Y) key, string path)
  {
    if (_pending.Count >= Downloads) return;
    if (_failed.TryGetValue(key, out var failedAt) && Environment.TickCount64 - failedAt < RetryMilliseconds) return;
    if (!_pending.TryAdd(key, true)) return;
    _ = DownloadAsync(TileUrl(source.Url, key.Z, key.X, key.Y), key, path);
    if (_trimmed) return;
    _trimmed = true;
    _ = Task.Run(Trim);
  }

  private async Task DownloadAsync(string url, (string Source, int Z, int X, int Y) key, string path)
  {
    try
    {
      var bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      var temporary = path + ".part";
      await File.WriteAllBytesAsync(temporary, bytes).ConfigureAwait(false);
      File.Move(temporary, path, true);
      _failed.TryRemove(key, out _);
    }
    catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException or UnauthorizedAccessException)
    {
      if (_failed.IsEmpty) Log.Write($"Map tile not loaded ({url}): {exception.Message}");
      _failed[key] = Environment.TickCount64;
    }
    finally
    {
      _pending.TryRemove(key, out _);
      changed();
    }
  }

  private void Trim()
  {
    try
    {
      if (!Directory.Exists(folder)) return;
      var files = new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).OrderBy(f => f.LastWriteTimeUtc).ToList();
      var total = files.Sum(f => f.Length);
      foreach (var file in files)
      {
        if (total <= cacheBytes * 8 / 10) break;
        try
        {
          var length = file.Length;
          file.Delete();
          total -= length;
        }
        catch (IOException)
        {
        }
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Write($"Map cache not trimmed: {exception.Message}");
    }
  }

  private string TilePath(MapSource source, int z, int x, int y)
  {
    var extension = Path.GetExtension(new Uri(source.Url.Replace("{", "", StringComparison.Ordinal).Replace("}", "", StringComparison.Ordinal)).AbsolutePath);
    if (extension.Length is 0 or > 5) extension = ".img";
    return Path.Combine(folder, source.Name, z.ToString(CultureInfo.InvariantCulture), x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture) + extension);
  }

  private static HttpClient CreateClient()
  {
    var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
    client.DefaultRequestHeaders.UserAgent.ParseAdd($"ICPInfo/{Program.Version.Split('-')[0]}");
    return client;
  }
}
