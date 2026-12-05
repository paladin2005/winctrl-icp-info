using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace IcpInfo;

internal sealed class DcsLink : IDisposable
{
  public const int AppPort = 42090;
  public const int ExportPort = 42091;
  public const int ProbeFrom = 0;
  public const int ProbeTo = 2999;

  private static readonly long FreshTicks = Stopwatch.Frequency * 3 / 2;

  private readonly Socket _receiver;
  private readonly Socket _sender = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
  private readonly IPEndPoint _export = new(IPAddress.Loopback, ExportPort);
  private readonly Thread _thread;
  private readonly Lock _probeGate = new();
  private readonly Dictionary<int, double> _probe = [];
  private volatile Received? _latest;
  private volatile bool _disposed;

  private DcsLink(Socket receiver)
  {
    _receiver = receiver;
    _thread = new Thread(Receive) { IsBackground = true, Name = "DCS link" };
    _thread.Start();
  }

  public DcsState? Current
  {
    get
    {
      var latest = _latest;
      if (latest is null || latest.State.Stopped) return null;
      return Stopwatch.GetTimestamp() - latest.Timestamp <= FreshTicks ? latest.State : null;
    }
  }

  public static DcsLink? TryOpen(out string message)
  {
    var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    try
    {
      socket.Bind(new IPEndPoint(IPAddress.Loopback, AppPort));
      message = $"Listening for DCS on UDP 127.0.0.1:{AppPort}";
      return new DcsLink(socket);
    }
    catch (SocketException exception)
    {
      socket.Dispose();
      message = $"Cannot listen for DCS on UDP port {AppPort}: {exception.Message}";
      return null;
    }
  }

  public void RequestArgs(IReadOnlyCollection<int> args) => Send($"args {string.Join(' ', args)}");

  public void RequestParams(IReadOnlyCollection<string> names) => Send($"params {string.Join(' ', names)}");

  public void RequestDed(DedSource source) => Send($"ded {source.Indicator} {source.Module}");

  public void StopDed() => Send("ded off");

  public void RequestUfc(int indicator) => Send($"ufc {indicator}");

  public void StopUfc() => Send("ufc off");

  public void RequestUfcParams(IReadOnlyCollection<string> names) => Send($"ufcparams {string.Join(' ', names)}");

  public void RequestLamps(string key, IReadOnlyCollection<int> args) => Send($"lamps {key} {string.Join(' ', args)}");

  public void StopLamps(string key) => Send($"lamps {key}");

  public void RequestDumps() => Send("dumps on");

  public void StartProbe()
  {
    lock (_probeGate) _probe.Clear();
    Send($"probe {ProbeFrom} {ProbeTo}");
  }

  public void StopProbe() => Send("probe off");

  public Dictionary<int, double> ProbeValues()
  {
    lock (_probeGate) return new Dictionary<int, double>(_probe);
  }

  private void Send(string command)
  {
    try
    {
      _sender.SendTo(Encoding.ASCII.GetBytes(command), _export);
    }
    catch (SocketException)
    {
    }
  }

  public void Dispose()
  {
    _disposed = true;
    _receiver.Dispose();
    _sender.Dispose();
    _thread.Join(TimeSpan.FromSeconds(1));
  }

  private void Receive()
  {
    var buffer = new byte[16 * 1024];
    EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
    while (!_disposed)
    {
      try
      {
        var length = _receiver.ReceiveFrom(buffer, ref remote);
        if (DcsState.Parse(Encoding.UTF8.GetString(buffer, 0, length)) is not { } state) continue;
        if (state.Probe.Count > 0)
        {
          lock (_probeGate)
          {
            foreach (var (arg, value) in state.Probe) _probe[arg] = value;
          }
        }

        _latest = new Received(state, Stopwatch.GetTimestamp());
      }
      catch (SocketException) when (!_disposed)
      {
      }
      catch (SocketException)
      {
        return;
      }
      catch (ObjectDisposedException)
      {
        return;
      }
    }
  }

  private sealed record Received(DcsState State, long Timestamp);
}
