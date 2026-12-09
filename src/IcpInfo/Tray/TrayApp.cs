using System.ComponentModel;
using System.Runtime.InteropServices;

namespace IcpInfo;

internal sealed unsafe class TrayApp(SettingsFile settingsFile, bool developer)
{
  private const string ClassName = "IcpInfoTray";
  private const uint TrayCallback = Native.WmApp + 1;
  private const uint StatusChangedMessage = Native.WmApp + 2;
  private const uint MapChangedMessage = Native.WmApp + 3;
  private const uint CommandPause = 1;
  private const uint CommandSettings = 2;
  private const uint CommandControllers = 3;
  private const uint CommandInstallDcs = 4;
  private const uint CommandDiscover = 5;
  private const uint CommandRemoveDcs = 6;
  private const uint CommandFixDisplays = 7;
  private const uint CommandShowDisplays = 8;
  private const uint CommandExit = 9;
  private const uint CommandModeBase = 20;

  private static TrayApp? _current;

  private readonly Indicator _indicator = new(settingsFile, developer);
  private readonly CancellationTokenSource _stop = new();
  private MapWindow? _map;
  private Thread? _thread;
  private nint _window;
  private nint _icon;
  private uint _taskbarCreated;
  private bool _stopped;

  public int Run()
  {
    _current = this;
    var instance = Native.GetModuleHandle(0);
    fixed (char* className = ClassName)
    fixed (char* title = "ICP Info")
    fixed (char* taskbarCreated = "TaskbarCreated")
    {
      var windowClass = new Native.WndClassEx { Size = (uint)sizeof(Native.WndClassEx), WindowProc = &WindowProc, Instance = instance, ClassName = className };
      if (Native.RegisterClassEx(&windowClass) == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
      _window = Native.CreateWindowEx(0, className, title, 0, 0, 0, 0, 0, 0, 0, instance, 0);
      if (_window == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
      _taskbarCreated = Native.RegisterWindowMessage(taskbarCreated);
    }

    _icon = AppIcon.Load(Native.GetSystemMetrics(Native.SmCxSmIcon));
    NotifyIcon(Native.NimAdd);
    _indicator.StatusChanged += () => Native.PostMessage(_window, StatusChangedMessage, 0, 0);
    _map = new MapWindow(developer, () => Native.PostMessage(_window, MapChangedMessage, 0, 0));
    _indicator.MapChanged += () => Native.PostMessage(_window, MapChangedMessage, 0, 0);
    _thread = new Thread(() => _indicator.Run(_stop.Token)) { IsBackground = true, Name = "Indicator" };
    _thread.Start();
    Log.Write("Running in the notification area");

    Native.Msg message;
    while (Native.GetMessage(&message, 0, 0, 0) > 0)
    {
      Native.TranslateMessage(&message);
      Native.DispatchMessage(&message);
    }

    Stop();
    return 0;
  }

  public void RequestExit() => Native.PostMessage(_window, Native.WmClose, 0, 0);

  [UnmanagedCallersOnly]
  private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
  {
    try
    {
      if (_current?.Handle(window, message, wParam, lParam) is { } result) return result;
    }
    catch (Exception exception)
    {
      Log.Write(exception.ToString());
    }

    return Native.DefWindowProc(window, message, wParam, lParam);
  }

  private nint? Handle(nint window, uint message, nint wParam, nint lParam)
  {
    switch (message)
    {
      case TrayCallback:
        if ((uint)(lParam & 0xFFFF) is Native.WmRButtonUp or Native.WmLButtonUp) ShowMenu();
        return 0;
      case StatusChangedMessage:
        NotifyIcon(Native.NimModify);
        return 0;
      case MapChangedMessage:
        _map?.Update(_indicator.Map);
        return 0;
      case Native.WmDisplayChange:
        _indicator.CheckDisplays();
        return 0;
      case Native.WmClose:
        Native.DestroyWindow(window);
        return 0;
      case Native.WmEndSession:
        if (wParam != 0) Stop();
        return 0;
      case Native.WmDestroy:
        Native.PostQuitMessage(0);
        return 0;
    }

    if (_taskbarCreated != 0 && message == _taskbarCreated)
    {
      NotifyIcon(Native.NimAdd);
      return 0;
    }

    return null;
  }

  private void ShowMenu()
  {
    var menu = Native.CreatePopupMenu();
    try
    {
      Append(menu, Native.MfString | Native.MfGrayed, 0, $"ICP Info {Program.Version}: {_indicator.Status}");
      if (_indicator.UfcStatus is { } ufcStatus) Append(menu, Native.MfString | Native.MfGrayed, 0, $"UFC: {ufcStatus}");
      if (_indicator.PtoStatus is { } ptoStatus) Append(menu, Native.MfString | Native.MfGrayed, 0, $"PTO2: {ptoStatus}");
      var displays = _indicator.Displays;
      if (displays is not null) Append(menu, Native.MfString | (displays.Warning ? 0 : Native.MfGrayed), 0, $"{(displays.Warning ? "⚠ " : "")}DCS displays: {displays.Status}");
      Append(menu, Native.MfSeparator, 0, null);
      for (var i = 0; i < AppSettings.Modes.Length; i++)
      {
        var mode = AppSettings.Modes[i];
        Append(menu, Native.MfString | (_indicator.Mode == mode ? Native.MfChecked : 0), CommandModeBase + (uint)i, ModeLabel(mode));
      }

      Append(menu, Native.MfSeparator, 0, null);
      Append(menu, Native.MfString | (_indicator.ManualPause ? Native.MfChecked : 0), CommandPause, "Pause");
      Append(menu, Native.MfString, CommandSettings, "Open settings");
      Append(menu, Native.MfString, CommandControllers, "Show controllers");
      var dcs = DcsExport.Status();
      var telemetryMenu = Native.CreatePopupMenu();
      if (dcs == DcsExportStatus.NoDcs)
      {
        Append(telemetryMenu, Native.MfString | Native.MfGrayed, 0, "DCS not found (no Saved Games\\DCS)");
      }
      else
      {
        Append(telemetryMenu, Native.MfString | (dcs == DcsExportStatus.Installed ? Native.MfGrayed | Native.MfChecked : 0), CommandInstallDcs, dcs == DcsExportStatus.Installed ? "DCS export installed" : "Install DCS export");
        Append(telemetryMenu, Native.MfString | (DcsExport.CanRemove() ? 0 : Native.MfGrayed), CommandRemoveDcs, "Remove DCS export");
      }

      AppendSubmenu(menu, telemetryMenu, "DCS telemetry");
      var displaysMenu = Native.CreatePopupMenu();
      Append(displaysMenu, Native.MfString | (displays is { Fixable: true } ? 0 : Native.MfGrayed), CommandFixDisplays, _indicator.DcsRunning && displays is { Fixable: true } ? "Fix when DCS closes" : "Fix now");
      Append(displaysMenu, Native.MfString, CommandShowDisplays, "Show displays");
      AppendSubmenu(menu, displaysMenu, displays is { Warning: true } ? "⚠ DCS displays" : "DCS displays");
      if (developer && dcs == DcsExportStatus.Installed) Append(menu, Native.MfString | (_indicator.Discovering ? Native.MfChecked : 0), CommandDiscover, "Discover cockpit controls (this flight)");

      Append(menu, Native.MfSeparator, 0, null);
      Append(menu, Native.MfString, CommandExit, "Exit");

      Native.Point cursor;
      Native.GetCursorPos(&cursor);
      Native.SetForegroundWindow(_window);
      var command = (uint)Native.TrackPopupMenu(menu, Native.TpmRightButton | Native.TpmReturnCmd | Native.TpmNoNotify, cursor.X, cursor.Y, 0, _window, 0);
      Native.PostMessage(_window, Native.WmNull, 0, 0);
      Execute(command);
    }
    finally
    {
      Native.DestroyMenu(menu);
    }
  }

  private void Execute(uint command)
  {
    switch (command)
    {
      case CommandPause:
        _indicator.ManualPause = !_indicator.ManualPause;
        break;
      case CommandSettings:
        settingsFile.EnsureExists();
        Open(settingsFile.Path);
        break;
      case CommandControllers:
        var report = Path.Combine(AppContext.BaseDirectory, "controllers.txt");
        File.WriteAllText(report, DeviceReport.Build(settingsFile));
        Open(report);
        break;
      case CommandFixDisplays:
        _indicator.FixDisplays();
        break;
      case CommandShowDisplays:
        var displaysReport = Path.Combine(AppContext.BaseDirectory, "displays.txt");
        File.WriteAllText(displaysReport, DisplayReport.Build(settingsFile));
        Open(displaysReport);
        break;
      case CommandInstallDcs:
        Log.Write(DcsExport.Install());
        break;
      case CommandRemoveDcs:
        Log.Write(DcsExport.Remove());
        break;
      case CommandDiscover:
        _indicator.ToggleDiscovery();
        break;
      case CommandExit:
        Native.DestroyWindow(_window);
        break;
      case >= CommandModeBase when command < CommandModeBase + AppSettings.Modes.Length:
        settingsFile.SetMode(AppSettings.Modes[command - CommandModeBase]);
        _indicator.ReloadSettings();
        break;
    }
  }

  private static string ModeLabel(string mode) => mode switch
  {
    "auto" => "Auto (DCS data when flying)",
    "controllers" => "Controllers",
    _ => "Telemetry (DCS data)",
  };

  private void Open(string path)
  {
    fixed (char* operation = "open")
    fixed (char* file = path)
    fixed (char* notepad = "notepad.exe")
    fixed (char* quoted = $"\"{path}\"")
    {
      if (Native.ShellExecute(_window, operation, file, null, null, 1) > 32) return;
      Native.ShellExecute(_window, operation, notepad, quoted, null, 1);
    }
  }

  private static void Append(nint menu, uint flags, uint id, string? text)
  {
    fixed (char* label = text)
    {
      Native.AppendMenu(menu, flags, id, label);
    }
  }

  private static void AppendSubmenu(nint menu, nint submenu, string text)
  {
    fixed (char* label = text)
    {
      Native.AppendMenu(menu, Native.MfString | Native.MfPopup, (nuint)submenu, label);
    }
  }

  private void NotifyIcon(uint message)
  {
    var data = new Native.NotifyIconData
    {
      Size = (uint)sizeof(Native.NotifyIconData),
      Window = _window,
      Id = 1,
      Flags = Native.NifMessage | Native.NifIcon | Native.NifTip,
      CallbackMessage = TrayCallback,
      Icon = _icon,
    };

    var tip = $"ICP Info: {_indicator.Status}";
    tip.AsSpan(0, Math.Min(tip.Length, 127)).CopyTo(new Span<char>(data.Tip, 128));
    Native.ShellNotifyIcon(message, &data);
  }

  private void Stop()
  {
    if (_stopped) return;
    _stopped = true;
    _stop.Cancel();
    _thread?.Join(TimeSpan.FromSeconds(3));
    _map?.Destroy();

    var data = new Native.NotifyIconData { Size = (uint)sizeof(Native.NotifyIconData), Window = _window, Id = 1 };
    Native.ShellNotifyIcon(Native.NimDelete, &data);
    if (_icon != 0) Native.DestroyIcon(_icon);
    Log.Write("Exited");
  }
}
