using System.Diagnostics;

namespace IcpInfo;

internal sealed class Indicator(SettingsFile settingsFile)
{
  private static readonly long SecondTicks = Stopwatch.Frequency;
  private static readonly long RetryTicks = Stopwatch.Frequency * 3;
  private static readonly long KeepAliveTicks = Stopwatch.Frequency * 2;
  private static readonly TimeSpan PausedWait = TimeSpan.FromMilliseconds(250);
  private static readonly string[] NoAxesScreen = ["NO AXES SET UP YET", "TRAY ICON MENU:", "SHOW CONTROLLERS, THEN", "OPEN SETTINGS"];

  private readonly AutoResetEvent _wake = new(false);
  private volatile bool _manualPause;
  private volatile string _status = "Starting";

  public event Action? StatusChanged;

  public string Status => _status;

  public bool ManualPause
  {
    get => _manualPause;
    set
    {
      _manualPause = value;
      _wake.Set();
    }
  }

  public void Run(CancellationToken cancellation)
  {
    using var controllers = new Controllers();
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
    string? autoPause = null;
    var wasPaused = false;
    long nextSettingsCheck = 0;
    long nextDisplayTry = 0;
    long nextControllerTry = 0;
    long nextProcessCheck = 0;
    long lastSent = 0;

    try
    {
      while (!cancellation.IsCancellationRequested)
      {
        var now = Stopwatch.GetTimestamp();

        if (now >= nextSettingsCheck)
        {
          nextSettingsCheck = now + SecondTicks;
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
              nextControllerTry = 0;
              nextProcessCheck = 0;
              Log.Write($"Settings loaded from {settingsFile.Path}");
            }
            else
            {
              layout = null;
              settingsError = ["SETTINGS ERROR", result.Line is { } line ? $"LINE {line}" : "", result.Error ?? ""];
              Log.Write($"Settings error{(result.Line is { } l ? $" on line {l}" : "")}: {result.Error}");
            }
          }
        }

        if (now >= nextProcessCheck)
        {
          nextProcessCheck = now + RetryTicks;
          autoPause = settings?.PauseWhileRunning.FirstOrDefault(IsRunning);
        }

        if (display is { Failed: true })
        {
          Log.Write(display.Error ?? "Writing to the ICP failed");
          display.Dispose();
          display = null;
          nextDisplayTry = now + RetryTicks;
        }

        var paused = _manualPause || autoPause is not null;
        if (display is null && now >= nextDisplayTry)
        {
          display = IcpDisplay.TryOpen(out var message);
          if (message != lastDisplayMessage) Log.Write(message);
          lastDisplayMessage = message;
          nextDisplayTry = now + RetryTicks;
          lastSent = 0;
        }

        SetStatus(display is null ? "ICP not found" : _manualPause ? "Paused" : autoPause is not null ? $"Paused while {autoPause} runs" : layout is null ? "Settings error, see the ICP screen" : settingsError.Length > 0 ? "No axes set up yet" : "Showing controls");

        if (paused)
        {
          if (!wasPaused && display is not null)
          {
            frame.Clear();
            display.Submit(frame.Bits);
          }

          wasPaused = true;
          Array.Clear(sent);
          lastSent = 0;
          WaitHandle.WaitAny(waits, PausedWait);
          continue;
        }

        wasPaused = false;
        frame.Clear();
        if (settings is not null && layout is not null && sources is not null && settingsError.Length == 0)
        {
          if (now >= nextControllerTry)
          {
            controllers.Resolve(settings.Controllers);
            nextControllerTry = now + RetryTicks;
          }

          controllers.Poll();
          layout.Draw(frame, sources.Read(controllers));
        }
        else
        {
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

  private static bool IsRunning(string executable)
  {
    var name = Path.GetFileNameWithoutExtension(executable.Trim());
    var processes = Process.GetProcessesByName(name);
    foreach (var process in processes) process.Dispose();
    return processes.Length > 0;
  }

  private void SetStatus(string status)
  {
    if (status == _status) return;
    _status = status;
    Log.Write($"Status: {status}");
    StatusChanged?.Invoke();
  }
}
