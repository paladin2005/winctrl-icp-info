namespace IcpInfo;

internal enum SpeedUnit { Knots, KilometersPerHour, MilesPerHour }

internal enum AltitudeUnit { Feet, Meters }

internal enum VerticalSpeedUnit { FeetPerMinute, MetersPerSecond }

internal enum FuelUnit { Pounds, Kilograms }

internal sealed record UnitSystem(SpeedUnit Speed, AltitudeUnit Altitude, VerticalSpeedUnit VerticalSpeed, FuelUnit Fuel)
{
  public static readonly UnitSystem Imperial = new(SpeedUnit.Knots, AltitudeUnit.Feet, VerticalSpeedUnit.FeetPerMinute, FuelUnit.Pounds);
  public static readonly UnitSystem Metric = new(SpeedUnit.KilometersPerHour, AltitudeUnit.Meters, VerticalSpeedUnit.MetersPerSecond, FuelUnit.Kilograms);
  public static readonly UnitSystem ImperialMph = Imperial with { Speed = SpeedUnit.MilesPerHour };

  public static UnitSystem For(UnitSettings settings, string? aircraft)
  {
    var auto = AircraftProfiles.NativeUnits(aircraft);
    return new UnitSystem(
      ParseSpeed(settings.Speed)?.Value ?? auto.Speed,
      ParseAltitude(settings.Altitude)?.Value ?? auto.Altitude,
      ParseVerticalSpeed(settings.VerticalSpeed)?.Value ?? auto.VerticalSpeed,
      ParseFuel(settings.Fuel)?.Value ?? auto.Fuel);
  }

  public static Choice<SpeedUnit>? ParseSpeed(string? text) => Normalize(text) switch
  {
    "auto" => new(null),
    "kt" => new(SpeedUnit.Knots),
    "kmh" => new(SpeedUnit.KilometersPerHour),
    "mph" => new(SpeedUnit.MilesPerHour),
    _ => null,
  };

  public static Choice<AltitudeUnit>? ParseAltitude(string? text) => Normalize(text) switch
  {
    "auto" => new(null),
    "ft" => new(AltitudeUnit.Feet),
    "m" => new(AltitudeUnit.Meters),
    _ => null,
  };

  public static Choice<VerticalSpeedUnit>? ParseVerticalSpeed(string? text) => Normalize(text) switch
  {
    "auto" => new(null),
    "fpm" => new(VerticalSpeedUnit.FeetPerMinute),
    "mps" => new(VerticalSpeedUnit.MetersPerSecond),
    _ => null,
  };

  public static Choice<FuelUnit>? ParseFuel(string? text) => Normalize(text) switch
  {
    "auto" => new(null),
    "lb" => new(FuelUnit.Pounds),
    "kg" => new(FuelUnit.Kilograms),
    _ => null,
  };

  private static string? Normalize(string? text) => text?.Trim().ToLowerInvariant();
}

internal sealed record Choice<T>(T? Value) where T : struct;
