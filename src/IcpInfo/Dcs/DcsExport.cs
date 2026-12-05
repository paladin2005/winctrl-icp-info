using System.Text;

namespace IcpInfo;

internal enum DcsExportStatus { NoDcs, NotInstalled, Installed }

internal static class DcsExport
{
  public const string ExportLine = "pcall(function() local IcpInfoLfs = require('lfs'); dofile(IcpInfoLfs.writedir() .. 'Scripts/IcpInfo/IcpInfoExport.lua'); end)";

  private const string Marker = "Scripts/IcpInfo/IcpInfoExport.lua";

  private static readonly string[] DumpPatterns = ["IcpInfo-cockpit-params*.txt", "IcpInfo-ded-*.txt", "IcpInfo-ufc-*.txt"];

  public static string? DcsFolder()
  {
    if (Native.SavedGamesFolder() is not { } savedGames) return null;
    var folder = Path.Combine(savedGames, "DCS");
    return Directory.Exists(folder) ? folder : null;
  }

  public static DcsExportStatus Status()
  {
    if (DcsFolder() is not { } folder) return DcsExportStatus.NoDcs;
    return HasLine(ReadExport(folder)) && File.Exists(ScriptPath(folder)) ? DcsExportStatus.Installed : DcsExportStatus.NotInstalled;
  }

  public static bool CanRemove() => DcsFolder() is { } folder && (HasLine(ReadExport(folder)) || File.Exists(ScriptPath(folder)));

  public static string Install()
  {
    var folder = DcsFolder() ?? throw new InvalidOperationException("Saved Games\\DCS was not found");
    WriteScript(folder);

    var export = ExportPath(folder);
    var text = ReadExport(folder);
    if (HasLine(text)) return $"The DCS export was already in {export}; the script is up to date";

    if (File.Exists(export)) Backup(export);
    var added = AddLine(text)[text.Length..];
    using (var stream = new FileStream(export, FileMode.Append, FileAccess.Write, FileShare.Read)) stream.Write(Encoding.Latin1.GetBytes(added));
    return $"DCS export installed: {ScriptPath(folder)}, and one line added at the end of {export}. It starts with the next mission.";
  }

  public static string Remove()
  {
    var folder = DcsFolder() ?? throw new InvalidOperationException("Saved Games\\DCS was not found");
    var export = ExportPath(folder);
    var text = ReadExport(folder);
    var message = $"DCS export removed. {export} is back as it was before ICP Info. It stops with the next mission.";
    if (HasLine(text))
    {
      var result = RemoveLine(text);
      if (result is null)
      {
        message = $"{export} has a changed ICP Info line, so it was left as it is: remove the line with {Marker} by hand.";
      }
      else
      {
        while (RemoveLine(result) is { } again) result = again;
        Backup(export);
        File.WriteAllBytes(export, Encoding.Latin1.GetBytes(result));
        if (HasLine(result)) message = $"The ICP Info line was removed from {export}, but a changed copy of it is still there: remove the line with {Marker} by hand.";
      }
    }

    var script = ScriptPath(folder);
    if (File.Exists(script)) File.Delete(script);
    var scriptFolder = Path.GetDirectoryName(script)!;
    if (Directory.Exists(scriptFolder) && !Directory.EnumerateFileSystemEntries(scriptFolder).Any()) Directory.Delete(scriptFolder);

    var logs = Path.Combine(folder, "Logs");
    var dumps = Directory.Exists(logs) ? DumpPatterns.SelectMany(pattern => Directory.EnumerateFiles(logs, pattern)).ToList() : [];
    foreach (var dump in dumps) File.Delete(dump);
    return dumps.Count > 0 ? $"{message} {dumps.Count} diagnostic dumps deleted from {logs}." : message;
  }

  public static void UpdateScriptIfInstalled()
  {
    if (DcsFolder() is not { } folder || !File.Exists(ScriptPath(folder))) return;
    var current = File.ReadAllText(ScriptPath(folder));
    if (current == Script()) return;
    WriteScript(folder);
    Log.Write("DCS export script updated");
  }

  public static bool HasLine(string exportText) => exportText.Contains(Marker, StringComparison.OrdinalIgnoreCase);

  public static string AddLine(string exportText)
  {
    if (HasLine(exportText)) return exportText;
    var newline = exportText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    return exportText.Length == 0 || exportText.EndsWith('\n') ? exportText + ExportLine + newline : exportText + newline + ExportLine;
  }

  public static string? RemoveLine(string exportText)
  {
    var start = 0;
    while ((start = exportText.IndexOf(ExportLine, start, StringComparison.Ordinal)) >= 0)
    {
      var end = start + ExportLine.Length;
      if (start == 0 || exportText[start - 1] == '\n')
      {
        if (end == exportText.Length)
        {
          var cut = start;
          if (cut > 0 && exportText[cut - 1] == '\n') cut--;
          if (cut > 0 && exportText[cut - 1] == '\r') cut--;
          return exportText[..cut];
        }

        if (exportText[end] == '\n') return exportText[..start] + exportText[(end + 1)..];
        if (exportText[end] == '\r' && end + 1 < exportText.Length && exportText[end + 1] == '\n') return exportText[..start] + exportText[(end + 2)..];
      }

      start = end;
    }

    return null;
  }

  public static string Script()
  {
    using var stream = typeof(DcsExport).Assembly.GetManifestResourceStream("IcpInfo.IcpInfoExport.lua") ?? throw new InvalidOperationException("The DCS export resource is missing");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }

  private static string ExportPath(string dcsFolder) => Path.Combine(dcsFolder, "Scripts", "Export.lua");

  private static string ReadExport(string dcsFolder)
  {
    var export = ExportPath(dcsFolder);
    return File.Exists(export) ? Encoding.Latin1.GetString(File.ReadAllBytes(export)) : "";
  }

  private static void Backup(string export) => File.Copy(export, $"{export}.bak-icpinfo-{DateTimeOffset.Now:yyyyMMdd-HHmmss}", overwrite: true);

  private static string ScriptPath(string dcsFolder) => Path.Combine(dcsFolder, "Scripts", "IcpInfo", "IcpInfoExport.lua");

  private static void WriteScript(string dcsFolder)
  {
    var path = ScriptPath(dcsFolder);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, Script());
  }
}
