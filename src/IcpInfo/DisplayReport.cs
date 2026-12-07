using System.Globalization;
using System.Text;

namespace IcpInfo;

internal static class DisplayReport
{
  public static string Build(SettingsFile settingsFile)
  {
    var loaded = settingsFile.Load();
    var screens = DisplayScreens.Current();
    var text = new StringBuilder();
    text.AppendLine(CultureInfo.InvariantCulture, $"ICP Info: screens and DCS displays ({DateTimeOffset.Now:yyyy-MM-dd HH:mm})");
    text.AppendLine();
    text.AppendLine("How to use this list");
    text.AppendLine("  1. Copy the \"dcsDisplays\" block below into IcpInfo.jsonc, over the one there.");
    text.AppendLine("  2. ICP Info writes its DCS monitor setup, \"ICP Info\". In DCS choose it once in");
    text.AppendLine("     Options > System > Monitors, restart DCS and save your options preset.");
    text.AppendLine("  3. From then on, with \"check\": \"fix\", ICP Info puts the DCS window back to cover the game");
    text.AppendLine("     screen and the cockpit screens whenever DCS has changed it, for example after a flight");
    text.AppendLine("     with the cockpit screens off.");
    text.AppendLine("  Positions are Windows desktop pixels: x,y,width x height. The game screen holds the 3D view");
    text.AppendLine("  and the menus; the cockpit screens are covered by the DCS window; each viewport is where DCS");
    text.AppendLine("  draws one cockpit display, by its DCS name.");
    text.AppendLine();
    text.AppendLine("Screens now");
    foreach (var screen in screens.OrderBy(s => s.Bounds.Y).ThenBy(s => s.Bounds.X))
    {
      var kind = screen.Primary ? "primary" : screen.IsDisplayLink ? "DisplayLink" : "";
      text.AppendLine(CultureInfo.InvariantCulture, $"  {screen.Bounds,-20} {(screen.Portrait ? "portrait" : "landscape"),-10} {kind,-12} {screen.Adapter} ({screen.Device})");
    }

    text.AppendLine();
    text.AppendLine("Suggested settings for these screens");
    if (DcsDisplays.Suggest(screens) is { } suggestion)
    {
      text.AppendLine("  The game screen is your primary screen. The cockpit screens are the DisplayLink screens (the");
      text.AppendLine("  WinWing MFDs), left to right: LEFT_MFCD, then CENTER_MFCD and EHSI on a third one in the middle");
      text.AppendLine("  (the F/A-18C AMPCD, the F-16C EHSI, the AH-64D TEDAC, the OH-58D centre display), then RIGHT_MFCD.");
      text.AppendLine("  On a 768x1024 WinWing MFD screen the display sits where SimAppPro puts it.");
      if (suggestion.Cockpit.Count == 0) text.AppendLine("  No DisplayLink screen is connected: add your cockpit screens and viewports by hand.");
      text.AppendLine(DcsDisplays.SettingsBlock(suggestion, "  ") + ",");
    }
    else
    {
      text.AppendLine("  No screen found.");
    }

    text.AppendLine();
    text.AppendLine("Your settings");
    var displays = loaded.Settings?.DcsDisplays;
    if (loaded.Settings is null)
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"  IcpInfo.jsonc has an error{(loaded.Line is { } line ? $" on line {line}" : "")}: {loaded.Error}");
    }
    else if (displays is not { Enabled: true } || displays.Layout() is not { } layout)
    {
      text.AppendLine("  \"dcsDisplays\" is off: ICP Info does not look at or change the DCS display files.");
    }
    else
    {
      var result = DcsDisplays.Check(layout, DcsExport.DcsFolder(), screens, false);
      text.AppendLine(CultureInfo.InvariantCulture, $"  {(result.Warning ? "PROBLEM: " : "")}{result.Status}");
      foreach (var line in result.Lines) text.AppendLine(CultureInfo.InvariantCulture, $"  {line}");
    }

    return text.ToString();
  }
}
