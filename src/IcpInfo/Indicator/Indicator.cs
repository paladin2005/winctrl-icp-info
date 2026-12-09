using System.Diagnostics;

namespace IcpInfo;

internal sealed class Indicator(SettingsFile settingsFile, bool developer)
{
  private static readonly long SecondTicks = Stopwatch.Frequency;
  private static readonly long RetryTicks = Stopwatch.Frequency * 3;
  private static readonly long KeepAliveTicks = Stopwatch.Frequency * 2;
  private static readonly TimeSpan PausedWait = TimeSpan.FromMilliseconds(250);
  internal static readonly string[] NoAxesScreen = ["NO AXES SET UP YET", "TRAY ICON MENU:", "SHOW CONTROLLERS, THEN", "OPEN SETTINGS"];
  internal static readonly string[] WaitingLines = ["WAITING", "FOR DCS"];
  internal static readonly string[] WaitingWithoutAxesLines = ["WAITING", "FOR DCS", "", "CONTROLLERS", "ARE OPTIONAL"];
  internal static readonly string[] WaitingDedLines = ["WAITING FOR THE DED"];
  private const string SimAppPro = "SimAppPro.exe";
  private const string DcsProcess = "DCS.exe";

  private readonly AutoResetEvent _wake = new(false);
  private volatile bool _manualPause;
  private volatile bool _discover;
  private volatile bool _reload;
  private volatile string _status = "Starting";
  private volatile string? _ufcStatus;
  private volatile string? _ptoStatus;
  private volatile string _mode = "auto";
  private volatile DcsDisplayResult? _displays;
  private volatile bool _displaysCheck = true;
  private volatile bool _displaysFix;
  private volatile bool _dcsRunning;
  private volatile MapView? _map;

  public event Action? StatusChanged;

  public string Status => _status;

  public string? UfcStatus => _ufcStatus;

  public string? PtoStatus => _ptoStatus;

  public string Mode => _mode;

  public DcsDisplayResult? Displays => _displays;

  public bool DcsRunning => _dcsRunning;

  public MapView? Map => _map;

  public event Action? MapChanged;

  public void CheckDisplays()
  {
    _displaysCheck = true;
    _wake.Set();
  }

  public void FixDisplays()
  {
    _displaysFix = true;
    _wake.Set();
  }

  public bool ManualPause
  {
    get => _manualPause;
    set
    {
      _manualPause = value;
      _wake.Set();
    }
  }

  public bool Discovering => _discover;

  public void ToggleDiscovery()
  {
    _discover = !_discover;
    _wake.Set();
  }

  public void ReloadSettings()
  {
    _reload = true;
    _wake.Set();
  }

  public void Run(CancellationToken cancellation)
  {
    using var controllers = new Controllers();
    using var link = DcsLink.TryOpen(out var linkMessage);
    Log.Write(linkMessage);
    using var ufc = new UfcMirror(link);
    using var pto = new PtoMirror(link);
    var check = developer ? new ProfileCheck() : null;
    ProbeRecorder? recorder = null;
    var twinSessions = new HashSet<string>(StringComparer.Ordinal);
    var families = new Dictionary<string, string>(StringComparer.Ordinal);
    var brakeSessions = new HashSet<string>(StringComparer.Ordinal);
    var signs = new SignLearner(Path.Combine(AppContext.BaseDirectory, "IcpInfo.learned.json"));
    long nextProbeRequest = 0;
    var font = DedFont.Load();
    var frame = new FrameBuffer();
    var sent = new byte[IcpProtocol.FrameBytes];
    var waits = new[] { cancellation.WaitHandle, _wake };
    AppSettings? settings = null;
    ControlsLayout? layout = null;
    ControlSources? sources = null;
    string[] settingsError = [];
    var settingsStamp = DateTime.MaxValue;
    IcpDisplay? display = null;
    string? lastDisplayMessage = null;
    string? processPause = null;
    var simAppProRunning = false;
    var dcsRunning = false;
    Controller? mapButtons = null;
    var mapHeld = new HashSet<int>();
    DcsDisplayLayout? mapLayout = null;
    var mapMode = "telemetry";
    var mapZoom = 9;
    var mapText = "";
    (double? Latitude, double? Longitude, double Heading) mapPosition = (null, null, 0);
    IReadOnlyList<(double Latitude, double Longitude)>? mapRoute = null;
    int? mapGoto = null;
    var mapSpeed = 0.0;
    IReadOnlyList<MapPoint>? mapAirfields = null;
    (double?, double?) mapCounts = (null, null);
    string? mapRouteAircraft = null;
    long nextMapButtonsTry = 0;
    long nextMapText = 0;
    string? displayLines = null;
    DedSource? dedRequested = null;
    long nextDedRequest = 0;
    string[] telemetryLines = [];
    string? telemetryAircraft = null;
    var wasPaused = false;
    long nextSettingsCheck = 0;
    long nextDisplayTry = 0;
    long nextControllerTry = 0;
    long nextProcessCheck = 0;
    long nextArgsRequest = 0;
    string? requested = null;
    long nextTelemetryText = 0;
    long lastSent = 0;

    try
    {
      while (!cancellation.IsCancellationRequested)
      {
        var now = Stopwatch.GetTimestamp();

        if (now >= nextSettingsCheck || _reload)
        {
          nextSettingsCheck = now + SecondTicks;
          _reload = false;
          var stamp = settingsFile.LastWriteUtc();
          if (stamp != settingsStamp && TryLoad(out var result))
          {
            settingsStamp = stamp;
            settings = result.Settings;
            if (settings is not null)
            {
              layout = new ControlsLayout(settings, font);
              sources = new ControlSources(settings);
              controllers.Reset();
              settingsError = sources.Any ? [] : NoAxesScreen;
              _mode = settings.Mode.Trim().ToLowerInvariant();
              nextControllerTry = 0;
              nextProcessCheck = 0;
              nextDisplayTry = 0;
              nextTelemetryText = 0;
              _displaysCheck = true;
              mapLayout = settings.DcsDisplays.Layout();
              mapMode = settings.DcsMap.StartView;
              mapZoom = settings.DcsMap.Zoom;
              mapButtons?.Dispose();
              mapButtons = null;
              nextMapButtonsTry = 0;
              Log.Write($"Settings loaded from {settingsFile.Path} (mode {_mode})");
            }
            else
            {
              layout = null;
              settingsError = SettingsErrorScreen(result);
              Log.Write($"Settings error{(result.Line is { } l ? $" on line {l}" : "")}: {result.Error}");
            }
          }
        }

        if (now >= nextProcessCheck)
        {
          nextProcessCheck = now + RetryTicks;
          processPause = settings?.PauseWhileRunning.FirstOrDefault(IsRunning);
          simAppProRunning = IsRunning(SimAppPro);
          var running = IsRunning(DcsProcess);
          if (dcsRunning && !running) _displaysCheck = true;
          dcsRunning = running;
          _dcsRunning = running;
        }

        if ((_displaysCheck || _displaysFix) && !dcsRunning)
        {
          var fix = _displaysFix;
          _displaysCheck = false;
          _displaysFix = false;
          displayLines = UpdateDisplays(settings, fix, displayLines);
        }

        if (display is { Failed: true })
        {
          Log.Write(display.Error ?? "Writing to the ICP failed");
          display.Dispose();
          display = null;
          nextDisplayTry = now + RetryTicks;
        }

        if (display is not null && settings is not null && display.Usb != settings.Icp)
        {
          Log.Write($"ICP USB id changed to {settings.Icp}");
          frame.Clear();
          display.Submit(frame.Bits);
          display.WaitIdle(TimeSpan.FromSeconds(1));
          display.Dispose();
          display = null;
          nextDisplayTry = 0;
        }

        if (display is null && now >= nextDisplayTry)
        {
          display = IcpDisplay.TryOpen(settings?.Icp ?? new AppSettings().Icp, out var message);
          if (message != lastDisplayMessage) Log.Write(message);
          lastDisplayMessage = message;
          nextDisplayTry = now + RetryTicks;
          lastSent = 0;
        }

        var dcs = link?.Current;
        var aircraft = dcs?.Aircraft;
        var aircraftPause = aircraft is not null && settings is not null && settings.PauseInAircraft.Any(a => string.Equals(a.Trim(), aircraft, StringComparison.OrdinalIgnoreCase));
        var noAxes = sources is { Any: false };
        var telemetry = _mode == "telemetry" || (_mode == "auto" && (aircraft is not null || noAxes));
        var dedSource = AircraftProfiles.Ded(aircraft);
        var dedPause = dedSource is not null && simAppProRunning;
        var showsDed = dedSource is not null && !simAppProRunning && _mode != "controllers";
        var paused = _manualPause || processPause is not null || aircraftPause || dedPause;
        var shortName = aircraft is null ? null : AircraftProfiles.ShortName(aircraft, dcs!.Seat);
        var panelsPaused = _manualPause || processPause is not null || aircraftPause;
        ufc.Update(now, settings?.Ufc ?? new AppSettings().Ufc, dcs, panelsPaused, simAppProRunning);
        pto.Update(now, settings?.Pto2 ?? new AppSettings().Pto2, dcs, panelsPaused, simAppProRunning);
        if (ufc.Status is var ufcStatus && ufcStatus != _ufcStatus)
        {
          _ufcStatus = ufcStatus;
          PanelStatusChanged("UFC", ufcStatus);
        }

        if (pto.Status is var ptoStatus && ptoStatus != _ptoStatus)
        {
          _ptoStatus = ptoStatus;
          PanelStatusChanged("PTO2", ptoStatus);
        }


        MapView? mapView = null;
        if (settings?.DcsMap is { Enabled: true } mapSettings && mapSettings.ParsedArea is { } mapArea && dcs is not null && aircraft is not null && !panelsPaused && !(mapSettings.KeepsAircraftDisplay(aircraft) && DcsDisplays.UsesArea(aircraft, dcs.Seat, mapLayout, mapArea)))
        {
          if (mapButtons is { Lost: true })
          {
            mapButtons.Dispose();
            mapButtons = null;
          }

          if (mapButtons is null && now >= nextMapButtonsTry && mapSettings.ParsedButtonsUsb is { } buttonsUsb)
          {
            mapButtons = controllers.OpenByUsb(buttonsUsb);
            nextMapButtonsTry = now + RetryTicks;
          }

          if (mapRouteAircraft != aircraft)
          {
            mapRoute = null;
            mapGoto = null;
            mapRouteAircraft = aircraft;
            mapAirfields = null;
          }

          if (dcs.Airdromes is { Count: > 0 } sentAirdromes && (mapAirfields is null || !mapAirfields.SequenceEqual(sentAirdromes)))
          {
            mapAirfields = sentAirdromes;
            if (developer && dcs.Value("lat") is { } ownLatitude && dcs.Value("lon") is { } ownLongitude)
            {
              foreach (var near in sentAirdromes.Where(a => MapData.Distance(ownLatitude, ownLongitude, a.Latitude, a.Longitude) < 15000)) Log.Write($"Map: airdrome near {ownLatitude:0.00000},{ownLongitude:0.00000}: {near}");
            }
          }
          if (developer && (dcs.Value("routepoints") ?? mapCounts.Item1, dcs.Value("airdromecount") ?? mapCounts.Item2) is var counts && counts != mapCounts)
          {
            mapCounts = counts;
            Log.Write($"Map: {aircraft} route points {counts.Item1?.ToString() ?? "?"}, airdromes {counts.Item2?.ToString() ?? "?"} (-1 none from DCS, -2 no function, -3 no list){(mapAirfields is { Count: > 0 } ? $"; first airdrome {mapAirfields[0]}" : "")}");
          }

          if (dcs.Route is { Count: > 0 } sentRoute)
          {
            if (mapRoute is null || !mapRoute.SequenceEqual(sentRoute)) mapRoute = sentRoute;
            mapGoto = dcs.Value("goto") is { } target ? (int)target : null;
          }

          var before = (mapMode, mapZoom);
          if (mapButtons is not null)
          {
            mapButtons.Poll();
            bool Clicked(int button)
            {
              if (mapButtons.Pressed(button)) return mapHeld.Add(button);
              mapHeld.Remove(button);
              return false;
            }

            if (Clicked(mapSettings.Buttons.Topographic)) mapMode = "topographic";
            if (Clicked(mapSettings.Buttons.Off)) mapMode = "off";
            if (Clicked(mapSettings.Buttons.Satellite)) mapMode = "satellite";
            if (Clicked(mapSettings.Buttons.ZoomIn)) mapZoom = Math.Min(mapZoom + 1, 18);
            if (Clicked(mapSettings.Buttons.ZoomOut)) mapZoom = Math.Max(mapZoom - 1, 3);
            if (mapSettings.Source(mapMode) is { } zoomSource) mapZoom = Math.Min(mapZoom, zoomSource.MaxZoom);
          }

          if (now >= nextMapText || before != (mapMode, mapZoom))
          {
            var mapUnits = UnitSystem.For(settings.Telemetry.Units, aircraft);
            mapText = string.Join('\n', mapSettings.Lines.Select(k => TelemetryText.Line(k, dcs, mapUnits, 12))).Replace('^', '\u00B0');
            mapSpeed = dcs.Value("gs") ?? 0;
            mapPosition = (dcs.Value("lat"), dcs.Value("lon"), (dcs.Value("thdg") ?? dcs.Value("hdg") ?? 0) * 180 / Math.PI);
            nextMapText = now + Stopwatch.Frequency / 5;
          }

          if (mapMode != "off") mapView = new MapView(mapArea, mapMode, mapZoom, (shortName ?? aircraft).ToUpperInvariant(), mapText)
          {
            Source = mapSettings.Source(mapMode),
            Latitude = mapPosition.Latitude,
            Longitude = mapPosition.Longitude,
            Heading = mapPosition.Heading,
            HeadingUp = !mapSettings.NorthUp,
            CacheBytes = mapSettings.CacheMb * 1024L * 1024L,
            Metric = UnitSystem.For(settings.Telemetry.Units, aircraft).Speed == SpeedUnit.KilometersPerHour,
            Layers = mapSettings.Layers.ToLayers(),
            Route = mapRoute,
            Airfields = mapAirfields,
            Speed = mapSpeed,
            Symbol = MapSymbols.For(aircraft),
            Icon = MapSymbols.IconFor(aircraft),
            Goto = mapGoto,
          };
        }

        if (mapView != _map)
        {
          _map = mapView;
          MapChanged?.Invoke();
        }

        var probing = _discover && telemetry && !paused && aircraft is not null && link is not null;
        if (recorder is not null && (!probing || recorder.Session != $"{aircraft} seat {dcs!.Seat}"))
        {
          foreach (var line in recorder.Report()) Log.Write(line);
          Log.Write($"Discovery finished for {recorder.Session}");
          link?.StopProbe();
          recorder = null;
          if (aircraft is null) _discover = false;
        }

        if (probing && recorder is null)
        {
          recorder = new ProbeRecorder($"{aircraft} seat {dcs!.Seat}");
          link!.StartProbe();
          nextProbeRequest = now + RetryTicks;
          Log.Write($"Discovering the cockpit of {recorder.Session}: move every control to both ends, one at a time");
        }
        else if (probing && !dcs!.Probing && now >= nextProbeRequest)
        {
          link!.StartProbe();
          nextProbeRequest = now + RetryTicks;
        }

        SetStatus(
          display is null ? "ICP not found"
          : _manualPause ? "Paused"
          : processPause is not null ? $"Paused while {processPause} runs"
          : aircraftPause ? $"Paused in the {aircraft}"
          : dedPause ? $"Paused in the {aircraft} while SimAppPro runs (it shows the DED)"
          : showsDed ? $"DED: {shortName}"
          : layout is null ? "Settings error, see the ICP screen"
          : telemetry && shortName is not null ? $"Telemetry: {shortName}{(probing ? " (discovering)" : "")}"
          : _discover ? "Discovery waits for a flight in DCS"
          : telemetry ? "Telemetry: waiting for DCS"
          : settingsError.Length > 0 ? "No axes set up yet"
          : "Controllers");

        if (link is not null && showsDed && !paused && (dedRequested != dedSource || dcs!.Ded is null) && now >= nextDedRequest)
        {
          link.RequestDed(dedSource!);
          if (developer) link.RequestDumps();
          dedRequested = dedSource;
          nextDedRequest = now + SecondTicks;
        }
        else if (link is not null && dedRequested is not null && (!showsDed || paused))
        {
          link.StopDed();
          dedRequested = null;
        }

        if (paused)
        {
          if (!wasPaused && display is not null)
          {
            frame.Clear();
            display.Submit(frame.Bits);
          }

          check?.Observe(null, null, _ => null);
          wasPaused = true;
          Array.Clear(sent);
          lastSent = 0;
          WaitHandle.WaitAny(waits, PausedWait);
          continue;
        }

        wasPaused = false;
        frame.Clear();
        var inAircraft = telemetry && dcs is not null && aircraft is not null;
        if (showsDed)
        {
          check?.Observe(null, null, _ => null);
          if (dcs?.Ded is { } ded) DedScreen.Draw(frame, font, ded);
          else TextScreen.Draw(frame, font, WaitingDedLines);
        }
        else if (settings is not null && layout is not null && sources is not null && (settingsError.Length == 0 || telemetry))
        {
          if (now >= nextControllerTry)
          {
            controllers.Resolve(settings.Controllers);
            nextControllerTry = now + RetryTicks;
          }

          controllers.Poll();
          var raw = sources.Read(controllers);

          if (!telemetry)
          {
            check?.Observe(null, null, _ => null);
            layout.Draw(frame, raw, ControlsLayout.ControllerLines(raw));
          }
          else if (!inAircraft)
          {
            check?.Observe(null, null, _ => null);
            layout.Draw(frame, raw, noAxes ? WaitingWithoutAxesLines : WaitingLines);
          }
          else
          {
            var wantedArgs = AircraftProfiles.Args(aircraft, dcs!.Seat);
            var wantedParams = AircraftProfiles.Params(aircraft, dcs.Seat, developer);
            var request = $"{aircraft} {dcs.Seat}: {string.Join(' ', wantedArgs)} | {string.Join(' ', wantedParams)}";
            if (link is not null && now >= nextArgsRequest && (request != requested || !wantedArgs.All(dcs.Args.ContainsKey) || dcs.Params.Count == 0))
            {
              if (wantedArgs.Count > 0) link.RequestArgs(wantedArgs);
              link.RequestParams(wantedParams);
              if (developer) link.RequestDumps();
              requested = request;
              nextArgsRequest = now + SecondTicks;
            }

            var session = $"{aircraft} seat {dcs.Seat}";
            if (DcsControls.ShowsTwinEngines(dcs)) twinSessions.Add(session);
            var twin = twinSessions.Contains(session);
            if (!families.ContainsKey(session) && DcsControls.MovingFamily(dcs) is { } moving)
            {
              families[session] = moving;
              if (developer) Log.Write($"{session}: cockpit values from the {moving} params");
            }

            var family = families.GetValueOrDefault(session, AircraftProfiles.DefaultFamily);
            if (DcsControls.BrakesMove(dcs)) brakeSessions.Add(session);
            signs.Observe(session, DcsControls.Profile(dcs, twin, family), dcs, role => sources.Raw(controllers, role));
            var values = DcsControls.Read(dcs, raw, twin, family, brakeSessions.Contains(session), signs.Flipped);
            var usesCockpit = DcsControls.UsesCockpit(dcs, twin, family);
            check?.Observe(dcs, DcsControls.Profile(dcs, twin, family), role => sources.Raw(controllers, role));
            recorder?.Add(link!.ProbeValues(), role => sources.Raw(controllers, role));

            if (now >= nextTelemetryText || telemetryAircraft != aircraft)
            {
              var columns = ControlsLayout.TextColumns(values);
              var units = UnitSystem.For(settings.Telemetry.Units, aircraft);
              telemetryLines = [TelemetryText.Name(dcs, !usesCockpit, columns), .. settings.Telemetry.Lines.Select(k => TelemetryText.Line(k, dcs, units, columns))];
              telemetryAircraft = aircraft;
              nextTelemetryText = now + Stopwatch.Frequency / Math.Clamp(settings.Telemetry.TextRate, 1, 20);
            }

            layout.Draw(frame, values, telemetryLines);
          }
        }
        else
        {
          check?.Observe(null, null, _ => null);
          TextScreen.Draw(frame, font, settingsError);
        }

        if (display is not null && (!frame.Bits.SequenceEqual(sent) || now - lastSent >= KeepAliveTicks))
        {
          display.Submit(frame.Bits);
          frame.Bits.CopyTo(sent);
          lastSent = now;
        }

        WaitHandle.WaitAny(waits, TimeSpan.FromMilliseconds(1000.0 / (settings?.RefreshRate ?? 5)));
      }
    }
    finally
    {
      check?.Observe(null, null, _ => null);
      if (recorder is not null)
      {
        foreach (var line in recorder.Report()) Log.Write(line);
        link?.StopProbe();
      }

      if (display is not null)
      {
        frame.Clear();
        display.Submit(frame.Bits);
        display.WaitIdle(TimeSpan.FromSeconds(1));
        Log.Write(display.Statistics());
        display.Dispose();
      }

      SetStatus("Stopped");
    }
  }

  private bool TryLoad(out SettingsResult result)
  {
    try
    {
      result = settingsFile.Load();
      return true;
    }
    catch (IOException)
    {
      result = new SettingsResult(null, null, null);
      return false;
    }
    catch (UnauthorizedAccessException)
    {
      result = new SettingsResult(null, null, null);
      return false;
    }
  }

  internal static string[] SettingsErrorScreen(SettingsResult result) => ["SETTINGS ERROR", result.Line is { } line ? $"LINE {line}" : "", result.Error ?? ""];

  private static bool IsRunning(string executable)
  {
    var name = Path.GetFileNameWithoutExtension(executable.Trim());
    var processes = Process.GetProcessesByName(name);
    foreach (var process in processes) process.Dispose();
    return processes.Length > 0;
  }

  private string? UpdateDisplays(AppSettings? settings, bool fix, string? loggedLines)
  {
    var displays = settings?.DcsDisplays;
    DcsDisplayResult? result = null;
    if (displays is { Enabled: true } && displays.Layout() is { } layout)
    {
      try
      {
        result = DcsDisplays.Check(layout, DcsExport.DcsFolder(), DisplayScreens.Current(), fix || displays.AutoFix);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
      {
        result = new DcsDisplayResult("cannot change the DCS files", true, true, [exception.Message]);
      }
    }

    var lines = result is null ? null : string.Join(Environment.NewLine, result.Lines);
    if (lines is { Length: > 0 } && lines != loggedLines) Log.Write($"DCS displays:{Environment.NewLine}{lines}");
    var changed = result?.Status != _displays?.Status || result?.Warning != _displays?.Warning;
    _displays = result;
    if (changed)
    {
      Log.Write($"DCS displays status: {result?.Status ?? "off"}");
      StatusChanged?.Invoke();
    }

    return lines;
  }

  private void SetStatus(string status)
  {
    if (status == _status) return;
    _status = status;
    Log.Write($"Status: {status}");
    StatusChanged?.Invoke();
  }

  private void PanelStatusChanged(string panel, string? status)
  {
    Log.Write($"{panel} status: {status ?? "not connected"}");
    StatusChanged?.Invoke();
  }
}
