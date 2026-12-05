using System.Globalization;

namespace IcpInfo;

internal static class UfcPages
{
  private const double PoundsPerKilogram = 2.20462;

  public static Dictionary<string, string> Fuel(DcsState state) => FuelPage(state, state.Value("fuel"));

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> FuelShare(double capacityKilograms) =>
    state => FuelPage(state, state.Value("fuelint") * capacityKilograms);

  public static string FuelText(double amount)
  {
    var whole = Math.Max(0, Math.Floor(amount));
    return whole < 10000 ? whole.ToString("0", CultureInfo.InvariantCulture) : Math.Min(99, Math.Floor(whole / 1000)).ToString("0", CultureInfo.InvariantCulture) + "K";
  }

  private static Dictionary<string, string> FuelPage(DcsState state, double? kilograms)
  {
    var page = new Dictionary<string, string>(StringComparer.Ordinal);
    if (kilograms is not { } fuel) return page;
    var units = UnitSystem.For(new UnitSettings(), state.Aircraft);
    page["UFC_OptionDisplay1"] = FuelText(units.Fuel == FuelUnit.Kilograms ? fuel : fuel * PoundsPerKilogram);
    return page;
  }
}
