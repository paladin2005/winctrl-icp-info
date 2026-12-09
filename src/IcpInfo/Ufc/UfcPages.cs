using System.Globalization;

namespace IcpInfo;

internal sealed record GaugeScale(double[] Values, double[] Positions)
{
  public double Value(double position)
  {
    if (position <= Positions[0]) return Values[0];
    for (var i = 1; i < Positions.Length; i++)
    {
      if (position <= Positions[i]) return Values[i - 1] + (Values[i] - Values[i - 1]) * (position - Positions[i - 1]) / (Positions[i] - Positions[i - 1]);
    }

    return Values[^1];
  }
}

internal static class UfcPages
{
  private const double PoundsPerKilogram = 2.20462;
  private const double LargestShare = 1.05;
  private const double SpeedBrakeShown = 0.02;
  public const string SpeedBrakeParam = "BASE_SENSOR_SPEED_BRAKE_POS";
  public const string FuelTotalParam = "BASE_SENSOR_FUEL_TOTAL";
  public const string FuelKey = "fuel";

  public static Dictionary<string, string> Fuel(DcsState state) => FuelPage(state, state.Value("fuel"));

  public static Dictionary<string, string> FuelTotal(DcsState state) => FuelPage(state, state.Params.TryGetValue(FuelTotalParam, out var kilograms) ? kilograms : null);

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> FuelShare(double capacityKilograms) =>
    state => FuelPage(state, state.Value("fuelint") is { } fuel && fuel <= LargestShare ? fuel * capacityKilograms : state.Value("fuelint"));

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> FuelGauge(GaugeScale scale, params int[] needles) =>
    FuelGauges([.. needles.Select(arg => (arg, scale))]);

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> FuelGauges(params (int Arg, GaugeScale Scale)[] needles) => state =>
  {
    var page = new Dictionary<string, string>(StringComparer.Ordinal);
    if (state.Lamps is not { } args) return page;
    var total = 0.0;
    foreach (var (arg, scale) in needles)
    {
      if (!args.TryGetValue(arg, out var position)) return page;
      total += Math.Max(0, scale.Value(position));
    }

    SetFuel(page, total);
    return page;
  };

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> FuelCounter(params (int Arg, int Place)[] drums) => state =>
  {
    var page = new Dictionary<string, string>(StringComparer.Ordinal);
    if (state.Lamps is not { } args) return page;
    var total = 0;
    foreach (var (arg, place) in drums)
    {
      if (!args.TryGetValue(arg, out var position)) return page;
      total += (int)Math.Floor(position * 10 + 0.05) % 10 * place;
    }

    SetFuel(page, total);
    return page;
  };

  public static Func<DcsState, IReadOnlyDictionary<string, string>?> WithSpeedBrake(Func<DcsState, IReadOnlyDictionary<string, string>?> page) => state =>
  {
    var result = new Dictionary<string, string>(page(state) ?? new Dictionary<string, string>(), StringComparer.Ordinal);
    if ((state.Params.TryGetValue(SpeedBrakeParam, out var position) ? position : state.Value("speedbrake")) is { } brake && brake > SpeedBrakeShown)
    {
      result["UFC_ScratchPadString1Display"] = "S";
      result["UFC_ScratchPadString2Display"] = "B";
      result["UFC_ScratchPadNumberDisplay"] = Math.Round(Math.Clamp(brake, 0, 1) * 100).ToString("0", CultureInfo.InvariantCulture);
    }

    return result;
  };

  public static string? FuelAmount(DcsState state) =>
    AircraftProfiles.Ufc(state.Aircraft, state.Seat) is { Indicator: null } source && source.Values(state) is { } values && values.TryGetValue(FuelKey, out var fuel) ? fuel : null;

  private static void SetFuel(Dictionary<string, string> page, double amount)
  {
    page["UFC_OptionDisplay1"] = FuelText(amount);
    page[FuelKey] = Math.Max(0, Math.Floor(amount)).ToString("0", CultureInfo.InvariantCulture);
  }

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
    SetFuel(page, units.Fuel == FuelUnit.Kilograms ? fuel : fuel * PoundsPerKilogram);
    return page;
  }
}
