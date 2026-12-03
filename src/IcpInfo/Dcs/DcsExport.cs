namespace IcpInfo;

internal enum DcsExportStatus { NoDcs, NotInstalled, Installed }

internal static class DcsExport
{
  public const string ExportLine = "pcall(function() local IcpInfoLfs = require('lfs'); dofile(IcpInfoLfs.writedir() .. 'Scripts/IcpInfo/IcpInfoExport.lua'); end)";

  public static string? DcsFolder()
  {
    if (Native.SavedGamesFolder() is not { } savedGames) return null;
    var folder = Path.Combine(savedGames, "DCS");
    return Directory.Exists(folder) ? folder : null;
  }

  public static DcsExportStatus Status()
  {
    if (DcsFolder() is not { } folder) return DcsExportStatus.NoDcs;
    var export = Path.Combine(folder, "Scripts", "Export.lua");
    return File.Exists(export) && HasLine(File.ReadAllText(export)) && File.Exists(ScriptPath(folder)) ? DcsExportStatus.Installed : DcsExportStatus.NotInstalled;
  }

  public static string Install()
  {
    var folder = DcsFolder() ?? throw new InvalidOperationException("Saved Games\\DCS was not found");
    WriteScript(folder);

    var export = Path.Combine(folder, "Scripts", "Export.lua");
    var text = File.Exists(export) ? File.ReadAllText(export) : "";
    if (HasLine(text)) return $"The DCS export was already in {export}; the script is up to date";

    if (File.Exists(export)) File.Copy(export, $"{export}.bak-icpinfo-{DateTimeOffset.Now:yyyyMMdd-HHmmss}");
    File.WriteAllText(export, AddLine(text));
    return $"DCS export installed: {ScriptPath(folder)}, and one line added to {export}. It starts with the next mission.";
  }

  public static void UpdateScriptIfInstalled()
  {
    if (DcsFolder() is not { } folder || !File.Exists(ScriptPath(folder))) return;
    var current = File.ReadAllText(ScriptPath(folder));
    if (current == Script()) return;
    WriteScript(folder);
    Log.Write("DCS export script updated");
  }

  public static bool HasLine(string exportText) => exportText.Contains("Scripts/IcpInfo/IcpInfoExport.lua", StringComparison.OrdinalIgnoreCase);

  public static string AddLine(string exportText)
  {
    if (HasLine(exportText)) return exportText;
    var newline = exportText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var separator = exportText.Length == 0 || exportText.EndsWith('\n') ? "" : newline;
    return exportText + separator + ExportLine + newline;
  }

  public static string Script()
  {
    using var stream = typeof(DcsExport).Assembly.GetManifestResourceStream("IcpInfo.IcpInfoExport.lua") ?? throw new InvalidOperationException("The DCS export resource is missing");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }

  private static string ScriptPath(string dcsFolder) => Path.Combine(dcsFolder, "Scripts", "IcpInfo", "IcpInfoExport.lua");

  private static void WriteScript(string dcsFolder)
  {
    var path = ScriptPath(dcsFolder);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, Script());
  }
}
