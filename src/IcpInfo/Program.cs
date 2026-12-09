using System.Globalization;
using System.Reflection;

namespace IcpInfo;

internal static class Program
{
  [STAThread]
  private static int Main(string[] args)
  {
    ParentConsole.Attach();
    var folder = AppContext.BaseDirectory;
    var settingsFile = new SettingsFile(Path.Combine(folder, "IcpInfo.jsonc"));

    try
    {
      if (args.Contains("--list"))
      {
        Console.Out.Write(DeviceReport.Build(settingsFile));
        return 0;
      }

      if (args.Contains("--displays"))
      {
        Console.Out.Write(DisplayReport.Build(settingsFile));
        return 0;
      }

      if (args.Contains("--screen-test"))
      {
        var layout = settingsFile.Load().Settings?.DcsDisplays.Layout();
        if (layout is null || layout.Cockpit.Count == 0)
        {
          Console.Out.WriteLine("No cockpit screens in dcsDisplays");
          return 1;
        }

        return ScreenTest.Run(layout.Cockpit, Option(args, "--screen-test") ?? 60);
      }

      if (args.Contains("--remove-dcs"))
      {
        Console.Out.WriteLine(DcsExport.Remove());
        return 0;
      }

      if (args.Contains("--install-dcs"))
      {
        Console.Out.WriteLine(DcsExport.Install());
        return 0;
      }

      if (Array.IndexOf(args, "--samples") is var samples and >= 0 && samples + 1 < args.Length)
      {
        Snapshot.WriteSamples(args[samples + 1]);
        return 0;
      }

      if (Array.IndexOf(args, "--snapshot") is var snapshot and >= 0 && snapshot + 1 < args.Length)
      {
        settingsFile.EnsureExists();
        var loaded = settingsFile.Load();
        if (loaded.Settings is null)
        {
          Console.Out.WriteLine($"Settings error: {loaded.Error}");
          return 1;
        }

        Snapshot.Write(loaded.Settings, args[snapshot + 1]);
        return 0;
      }

      using var single = new Mutex(true, @"Local\IcpInfo", out var first);
      if (!first)
      {
        Console.Out.WriteLine("ICP Info is already running");
        return 3;
      }

      Log.Init(Path.Combine(folder, "IcpInfo.log"));
      Log.Write($"ICP Info {Version}");
      settingsFile.EnsureExists();
      DcsExport.UpdateScriptIfInstalled();

      if (args.Contains("--test"))
      {
        var seconds = Option(args, "--test") ?? 60;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Console.CancelKeyPress += (_, e) =>
        {
          e.Cancel = true;
          stop.Cancel();
        };
        Log.Write($"Test run: {seconds} s, Ctrl+C stops it");
        var indicator = new Indicator(settingsFile, args.Contains("--dev"));
        if (args.Contains("--discover")) indicator.ToggleDiscovery();
        indicator.Run(stop.Token);
        Log.Write("Test run finished");
        return 0;
      }

      if (args.Contains("--dev")) Log.Write("Developer tools on (--dev)");
      var tray = new TrayApp(settingsFile, args.Contains("--dev"));
      Console.CancelKeyPress += (_, e) =>
      {
        e.Cancel = true;
        tray.RequestExit();
      };
      return tray.Run();
    }
    catch (Exception exception)
    {
      Log.Write(exception.ToString());
      return 1;
    }
  }

  public static string Version { get; } = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

  private static int? Option(string[] args, string name)
  {
    var index = Array.IndexOf(args, name);
    if (index < 0 || index + 1 >= args.Length) return null;
    return int.TryParse(args[index + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
  }
}
