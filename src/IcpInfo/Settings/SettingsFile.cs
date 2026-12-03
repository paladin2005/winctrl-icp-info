using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace IcpInfo;

internal sealed record SettingsResult(AppSettings? Settings, string? Error, long? Line);

[JsonSourceGenerationOptions(
  PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
  ReadCommentHandling = JsonCommentHandling.Skip,
  AllowTrailingCommas = true,
  UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;

internal sealed partial class SettingsFile(string path)
{
  public string Path => path;

  public DateTime LastWriteUtc() => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;

  public void EnsureExists()
  {
    if (!File.Exists(path)) File.WriteAllText(path, DefaultText());
  }

  public SettingsResult Load()
  {
    if (!File.Exists(path)) return new SettingsResult(null, $"{System.IO.Path.GetFileName(path)} is missing", null);
    return Parse(File.ReadAllText(path));
  }

  public void SetMode(string mode)
  {
    var text = File.Exists(path) ? File.ReadAllText(path) : DefaultText();
    File.WriteAllText(path, WithMode(text, mode));
  }

  public static string WithMode(string text, string mode)
  {
    var existing = ModeSetting().Match(text);
    if (existing.Success) return text[..existing.Groups[1].Index] + mode + text[(existing.Groups[1].Index + existing.Groups[1].Length)..];
    var brace = text.IndexOf('{');
    if (brace < 0) return text;
    var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    return text[..(brace + 1)] + $"{newline}  \"mode\": \"{mode}\"," + text[(brace + 1)..];
  }

  [GeneratedRegex("""^\s*"mode"\s*:\s*"([^"]*)"\s*,?""", RegexOptions.Multiline)]
  private static partial Regex ModeSetting();

  public static SettingsResult Parse(string text)
  {
    try
    {
      var settings = JsonSerializer.Deserialize(text, SettingsJson.Default.AppSettings);
      if (settings is null) return new SettingsResult(null, "the file is empty", null);
      return settings.Validate() is { } problem ? new SettingsResult(null, problem, null) : new SettingsResult(settings, null, null);
    }
    catch (JsonException exception)
    {
      return new SettingsResult(null, Describe(exception.Message), exception.LineNumber + 1);
    }
  }

  private static string Describe(string message)
  {
    if (UnknownProperty().Match(message) is { Success: true } unknown) return $"unknown setting {unknown.Groups[1].Value}";
    var cut = message.IndexOf(" Path:", StringComparison.Ordinal);
    return cut > 0 ? message[..cut] : message;
  }

  [GeneratedRegex("^The JSON property '(.+?)' could not be mapped")]
  private static partial Regex UnknownProperty();

  public static string DefaultText()
  {
    using var stream = typeof(SettingsFile).Assembly.GetManifestResourceStream("IcpInfo.default.jsonc") ?? throw new InvalidOperationException("The default settings resource is missing");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
