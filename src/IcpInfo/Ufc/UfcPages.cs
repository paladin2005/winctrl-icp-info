using System.Globalization;

namespace IcpInfo;

internal static class UfcPages
{
  private const double ApacheFuelPounds = 376 * 6.692;

  public static Dictionary<string, string> Apache(DcsState state)
  {
    var page = new Dictionary<string, string>(StringComparer.Ordinal);
    if (state.Value("fuelint") is { } fuel) page["UFC_OptionDisplay1"] = Math.Clamp(Math.Round(fuel * ApacheFuelPounds), 0, 9999).ToString("0", CultureInfo.InvariantCulture);
    return page;
  }
}
