using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace IcpInfo;

internal readonly record struct DcsViewport(string Name, ScreenRect Rect);

internal sealed record DcsDisplayLayout(ScreenRect Game, IReadOnlyList<ScreenRect> Cockpit, IReadOnlyList<DcsViewport> Viewports)
{
  public ScreenRect Window => Cockpit.Aggregate(Game, (all, screen) => all.Union(screen));
}

internal sealed record DcsOptions(string? MonitorSetup, double? Width, double? Height, double? Aspect, bool? FullScreen);

internal sealed record DcsDisplayResult(string Status, bool Warning, bool Fixable, IReadOnlyList<string> Lines);

internal static partial class DcsDisplays
{
  public const string SetupName = "icpinfo";
  public const string SetupFile = "IcpInfo.lua";
  public const string OptionsBackup = "options.lua.bak-icpinfo";
  private const string Newline = "\r\n";
  private const int WinWingMfdWidth = 768;
  private const int WinWingMfdHeight = 1024;

  public static DcsDisplayResult Check(DcsDisplayLayout layout, string? dcsFolder, IReadOnlyList<DisplayScreen> screens, bool fix)
  {
    if (dcsFolder is null) return new DcsDisplayResult("DCS not found", false, false, ["Saved Games\\DCS was not found"]);
    var config = Path.Combine(dcsFolder, "Config");
    var window = layout.Window;
    var lines = new List<string>();
    var problems = new List<string>();
    var fixes = new List<string>();
    string? note = null;

    var setupPath = Path.Combine(config, "MonitorSetup", SetupFile);
    var setup = MonitorSetup(layout);
    if (Read(setupPath) != setup)
    {
      if (fix)
      {
        Directory.CreateDirectory(Path.GetDirectoryName(setupPath)!);
        Write(setupPath, setup);
        fixes.Add("monitor setup");
        lines.Add($"Wrote the ICP Info monitor setup: {setupPath}");
      }
      else
      {
        problems.Add("monitor setup out of date");
        lines.Add($"{setupPath} is missing or does not match the settings");
      }
    }

    var optionsPath = Path.Combine(config, "options.lua");
    var optionsText = Read(optionsPath);
    if (optionsText is null)
    {
      note = "no DCS options yet";
      lines.Add($"{optionsPath} is missing: start DCS once");
    }
    else
    {
      var options = ReadOptions(optionsText);
      if (!string.Equals(options.MonitorSetup?.Trim(), SetupName, StringComparison.OrdinalIgnoreCase))
      {
        note = $"not in use (DCS monitors: {options.MonitorSetup ?? "?"})";
        lines.Add($"DCS uses the \"{options.MonitorSetup}\" monitor setup, so its window is left as it is. To use ICP Info's: in DCS, Options > System > Monitors: ICP Info, then save your options preset.");
      }
      else
      {
        if (!OptionsMatch(options, window))
        {
          var was = string.Create(CultureInfo.InvariantCulture, $"{options.Width}x{options.Height}{(options.FullScreen == true ? ", full screen" : "")}");
          if (fix)
          {
            BackupOnce(optionsPath, Path.Combine(config, OptionsBackup));
            Write(optionsPath, PatchOptions(optionsText, window));
            fixes.Add("DCS resolution");
            lines.Add($"Set the DCS resolution in {optionsPath} to {window.Width}x{window.Height}, windowed (it was {was})");
          }
          else
          {
            problems.Add("DCS resolution wrong");
            lines.Add($"{optionsPath}: the resolution is {was}, it should be {window.Width}x{window.Height}, windowed");
          }
        }

        var appPath = Path.Combine(config, "appSettings.lua");
        var appText = Read(appPath);
        var placement = appText is null ? null : WindowPlacement(appText);
        if (placement != window)
        {
          if (fix)
          {
            Write(appPath, PatchAppSettings(appText, window));
            fixes.Add("DCS window");
            lines.Add($"Set the DCS window in {appPath} to {window} (it was {placement?.ToString() ?? "missing"})");
          }
          else
          {
            problems.Add("DCS window size wrong");
            lines.Add($"{appPath}: the DCS window is {placement?.ToString() ?? "missing"}, it should be {window}");
          }
        }
      }
    }

    var bounds = screens.Select(s => s.Bounds).ToHashSet();
    var screenProblems = new List<string>();
    if (!bounds.Contains(layout.Game))
    {
      screenProblems.Add("game screen not found");
      lines.Add($"No screen at {layout.Game} (gameScreen)");
    }

    var missing = layout.Cockpit.Where(c => !bounds.Contains(c)).ToList();
    var cockpitOff = missing.Count > 0 && missing.Count == layout.Cockpit.Count;
    if (cockpitOff)
    {
      lines.Add($"No screen at {string.Join(", ", missing)} (cockpitScreens): they are off, or Windows moved them");
    }
    else if (missing.Count > 0)
    {
      screenProblems.Add("cockpit screen missing");
      lines.AddRange(missing.Select(m => $"No screen at {m} (cockpitScreens)"));
    }

    var warning = problems.Count > 0 || screenProblems.Count > 0;
    var status = problems.FirstOrDefault() ?? screenProblems.FirstOrDefault() ?? note ?? (cockpitOff ? "OK, cockpit screens off" : "OK");
    if (fixes.Count > 0 && !warning) status += $" (fixed: {string.Join(", ", fixes)})";
    return new DcsDisplayResult(status, warning, problems.Count > 0, lines);
  }

  public static string MonitorSetup(DcsDisplayLayout layout)
  {
    var window = layout.Window;
    var text = new StringBuilder();
    text.Append("_ = function(p) return p; end;" + Newline);
    text.Append("name = _('ICP Info');" + Newline);
    text.Append("Description = 'Written by ICP Info from dcsDisplays in IcpInfo.jsonc. ICP Info rewrites it when they change.'" + Newline);
    text.Append("Viewports =" + Newline + "{" + Newline + "  Center =" + Newline + "  {" + Newline);
    AppendRect(text, "    ", layout.Game, window);
    text.Append("    viewDx = 0;" + Newline);
    text.Append("    viewDy = 0;" + Newline);
    text.Append(CultureInfo.InvariantCulture, $"    aspect = {Number(layout.Game.Aspect)};{Newline}");
    text.Append("  }" + Newline + "}" + Newline);
    foreach (var viewport in layout.Viewports)
    {
      text.Append(Newline + viewport.Name + " =" + Newline + "{" + Newline);
      AppendRect(text, "  ", viewport.Rect, window);
      text.Append("}" + Newline);
    }

    text.Append(Newline + "UIMainView = Viewports.Center" + Newline);
    text.Append("GU_MAIN_VIEWPORT = Viewports.Center" + Newline);
    return text.ToString();
  }

  private static void AppendRect(StringBuilder text, string indent, ScreenRect rect, ScreenRect window)
  {
    text.Append(CultureInfo.InvariantCulture, $"{indent}x = {rect.X - window.X};{Newline}");
    text.Append(CultureInfo.InvariantCulture, $"{indent}y = {rect.Y - window.Y};{Newline}");
    text.Append(CultureInfo.InvariantCulture, $"{indent}width = {rect.Width};{Newline}");
    text.Append(CultureInfo.InvariantCulture, $"{indent}height = {rect.Height};{Newline}");
  }

  public static DcsOptions ReadOptions(string text)
  {
    if (Block(text, GraphicsOpener(), 1) is not { } block) return new DcsOptions(null, null, null, null, null);
    var values = Values(text, block);
    return new DcsOptions(
      values.TryGetValue("multiMonitorSetup", out var setup) ? setup.Trim().Trim('"') : null,
      Parse(values.GetValueOrDefault("width")),
      Parse(values.GetValueOrDefault("height")),
      Parse(values.GetValueOrDefault("aspect")),
      values.GetValueOrDefault("fullScreen")?.Trim() switch { "true" => true, "false" => false, _ => null });
  }

  public static bool OptionsMatch(DcsOptions options, ScreenRect window) =>
    options.Width == window.Width && options.Height == window.Height && options.FullScreen == false &&
    options.Aspect is { } aspect && Math.Abs(aspect - window.Aspect) < 1e-6;

  public static string PatchOptions(string text, ScreenRect window)
  {
    var block = Block(text, GraphicsOpener(), 1) ?? throw new InvalidDataException("options.lua has no graphics table");
    var wanted = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["width"] = window.Width.ToString(CultureInfo.InvariantCulture),
      ["height"] = window.Height.ToString(CultureInfo.InvariantCulture),
      ["aspect"] = Number(window.Aspect),
      ["fullScreen"] = "false",
    };
    return PatchTable(text, block, wanted, "\t\t");
  }

  public static ScreenRect? WindowPlacement(string text)
  {
    if (Block(text, PlacementOpener(), 0) is not { } block) return null;
    var values = Values(text, block);
    if (Parse(values.GetValueOrDefault("x")) is not { } x || Parse(values.GetValueOrDefault("y")) is not { } y || Parse(values.GetValueOrDefault("w")) is not { } w || Parse(values.GetValueOrDefault("h")) is not { } h) return null;
    return w > 0 && h > 0 ? new ScreenRect((int)x, (int)y, (int)w, (int)h) : null;
  }

  public static string PatchAppSettings(string? text, ScreenRect window)
  {
    var wanted = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["y"] = window.Y.ToString(CultureInfo.InvariantCulture),
      ["x"] = window.X.ToString(CultureInfo.InvariantCulture),
      ["w"] = window.Width.ToString(CultureInfo.InvariantCulture),
      ["h"] = window.Height.ToString(CultureInfo.InvariantCulture),
    };
    if (text is null) return PlacementTable(wanted, Newline) + Newline;
    if (Block(text, PlacementOpener(), 0) is { } block) return PatchTable(text, block, wanted, "    ");
    var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    return PlacementTable(wanted, newline) + newline + newline + text;
  }

  private static string PlacementTable(Dictionary<string, string> values, string newline) =>
    "windowPlacement = {" + newline + string.Concat(values.Select(v => $"    [\"{v.Key}\"] = {v.Value},{newline}")) + "}";

  private static string PatchTable(string text, (int Start, int End) block, Dictionary<string, string> wanted, string defaultIndent)
  {
    var entries = Entries(text, block).ToList();
    var result = new StringBuilder(text.Length + 64);
    var position = 0;
    foreach (var entry in entries)
    {
      if (!wanted.TryGetValue(entry.Key, out var value)) continue;
      result.Append(text, position, entry.ValueStart - position).Append(value);
      position = entry.ValueStart + entry.Value.Length;
    }

    var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var indent = entries.Count > 0 ? Indent(text, entries[0].KeyStart) : defaultIndent;
    var added = wanted.Keys.Where(k => entries.All(e => e.Key != k)).ToList();
    if (added.Count > 0)
    {
      var closing = LineStart(text, block.End);
      var insertAt = string.IsNullOrWhiteSpace(text[closing..block.End]) ? closing : block.End;
      result.Append(text, position, insertAt - position);
      if (insertAt == block.End) result.Append(newline);
      foreach (var key in added) result.Append(CultureInfo.InvariantCulture, $"{indent}[\"{key}\"] = {wanted[key]},{newline}");
      position = insertAt;
    }

    result.Append(text, position, text.Length - position);
    return result.ToString();
  }

  private sealed record Entry(string Key, string Value, int KeyStart, int ValueStart);

  private static IEnumerable<Entry> Entries(string text, (int Start, int End) block)
  {
    foreach (Match match in TableEntry().Matches(text[..block.End], block.Start))
    {
      yield return new Entry(match.Groups[1].Value, match.Groups[2].Value.TrimEnd(), match.Index, match.Groups[2].Index);
    }
  }

  private static Dictionary<string, string> Values(string text, (int Start, int End) block)
  {
    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var entry in Entries(text, block)) values.TryAdd(entry.Key, entry.Value);
    return values;
  }

  private static (int Start, int End)? Block(string text, Regex opener, int depth)
  {
    foreach (Match match in opener.Matches(text))
    {
      var open = match.Index + match.Length - 1;
      if (Depth(text, match.Index) != depth) continue;
      if (Close(text, open) is { } close) return (open + 1, close);
    }

    return null;
  }

  private static int Depth(string text, int index)
  {
    var depth = 0;
    var quoted = false;
    for (var i = 0; i < index; i++)
    {
      var c = text[i];
      if (quoted)
      {
        if (c == '\\') i++;
        else if (c == '"') quoted = false;
      }
      else if (c == '"') quoted = true;
      else if (c == '{') depth++;
      else if (c == '}') depth--;
    }

    return depth;
  }

  private static int? Close(string text, int open)
  {
    var depth = 0;
    var quoted = false;
    for (var i = open; i < text.Length; i++)
    {
      var c = text[i];
      if (quoted)
      {
        if (c == '\\') i++;
        else if (c == '"') quoted = false;
      }
      else if (c == '"') quoted = true;
      else if (c == '{') depth++;
      else if (c == '}' && --depth == 0) return i;
    }

    return null;
  }

  private static int LineStart(string text, int index)
  {
    var newline = text.LastIndexOf('\n', Math.Max(0, index - 1));
    return newline < 0 ? 0 : newline + 1;
  }

  private static string Indent(string text, int index)
  {
    var start = LineStart(text, index);
    var end = start;
    while (end < index && text[end] is ' ' or '\t') end++;
    return text[start..end];
  }

  private static double? Parse(string? value) =>
    double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

  private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

  private static readonly (Regex Aircraft, int? Seat, string[][] Displays)[] ModuleDisplays =
  [
    (Module("^FA-18C"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"], ["CENTER_MFCD"]]),
    (Module("^F-16C"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"], ["EHSI"]]),
    (Module("^(A-10C|AV8B)"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"]]),
    (Module("^AH-64D"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"]]),
    (Module("^AH-64D"), 1, [["TEDAC", "CENTER_MFCD"]]),
    (Module("^OH-?58D"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"], ["CENTER_MFCD"]]),
    (Module("^F-4E"), 0, [["F4E_Dscg_Pilot"], ["F4E_Rwr"], ["F4E_HeadUpDisplay"]]),
    (Module("^F-4E"), 1, [["F4E_Dscg_Wso"]]),
    (Module("^Mirage-F1"), null, [["LEFT_MFCD"], ["RIGHT_MFCD"], ["ALR300"]]),
    (Module("^MiG-21"), null, [["RP22", "RIGHT_MFCD"]]),
    (Module("^Ka-50"), null, [["Shkval", "LEFT_MFCD"], ["ABRIS", "RIGHT_MFCD"]]),
    (Module("^F-5E"), null, [["RIGHT_MFCD"]]),
  ];

  private static Regex Module(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

  public static bool UsesArea(string aircraft, int seat, DcsDisplayLayout? layout, ScreenRect area)
  {
    if (layout is null) return false;
    foreach (var (pattern, wantedSeat, displays) in ModuleDisplays)
    {
      if (!pattern.IsMatch(aircraft) || (wantedSeat is { } s && s != seat)) continue;
      foreach (var names in displays)
      {
        var used = names.Select(n => layout.Viewports.Where(v => v.Name == n).Select(v => (ScreenRect?)v.Rect).FirstOrDefault()).FirstOrDefault(r => r is not null);
        if (used is { } rect && rect.Intersects(area)) return true;
      }
    }

    return false;
  }

  public static DcsDisplayLayout? Suggest(IReadOnlyList<DisplayScreen> screens)
  {
    if ((screens.FirstOrDefault(s => s.Primary) ?? screens.FirstOrDefault()) is not { } game) return null;
    var cockpit = screens.Where(s => s.IsDisplayLink && s != game).OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).Select(s => s.Bounds).ToList();
    var viewports = new List<DcsViewport>();
    for (var i = 0; i < cockpit.Count; i++)
    {
      string[] names = i == 0 ? ["LEFT_MFCD"] : i == cockpit.Count - 1 ? ["RIGHT_MFCD"] : i == 1 ? ["CENTER_MFCD", "EHSI"] : [];
      viewports.AddRange(names.Select(name => new DcsViewport(name, DisplayArea(cockpit[i]))));
    }

    return new DcsDisplayLayout(game.Bounds, cockpit, viewports);
  }

  public static ScreenRect DisplayArea(ScreenRect screen) =>
    screen.Width == WinWingMfdWidth && screen.Height == WinWingMfdHeight ? new ScreenRect(screen.X + 8, screen.Y + 256, screen.Width - 16, screen.Height - 262) : screen;

  public static string SettingsBlock(DcsDisplayLayout layout, string indent)
  {
    var text = new StringBuilder();
    text.AppendLine(CultureInfo.InvariantCulture, $"{indent}\"dcsDisplays\": {{");
    text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  \"check\": \"fix\",");
    text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  \"gameScreen\": \"{layout.Game}\",");
    text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  \"cockpitScreens\": [ {string.Join(", ", layout.Cockpit.Select(c => $"\"{c}\""))} ],");
    if (layout.Viewports.Count == 0)
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  \"viewports\": {{ }}");
    }
    else
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  \"viewports\": {{");
      for (var i = 0; i < layout.Viewports.Count; i++)
      {
        var viewport = layout.Viewports[i];
        text.AppendLine(CultureInfo.InvariantCulture, $"{indent}    \"{viewport.Name}\": \"{viewport.Rect}\"{(i < layout.Viewports.Count - 1 ? "," : "")}");
      }

      text.AppendLine(CultureInfo.InvariantCulture, $"{indent}  }}");
    }

    text.Append(CultureInfo.InvariantCulture, $"{indent}}}");
    return text.ToString();
  }

  private static string? Read(string path) => File.Exists(path) ? File.ReadAllText(path, Encoding.Latin1) : null;

  private static void Write(string path, string text)
  {
    var temporary = path + ".icpinfo-new";
    File.WriteAllText(temporary, text, Encoding.Latin1);
    File.Move(temporary, path, true);
  }

  private static void BackupOnce(string path, string backup)
  {
    if (!File.Exists(backup)) File.Copy(path, backup);
  }

  [GeneratedRegex(@"\[""graphics""\]\s*=\s*\{")]
  private static partial Regex GraphicsOpener();

  [GeneratedRegex(@"\bwindowPlacement\s*=\s*\{")]
  private static partial Regex PlacementOpener();

  [GeneratedRegex(@"\[""(\w+)""\]\s*=\s*(""(?:[^""\\]|\\.)*""|[^,\r\n}]+)")]
  private static partial Regex TableEntry();
}
