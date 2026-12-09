using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace IcpInfo;

internal sealed record MapLayers(bool Route, bool Airfields, bool Beacons, bool RangeRings, bool Nearest, bool Trail, bool SpeedLine);

internal sealed record MapView(ScreenRect Area, string Mode, int Zoom, string Title, string Text)
{
  public MapSource? Source { get; init; }
  public double? Latitude { get; init; }
  public double? Longitude { get; init; }
  public double Heading { get; init; }
  public bool HeadingUp { get; init; }
  public long CacheBytes { get; init; }
  public bool Metric { get; init; }
  public MapLayers Layers { get; init; } = new(true, true, true, true, true, true, true);
  public double Speed { get; init; }
  public MapSymbol Symbol { get; init; } = MapSymbols.Fighter;
  public string? Icon { get; init; }
  public IReadOnlyList<(double Latitude, double Longitude)>? Route { get; init; }
  public int? Goto { get; init; }
  public IReadOnlyList<MapPoint>? Airfields { get; init; }
}

internal sealed unsafe class MapWindow(bool developer, Action repaint)
{
  private const string ClassName = "IcpInfoMap";
  private const uint Black = 0x000000;
  private const uint Green = 0x13FF79;
  private const uint DimGreen = 0x0A8040;
  private const uint White = 0xFFFFFF;
  private const uint Cyan = 0xFFE060;
  private const uint Magenta = 0xFF60FF;
  private const int Columns = 12;
  private const double NauticalMile = 1852;
  private static readonly double[] RingSteps = [1, 2, 5, 10, 20, 50, 100, 200, 500];

  private static MapWindow? _current;

  private readonly List<(int X, int Y, string Text, int Height, uint Color)> _labels = [];
  private readonly List<(double Latitude, double Longitude)> _trail = [];
  private readonly Dictionary<string, (nint Fill, nint Edge)> _icons = [];
  private nint _window;
  private bool _registered;
  private bool _shown;
  private MapView? _view;
  private MapTiles? _tiles;
  private volatile MapData? _data;
  private bool _dataRequested;
  private (IReadOnlyList<MapPoint>? Sent, MapData? Data, IReadOnlyList<MapPoint> Merged) _airfields = (null, null, []);
  private nuint _gdiplus;
  private int _draws;
  private double _drawTotal;
  private double _drawMax;

  public void Update(MapView? view)
  {
    if (view is null)
    {
      if (_shown) Native.ShowWindow(_window, Native.SwHide);
      _shown = false;
      _view = null;
      _tiles?.Dispose();
      _tiles = null;
      _trail.Clear();
      return;
    }

    if (_window == 0) Create(view.Area);
    if (!_shown || _view?.Area != view.Area)
    {
      Native.SetWindowPos(_window, Native.HwndTopmost, view.Area.X, view.Area.Y, view.Area.Width, view.Area.Height, Native.SwpNoActivate | Native.SwpShowWindow);
      _shown = true;
    }

    _view = view;
    Native.InvalidateRect(_window, null, 0);
  }

  public void Destroy()
  {
    _tiles?.Dispose();
    _tiles = null;
    if (_window != 0) Native.DestroyWindow(_window);
    _window = 0;
    _shown = false;
  }

  private void Create(ScreenRect area)
  {
    _current = this;
    var instance = Native.GetModuleHandle(0);
    fixed (char* className = ClassName)
    fixed (char* title = "ICP Info map")
    {
      if (!_registered)
      {
        var windowClass = new Native.WndClassEx { Size = (uint)sizeof(Native.WndClassEx), WindowProc = &WindowProc, Instance = instance, ClassName = className };
        if (Native.RegisterClassEx(&windowClass) == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        _registered = true;
      }

      _window = Native.CreateWindowEx(Native.WsExTopmost | Native.WsExToolWindow | Native.WsExNoActivate | Native.WsExTransparent, className, title, Native.WsPopup, area.X, area.Y, area.Width, area.Height, 0, 0, instance, 0);
      if (_window == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }
  }

  [UnmanagedCallersOnly]
  private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
  {
    if (message == Native.WmPaint && _current is { } current)
    {
      try
      {
        current.Paint(window);
      }
      catch (Exception exception)
      {
        Log.Write(exception.ToString());
      }

      return 0;
    }

    return Native.DefWindowProc(window, message, wParam, lParam);
  }

  private void Paint(nint window)
  {
    Native.PaintStruct paint;
    var screen = Native.BeginPaint(window, &paint);
    Native.Rect client;
    Native.GetClientRect(window, &client);
    var dc = Native.CreateCompatibleDC(screen);
    var bitmap = Native.CreateCompatibleBitmap(screen, client.Right, client.Bottom);
    var oldBitmap = Native.SelectObject(dc, bitmap);

    var background = Native.CreateSolidBrush(Black);
    Native.FillRect(dc, &client, background);
    Native.DeleteObject(background);
    Native.SetBkMode(dc, Native.TransparentBackground);
    if (_view is { } view)
    {
      if (view.Source is null || view.Latitude is null || view.Longitude is null)
      {
        DrawTelemetry(dc, client, view);
      }
      else
      {
        var started = Stopwatch.GetTimestamp();
        DrawMap(dc, client, view, view.Source, view.Latitude.Value, view.Longitude.Value);
        Timing(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
      }
    }

    Native.BitBlt(screen, 0, 0, client.Right, client.Bottom, dc, 0, 0, Native.SrcCopy);
    Native.SelectObject(dc, oldBitmap);
    Native.DeleteObject(bitmap);
    Native.DeleteDC(dc);
    Native.EndPaint(window, &paint);
  }

  private static void DrawTelemetry(nint dc, Native.Rect client, MapView view)
  {
    var lines = view.Text.Split('\n');
    var titleHeight = client.Bottom / 10;
    var margin = client.Right / 20;
    Text(dc, margin, margin / 2, view.Title, titleHeight, DimGreen);
    var top = margin + titleHeight;
    var rowHeight = (client.Bottom - top - margin / 2) / Math.Max(lines.Length, 1);
    var height = Math.Min(rowHeight * 8 / 10, (client.Right - 2 * margin) / Columns * 2);
    for (var i = 0; i < lines.Length; i++) Text(dc, margin, top + i * rowHeight + (rowHeight - height) / 2, lines[i], height, Green);
  }

  private void Timing(double milliseconds)
  {
    if (!developer) return;
    _draws++;
    _drawTotal += milliseconds;
    _drawMax = Math.Max(_drawMax, milliseconds);
    if (_draws < 300) return;
    Log.Write(string.Create(CultureInfo.InvariantCulture, $"Map draw: {_draws} frames, average {_drawTotal / _draws:0.0} ms, longest {_drawMax:0.0} ms"));
    _draws = 0;
    _drawTotal = 0;
    _drawMax = 0;
  }

  private void RequestData()
  {
    if (_dataRequested) return;
    _dataRequested = true;
    _ = Task.Run(() =>
    {
      try
      {
        if (MapData.InstallFolder() is not { } folder)
        {
          _dataRequested = false;
          return;
        }

        var data = MapData.Load(folder);
        Log.Write($"Map data from {folder}: {data.Airfields.Count} airfields, {data.Beacons.Count} beacons");
        _data = data;
        repaint();
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        Log.Write($"Map data not loaded: {exception.Message}");
      }
    });
  }

  private void DrawMap(nint dc, Native.Rect client, MapView view, MapSource source, double latitude, double longitude)
  {
    if (_gdiplus == 0)
    {
      var input = new Native.GdiplusStartupInput { Version = 1 };
      nuint token;
      Native.GdiplusStartup(&token, &input, 0);
      _gdiplus = token;
    }

    _tiles ??= new MapTiles(Path.Combine(AppContext.BaseDirectory, "map-cache"), view.CacheBytes, repaint);
    if (_data is null && (view.Layers.Airfields || view.Layers.Beacons || view.Layers.Nearest)) RequestData();
    var zoom = Math.Clamp(view.Zoom, 3, source.MaxZoom);
    var (tileX, tileY) = MapTiles.Project(latitude, longitude, zoom);
    var centerX = client.Right / 2;
    var centerY = client.Bottom / 2;
    var reach = view.HeadingUp ? Math.Sqrt(centerX * (double)centerX + centerY * (double)centerY) : Math.Max(centerX, centerY) * Math.Sqrt(2);
    var radius = (int)Math.Ceiling(reach / MapTiles.TileSize) + 1;
    var limit = reach + MapTiles.TileSize * 0.71;

    nint graphics;
    Native.GdipCreateFromHDC(dc, &graphics);
    Native.GdipSetInterpolationMode(graphics, 5);
    Native.GdipSetCompositingMode(graphics, 1);
    Native.GdipSetPixelOffsetMode(graphics, 1);
    Native.GdipTranslateWorldTransform(graphics, centerX, centerY, 0);
    if (view.HeadingUp) Native.GdipRotateWorldTransform(graphics, (float)-view.Heading, 0);
    var baseX = (int)Math.Floor(tileX);
    var baseY = (int)Math.Floor(tileY);
    for (var dy = -radius; dy <= radius; dy++)
    {
      for (var dx = -radius; dx <= radius; dx++)
      {
        var x = baseX + dx;
        var y = baseY + dy;
        var left = (int)Math.Round((x - tileX) * MapTiles.TileSize);
        var top = (int)Math.Round((y - tileY) * MapTiles.TileSize);
        var middleX = left + MapTiles.TileSize / 2.0;
        var middleY = top + MapTiles.TileSize / 2.0;
        if (middleX * middleX + middleY * middleY > limit * limit) continue;
        DrawTile(graphics, source, zoom, x, y, left, top);
      }
    }

    Native.GdipResetWorldTransform(graphics);
    Native.GdipSetCompositingMode(graphics, 0);
    Native.GdipSetSmoothingMode(graphics, Native.SmoothingAntiAlias);

    _labels.Clear();
    var small = Math.Max(11, client.Bottom / 62);
    var medium = Math.Max(13, client.Bottom / 46);
    var (sin, cos) = Math.SinCos(view.HeadingUp ? -view.Heading * Math.PI / 180 : 0);
    (int X, int Y) Screen(double pointLatitude, double pointLongitude)
    {
      var (px, py) = MapTiles.Project(pointLatitude, pointLongitude, zoom);
      var dx = (px - tileX) * MapTiles.TileSize;
      var dy = (py - tileY) * MapTiles.TileSize;
      return (centerX + (int)Math.Round(dx * cos - dy * sin), centerY + (int)Math.Round(dx * sin + dy * cos));
    }

    bool Visible((int X, int Y) point) => point.X > -40 && point.Y > -40 && point.X < client.Right + 40 && point.Y < client.Bottom + 40;
    var unit = view.Metric ? 1000 : NauticalMile;
    var unitName = view.Metric ? "KM" : "NM";
    var metersPerPixel = 156543.03392 * Math.Cos(latitude * Math.PI / 180) / Math.Pow(2, zoom);

    if (view.Layers.RangeRings)
    {
      var wanted = centerY * 0.45 * metersPerPixel / unit;
      var step = RingSteps.LastOrDefault(s => s <= wanted, RingSteps[0]);
      nint ringPen;
      Native.GdipCreatePen1(0xA0FFFFFF, 1.5f, 2, &ringPen);
      for (var ring = 1; ring <= 2; ring++)
      {
        var pixels = (int)Math.Round(step * ring * unit / metersPerPixel);
        Native.GdipDrawEllipseI(graphics, ringPen, centerX - pixels, centerY - pixels, pixels * 2, pixels * 2);
        _labels.Add((centerX + 4, centerY - pixels + 2, string.Create(CultureInfo.InvariantCulture, $"{step * ring:0} {unitName}"), small, White));
      }

      Native.GdipDeletePen(ringPen);
    }

    if (_trail.Count > 0 && MapData.Distance(_trail[^1].Latitude, _trail[^1].Longitude, latitude, longitude) > 30000) _trail.Clear();
    if (_trail.Count == 0 || MapData.Distance(_trail[^1].Latitude, _trail[^1].Longitude, latitude, longitude) > 150)
    {
      _trail.Add((latitude, longitude));
      if (_trail.Count > 2000) _trail.RemoveRange(0, 200);
    }

    if (view.Layers.Trail && _trail.Count > 1)
    {
      nint trailEdge;
      nint trailPen;
      Native.GdipCreatePen1(0x90000000, 4f, 2, &trailEdge);
      Native.GdipCreatePen1(0xE0FFE000, 2f, 2, &trailPen);
      foreach (var pen in new[] { trailEdge, trailPen })
      {
        var last = Screen(_trail[0].Latitude, _trail[0].Longitude);
        for (var i = 1; i <= _trail.Count; i++)
        {
          var point = i < _trail.Count ? Screen(_trail[i].Latitude, _trail[i].Longitude) : (centerX, centerY);
          if ((Visible(last) || Visible(point)) && Math.Abs(point.Item1) < 20000 && Math.Abs(point.Item2) < 20000 && Math.Abs(last.Item1) < 20000 && Math.Abs(last.Item2) < 20000) Native.GdipDrawLineI(graphics, pen, last.Item1, last.Item2, point.Item1, point.Item2);
          last = point;
        }
      }

      Native.GdipDeletePen(trailEdge);
      Native.GdipDeletePen(trailPen);
    }

    if (view.Layers.Route && view.Route is { Count: > 0 } route)
    {
      nint routePen;
      Native.GdipCreatePen1(0xFFFF60FF, 2.5f, 2, &routePen);
      var previous = Screen(route[0].Latitude, route[0].Longitude);
      for (var i = 0; i < route.Count; i++)
      {
        var point = Screen(route[i].Latitude, route[i].Longitude);
        if (i > 0 && Math.Abs(point.X) < 20000 && Math.Abs(point.Y) < 20000 && Math.Abs(previous.X) < 20000 && Math.Abs(previous.Y) < 20000) Native.GdipDrawLineI(graphics, routePen, previous.X, previous.Y, point.X, point.Y);
        if (Visible(point))
        {
          Dot(graphics, 0xFFFF60FF, point.X, point.Y, 5);
          _labels.Add((point.X + 8, point.Y - medium / 2, (i + 1).ToString(CultureInfo.InvariantCulture), medium, Magenta));
        }

        previous = point;
      }

      Native.GdipDeletePen(routePen);
    }

    var data = _data;
    if (!ReferenceEquals(_airfields.Sent, view.Airfields) || !ReferenceEquals(_airfields.Data, data)) _airfields = (view.Airfields, data, MapData.Merge(view.Airfields, data));
    var airfields = _airfields.Merged;
    if (data is not null && view.Layers.Beacons && zoom >= 8)
    {
      foreach (var beacon in data.Beacons)
      {
        var point = Screen(beacon.Latitude, beacon.Longitude);
        if (!Visible(point)) continue;
        Dot(graphics, 0xFF000000, point.X, point.Y, 6);
        Dot(graphics, 0xFF60E0FF, point.X, point.Y, 4);
        _labels.Add((point.X + 8, point.Y - small / 2, $"{beacon.Kind} {beacon.Info}", small, Cyan));
      }
    }

    if (view.Layers.Airfields && zoom >= 6)
    {
      nint runwayPen;
      nint runwayEdge;
      Native.GdipCreatePen1(0xFFFFFFFF, 5f, 2, &runwayPen);
      Native.GdipCreatePen1(0xFF000000, 8f, 2, &runwayEdge);
      foreach (var airfield in airfields)
      {
        var point = Screen(airfield.Latitude, airfield.Longitude);
        if (!Visible(point)) continue;
        Dot(graphics, 0xFFFFFFFF, point.X, point.Y, 10);
        Dot(graphics, 0xFF1838C8, point.X, point.Y, 8);
        if (airfield.Direction is { } direction)
        {
          var (runwaySin, runwayCos) = Math.SinCos((direction - (view.HeadingUp ? view.Heading : 0)) * Math.PI / 180);
          var (endX, endY) = ((int)Math.Round(runwaySin * 15), (int)Math.Round(-runwayCos * 15));
          Native.GdipDrawLineI(graphics, runwayEdge, point.X - endX, point.Y - endY, point.X + endX, point.Y + endY);
          Native.GdipDrawLineI(graphics, runwayPen, point.X - endX, point.Y - endY, point.X + endX, point.Y + endY);
        }

        _labels.Add((point.X + 19, point.Y - medium, airfield.Name, medium, White));
        if (zoom >= 9 && airfield.Info.Length > 0) _labels.Add((point.X + 19, point.Y + 1, airfield.Info, small, Cyan));
      }

      Native.GdipDeletePen(runwayPen);
      Native.GdipDeletePen(runwayEdge);
    }

    var lines = view.Text.Split('\n');
    var height = client.Bottom / 30;
    Fill(graphics, 0xB0000000, 6, 6, Columns * (height / 2) + 20, (lines.Length + 1) * (height + 2) + 14);
    var status = new List<(string Text, uint Color)>();
    if (view.Layers.Nearest && airfields.Count > 0)
    {
      var nearest = airfields.MinBy(a => MapData.Distance(latitude, longitude, a.Latitude, a.Longitude))!;
      var distance = MapData.Distance(latitude, longitude, nearest.Latitude, nearest.Longitude);
      if (distance < 1_500_000)
      {
        status.Add(($"NEAREST {nearest.Name}", White));
        status.Add((string.Create(CultureInfo.InvariantCulture, $"  {MapData.Bearing(latitude, longitude, nearest.Latitude, nearest.Longitude):000}°  {distance / unit:0} {unitName}  {nearest.Info}"), White));
      }
    }

    if (view.Layers.Route && view.Route is { Count: > 0 } legs && view.Goto is { } next && next >= 1 && next <= legs.Count)
    {
      var target = legs[next - 1];
      status.Add((string.Create(CultureInfo.InvariantCulture, $"WPT {next}  {MapData.Bearing(latitude, longitude, target.Latitude, target.Longitude):000}°  {MapData.Distance(latitude, longitude, target.Latitude, target.Longitude) / unit:0} {unitName}"), Magenta));
    }

    var barHeight = small + 6 + status.Count * (medium + 4);
    Fill(graphics, 0xA0000000, 0, client.Bottom - barHeight, client.Right, barHeight);
    var shownHeading = view.HeadingUp ? 0 : view.Heading;
    var shownSpeed = view.Layers.SpeedLine ? view.Speed : 0;
    if (view.Icon is { } icon && Icon(icon) is { Fill: not 0 } picture) DrawIcon(graphics, picture, centerX, centerY, shownHeading, client.Bottom / 11, shownSpeed);
    else DrawAircraft(graphics, centerX, centerY, shownHeading, client.Bottom / 38, shownSpeed, view.Symbol);
    Native.GdipDeleteGraphics(graphics);

    var boxRight = 6 + Columns * (height / 2) + 20;
    var boxBottom = 6 + (lines.Length + 1) * (height + 2) + 14;
    foreach (var label in _labels)
    {
      if ((label.X < boxRight && label.Y < boxBottom) || label.Y + label.Height > client.Bottom - barHeight) continue;
      Text(dc, label.X + 1, label.Y + 1, label.Text, label.Height, Black);
      Text(dc, label.X, label.Y, label.Text, label.Height, label.Color);
    }

    Text(dc, 16, 12, view.Title, height, DimGreen);
    for (var i = 0; i < lines.Length; i++) Text(dc, 16, 12 + (i + 1) * (height + 2), lines[i], height, Green);
    for (var i = 0; i < status.Count; i++) Text(dc, 8, client.Bottom - barHeight + 3 + i * (medium + 4), status[i].Text, medium, status[i].Color);
    Text(dc, 6, client.Bottom - small - 3, $"Z{zoom} {(view.HeadingUp ? "HDG UP" : "NORTH UP")}  {source.Attribution}", small, 0xC0C0C0);
  }

  private void DrawTile(nint graphics, MapSource source, int zoom, int x, int y, int left, int top)
  {
    var count = 1 << zoom;
    if (y < 0 || y >= count) return;
    x = ((x % count) + count) % count;
    var size = MapTiles.TileSize;
    var image = _tiles!.Get(source, zoom, x, y, true);
    if (image != 0)
    {
      Native.GdipDrawImageRectI(graphics, image, left, top, size + 1, size + 1);
      return;
    }

    for (var level = 1; level <= 5 && level <= zoom; level++)
    {
      var parent = _tiles.Get(source, zoom - level, x >> level, y >> level, false);
      if (parent == 0) continue;
      var part = size >> level;
      var mask = (1 << level) - 1;
      Native.GdipDrawImageRectRectI(graphics, parent, left, top, size + 1, size + 1, (x & mask) * part, (y & mask) * part, part, part, 2, 0, 0, 0);
      return;
    }
  }

  private static void Fill(nint graphics, uint argb, int x, int y, int width, int height)
  {
    nint brush;
    Native.GdipCreateSolidFill(argb, &brush);
    Native.GdipFillRectangleI(graphics, brush, x, y, width, height);
    Native.GdipDeleteBrush(brush);
  }

  private static void Dot(nint graphics, uint argb, int x, int y, int radius)
  {
    nint brush;
    Native.GdipCreateSolidFill(argb, &brush);
    Native.GdipFillEllipseI(graphics, brush, x - radius, y - radius, radius * 2, radius * 2);
    Native.GdipDeleteBrush(brush);
  }

  private (nint Fill, nint Edge) Icon(string name)
  {
    if (_icons.TryGetValue(name, out var cached)) return cached;
    (nint Fill, nint Edge) made = (0, 0);
    var path = Path.Combine(AppContext.BaseDirectory, "aircraft-icons", name + ".png");
    byte[]? bytes = null;
    if (File.Exists(path))
    {
      bytes = File.ReadAllBytes(path);
    }
    else if (typeof(MapWindow).Assembly.GetManifestResourceStream($"IcpInfo.aircraft-icons.{name}.png") is { } resource)
    {
      using (resource)
      {
        bytes = new byte[resource.Length];
        resource.ReadExactly(bytes);
      }
    }

    if (bytes is not null)
    {
      nint source = 0;
      fixed (byte* data = bytes)
      {
        var stream = Native.SHCreateMemStream(data, (uint)bytes.Length);
        if (stream != 0)
        {
          if (Native.GdipLoadImageFromStream(stream, &source) != 0) source = 0;
          Marshal.Release(stream);
        }
      }

      if (source != 0)
      {
        uint width;
        uint height;
        Native.GdipGetImageWidth(source, &width);
        Native.GdipGetImageHeight(source, &height);
        nint fill;
        nint edge;
        Native.GdipCreateBitmapFromScan0((int)width, (int)height, 0, Native.PixelFormat32bppArgb, 0, &fill);
        Native.GdipCreateBitmapFromScan0((int)width, (int)height, 0, Native.PixelFormat32bppArgb, 0, &edge);
        for (var y = 0; y < height; y++)
        {
          for (var x = 0; x < width; x++)
          {
            uint pixel;
            Native.GdipBitmapGetPixel(source, x, y, &pixel);
            var white = (int)Math.Min((pixel >> 16) & 0xFF, Math.Min((pixel >> 8) & 0xFF, pixel & 0xFF));
            var alpha = (uint)Math.Clamp((white - 110) * 255 / 110, 0, 255);
            Native.GdipBitmapSetPixel(fill, x, y, (alpha << 24) | 0x00FFE000);
            Native.GdipBitmapSetPixel(edge, x, y, alpha << 24);
          }
        }

        Native.GdipDisposeImage(source);
        made = (fill, edge);
      }
    }

    _icons[name] = made;
    return made;
  }

  private static void DrawIcon(nint graphics, (nint Fill, nint Edge) picture, int centerX, int centerY, double heading, int side, double speed)
  {
    var (sin, cos) = Math.SinCos(heading * Math.PI / 180);
    var mach = speed * 1.943844 / 600;
    var extent = Math.Min(mach * mach * 70, 160);
    if (extent >= 3)
    {
      var start = side * 0.42;
      var (fromX, fromY) = (centerX + (int)Math.Round(sin * start), centerY - (int)Math.Round(cos * start));
      var (toX, toY) = (centerX + (int)Math.Round(sin * (start + extent)), centerY - (int)Math.Round(cos * (start + extent)));
      nint wide;
      nint line;
      Native.GdipCreatePen1(0xFF000000, 6f, 2, &wide);
      Native.GdipCreatePen1(0xFFFFE000, 3f, 2, &line);
      Native.GdipDrawLineI(graphics, wide, fromX, fromY, toX, toY);
      Native.GdipDrawLineI(graphics, line, fromX, fromY, toX, toY);
      Native.GdipDeletePen(wide);
      Native.GdipDeletePen(line);
    }

    Native.GdipSetInterpolationMode(graphics, 7);
    Native.GdipTranslateWorldTransform(graphics, centerX, centerY, 0);
    Native.GdipRotateWorldTransform(graphics, (float)heading, 0);
    ReadOnlySpan<(int X, int Y)> around = [(-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, -1), (-1, 1), (1, 1)];
    foreach (var (dx, dy) in around) Native.GdipDrawImageRectI(graphics, picture.Edge, -side / 2 + dx, -side / 2 + dy, side, side);
    Native.GdipDrawImageRectI(graphics, picture.Fill, -side / 2, -side / 2, side, side);
    Native.GdipResetWorldTransform(graphics);
    Native.GdipSetInterpolationMode(graphics, 5);
  }

  private static void DrawAircraft(nint graphics, int centerX, int centerY, double heading, int size, double speed, MapSymbol symbol)
  {
    var half = symbol.Half;
    var (sin, cos) = Math.SinCos(heading * Math.PI / 180);
    Native.Point Turn(double x, double y) => new() { X = centerX + (int)Math.Round((x * cos - y * sin) * size), Y = centerY + (int)Math.Round((x * sin + y * cos) * size) };
    nint edge;
    Native.GdipCreatePen1(0xFF000000, 2.5f, 2, &edge);
    var mach = speed * 1.943844 / 600;
    var extent = Math.Min(mach * mach * 3.5, 8);
    if (extent * size >= 3)
    {
      var length = -half[0].Y + extent;
      var from = Turn(0, half[0].Y + 0.05);
      var to = Turn(0, -length);
      nint wide;
      nint line;
      Native.GdipCreatePen1(0xFF000000, 6f, 2, &wide);
      Native.GdipCreatePen1(0xFFFFE000, 3f, 2, &line);
      Native.GdipDrawLineI(graphics, wide, from.X, from.Y, to.X, to.Y);
      Native.GdipDrawLineI(graphics, line, from.X, from.Y, to.X, to.Y);
      Native.GdipDeletePen(wide);
      Native.GdipDeletePen(line);
    }

    var count = half.Length * 2 - 2;
    var points = stackalloc Native.Point[count];
    for (var i = 0; i < half.Length; i++) points[i] = Turn(half[i].X, half[i].Y);
    for (var i = half.Length - 2; i >= 1; i--) points[count - i] = Turn(-half[i].X, half[i].Y);
    nint brush;
    Native.GdipCreateSolidFill(0xFFFFE000, &brush);
    Native.GdipFillPolygon2I(graphics, brush, points, count);
    Native.GdipDrawPolygonI(graphics, edge, points, count);
    if (symbol.Rotor)
    {
      nint blade;
      Native.GdipCreatePen1(0xFFFFE000, 2.5f, 2, &blade);
      var hub = Turn(0, -0.3);
      var reach = (int)Math.Round(1.15 * size);
      foreach (var pen in new[] { edge, blade })
      {
        Native.GdipDrawEllipseI(graphics, pen, hub.X - reach, hub.Y - reach, reach * 2, reach * 2);
      }

      for (var i = 0; i < 2; i++)
      {
        var (bladeSin, bladeCos) = Math.SinCos((heading + 45 + i * 90) * Math.PI / 180);
        var (dx, dy) = ((int)Math.Round(bladeSin * reach), (int)Math.Round(-bladeCos * reach));
        Native.GdipDrawLineI(graphics, blade, hub.X - dx, hub.Y - dy, hub.X + dx, hub.Y + dy);
      }

      Native.GdipDeletePen(blade);
    }

    Native.GdipDeleteBrush(brush);
    Native.GdipDeletePen(edge);
  }

  private static void Text(nint dc, int x, int y, string text, int height, uint color)
  {
    nint font;
    fixed (char* face = "Consolas")
    {
      font = Native.CreateFont(-height, height / 2, 0, 0, 700, 0, 0, 0, 0, 0, 0, 4, 0, face);
    }

    var oldFont = Native.SelectObject(dc, font);
    Native.SetTextColor(dc, color);
    fixed (char* characters = text)
    {
      Native.TextOut(dc, x, y, characters, text.Length);
    }

    Native.SelectObject(dc, oldFont);
    Native.DeleteObject(font);
  }
}
