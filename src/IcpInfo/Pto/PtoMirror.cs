using System.Diagnostics;

namespace IcpInfo;

internal sealed class PtoMirror(DcsLink? link) : IDisposable
{
  private static readonly long RetryTicks = Stopwatch.Frequency * 3;
  private static readonly long RequestTicks = Stopwatch.Frequency;

  private readonly byte[] _values = new byte[PtoProtocol.LedCount];
  private PtoPanel? _panel;
  private string? _lastMessage;
  private long _nextTry;
  private PanelLamp[]? _requested;
  private long _nextRequest;
  private bool _leftToSimAppPro;

  public string? Status { get; private set; }

  public void Update(long now, UsbId usb, DcsState? dcs, bool paused, bool simAppProRunning)
  {
    if (_panel is not null && _panel.Usb != usb)
    {
      Log.Write($"PTO2 USB id changed to {usb}");
      if (!_leftToSimAppPro) Show(dark: true);
      Close();
      _nextTry = 0;
    }

    if (_panel is null && now >= _nextTry)
    {
      _panel = PtoPanel.TryOpen(usb, out var message);
      if (message != _lastMessage) Log.Write(message);
      _lastMessage = message;
      _nextTry = now + RetryTicks;
    }

    var lamps = AircraftProfiles.PanelLamps(dcs?.Aircraft, dcs?.Seat ?? 0);
    var shows = _panel is not null && lamps is not null && !paused && !simAppProRunning;
    var args = lamps is null ? [] : PtoProtocol.Args(lamps);
    if (link is not null && shows && (_requested != lamps || (args.Length > 0 && dcs!.Lamps is null)) && now >= _nextRequest)
    {
      link.RequestLamps("pto", args);
      _requested = lamps;
      _nextRequest = now + RequestTicks;
    }
    else if (link is not null && _requested is not null && !shows)
    {
      link.StopLamps("pto");
      _requested = null;
    }

    Status = _panel is null ? null
      : paused ? "Paused"
      : simAppProRunning ? "Left to SimAppPro"
      : shows ? AircraftProfiles.ShortName(dcs!.Aircraft!, dcs.Seat)
      : dcs?.Aircraft is { } aircraft ? $"No lamps in the {AircraftProfiles.ShortName(aircraft, dcs.Seat)}"
      : "Waiting for DCS";

    _leftToSimAppPro = simAppProRunning;
    if (_panel is null) return;
    if (simAppProRunning)
    {
      _panel.Forget();
      return;
    }

    Array.Clear(_values);
    if (shows) PtoProtocol.Evaluate(lamps!, dcs!, _values);
    Show(dark: false);
  }

  public void Dispose()
  {
    if (_requested is not null) link?.StopLamps("pto");
    if (!_leftToSimAppPro) Show(dark: true);
    Close();
  }

  private void Show(bool dark)
  {
    if (_panel is null) return;
    if (dark) Array.Clear(_values);
    if (_panel.Show(_values, out var error)) return;
    Log.Write(error!);
    Close();
    _nextTry = Stopwatch.GetTimestamp() + RetryTicks;
  }

  private void Close()
  {
    _panel?.Dispose();
    _panel = null;
    _lastMessage = null;
  }
}
