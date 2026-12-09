using System.Globalization;

namespace IcpInfo;

internal static class TelemetryText
{
  public static readonly string[] Keys = ["ias", "tas", "gs", "mach", "alt", "agl", "ralt", "vs", "hdg", "g", "aoa", "fuel", "rpm", "gear", "flaps", "time"];

  private const double Knots = 1.943844;
  private const double KilometersPerHour = 3.6;
  private const double MilesPerHour = 2.236936;
  private const double Feet = 3.28084;
  private const double FeetPerMinute = 196.8504;
  private const double Pounds = 2.204623;

  public static string Name(DcsState state, bool fromControllers, int columns)
  {
    var name = AircraftProfiles.ShortName(state.Aircraft ?? "", state.Seat).ToUpperInvariant();
    if (!fromControllers) return Fit(name, columns);
    return $"{Fit(name, columns - 2)} *";
  }

  public static string Line(string key, DcsState state, UnitSystem units, int columns)
  {
    var (label, value) = key.Trim().ToLowerInvariant() switch
    {
      "ias" => ("IAS", Speed(state.Value("ias"), units)),
      "tas" => ("TAS", Speed(state.Value("tas"), units)),
      "gs" => ("GS", Speed(state.Value("gs"), units)),
      "mach" => ("M", Format(state.Value("mach"), "0.00")),
      "alt" => ("ALT", Altitude(state.Value("alt"), units)),
      "agl" => ("AGL", Altitude(state.Value("agl"), units)),
      "ralt" => ("RALT", Altitude(state.Value("ralt"), units)),
      "vs" => ("VS", VerticalSpeed(state.Value("vs"), units)),
      "hdg" => ("HDG", Heading(state.Value("hdg"))),
      "g" => ("G", Format(state.Value("g"), "+0.0;-0.0;+0.0")),
      "aoa" => ("AOA", Format(Degrees(state.Value("aoa")), "0.0")),
      "fuel" => ("FUEL", UfcPages.FuelAmount(state) ?? Fuel(state.Value("fuel"), units)),
      "rpm" => ("RPM", Rpm(state.Value("rpm1"), state.Value("rpm2"))),
      "gear" => ("GEAR", Gear(state.Value("gear"))),
      "flaps" => ("FLAP", Format(state.Value("flaps") * 100, "0") is { } flaps ? $"{flaps}%" : null),
      "time" => ("TIME", Clock(state.Value("clock"))),
      _ => (key.ToUpperInvariant(), null),
    };

    value ??= "--";
    var padding = columns - label.Length - value.Length;
    return padding >= 1 ? label + new string(' ', padding) + value : Fit($"{label} {value}", columns);
  }

  private static string? Speed(double? metersPerSecond, UnitSystem units) => metersPerSecond is { } v
    ? Integer(v * units.Speed switch { SpeedUnit.KilometersPerHour => KilometersPerHour, SpeedUnit.MilesPerHour => MilesPerHour, _ => Knots })
    : null;

  private static string? Altitude(double? meters, UnitSystem units) => meters is { } v ? Integer(units.Altitude == AltitudeUnit.Meters ? v : v * Feet) : null;

  private static string? VerticalSpeed(double? metersPerSecond, UnitSystem units)
  {
    if (metersPerSecond is not { } v) return null;
    return units.VerticalSpeed == VerticalSpeedUnit.MetersPerSecond ? Format(v, "+0.0;-0.0;0.0") : Format(Math.Round(v * FeetPerMinute / 10) * 10, "+0;-0;0");
  }

  private static string? Fuel(double? kilograms, UnitSystem units) => kilograms is { } v ? Integer(units.Fuel == FuelUnit.Kilograms ? v : v * Pounds) : null;

  private static string? Heading(double? radians)
  {
    if (Degrees(radians) is not { } degrees) return null;
    var rounded = (int)Math.Round(degrees) % 360;
    if (rounded < 0) rounded += 360;
    return $"{rounded:000}^";
  }

  private static string? Rpm(double? first, double? second)
  {
    if (first is not { } a) return null;
    if (second is { } b && b > 1) return $"{Integer(a)}/{Integer(b)}";
    return $"{Integer(a)}%";
  }

  private static string? Gear(double? position) => position switch
  {
    null => null,
    >= 0.99 => "DOWN",
    <= 0.01 => "UP",
    _ => "MOVE",
  };

  private static string? Clock(double? seconds)
  {
    if (seconds is not { } s) return null;
    var minutes = (int)(s / 60) % (24 * 60);
    if (minutes < 0) minutes += 24 * 60;
    return $"{minutes / 60:00}:{minutes % 60:00}";
  }

  private static double? Degrees(double? radians) => radians * 180 / Math.PI;

  private static string? Format(double? value, string format) => value?.ToString(format, CultureInfo.InvariantCulture);

  private static string Integer(double value) => ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture);

  private static string Fit(string text, int columns) => text.Length <= columns ? text : text[..Math.Max(0, columns)];
}
