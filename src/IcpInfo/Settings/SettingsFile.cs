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
