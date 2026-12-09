using System.Text.RegularExpressions;

namespace IcpInfo;

internal sealed record MapSymbol(string Name, (double X, double Y)[] Half, bool Rotor);

internal static partial class MapSymbols
{
  public static readonly MapSymbol Fighter = new("fighter",
    [(0, -1.3), (0.09, -0.85), (0.13, -0.35), (0.3, -0.1), (0.82, 0.55), (0.82, 0.7), (0.24, 0.55), (0.2, 0.8), (0.5, 1.08), (0.5, 1.2), (0.12, 1.05), (0, 1.12)], false);

  public static readonly MapSymbol ColdWar = new("coldWar",
    [(0, -1.18), (0.12, -1.12), (0.16, -0.95), (0.17, -0.3), (0.98, 0.42), (0.98, 0.62), (0.17, 0.2), (0.13, 0.78), (0.46, 1.06), (0.46, 1.2), (0.1, 1.04), (0, 1.1)], false);

  public static readonly MapSymbol Warbird = new("warbird",
    [(0, -1.12), (0.1, -1.08), (0.15, -0.9), (0.16, -0.52), (1.08, -0.4), (1.14, -0.3), (1.08, -0.16), (0.16, 0.0), (0.08, 0.72), (0.4, 0.78), (0.44, 0.9), (0.4, 1.0), (0.06, 1.04), (0, 1.14)], false);

  public static readonly MapSymbol Hog = new("a10",
    [(0, -1.28), (0.09, -1.0), (0.13, -0.3), (1.16, -0.24), (1.2, -0.1), (1.16, 0.04), (0.13, 0.1), (0.13, 0.28), (0.32, 0.28), (0.34, 0.5), (0.32, 0.74), (0.13, 0.74), (0.12, 0.88), (0.56, 0.9), (0.56, 1.12), (0, 1.1)], false);

  public static readonly MapSymbol Helicopter = new("helicopter",
    [(0, -0.95), (0.16, -0.85), (0.25, -0.55), (0.25, -0.05), (0.17, 0.2), (0.06, 0.34), (0.05, 1.12), (0.27, 1.12), (0.27, 1.24), (0, 1.3)], true);

  private static readonly (string Prefix, string Icon)[] Icons =
  [
    ("A-10A", "A-10A_Thunderbolt_II"), ("A-10C", "A-10C_II_Thunderbolt_II"), ("A-4E", "A-4E_Skyhawk"), ("AH-64", "AH-64D_Apache"),
    ("AJS37", "AJS-37_Viggen"), ("AV8B", "AV-8B_Harrier_II"), ("Bf-109", "Bf-109K-4_Kurfurst"), ("C-101", "C-101_Aviojet"),
    ("CH-47", "CH-47F_Chinook"), ("Christen", "Christen_Eagle_II"), ("F-100", "F-100D_Super_Sabre"), ("F-14", "F-14_Tomcat"),
    ("F-15C", "F-15C_Eagle"), ("F-15E", "F-15E_Strike_Eagle"), ("F-16C", "F-16C_Viper"), ("F-4E", "F-4E_Phantom_II"),
    ("F4U", "F4U-1D_Corsair"), ("F-5E", "F-5E_Tiger_II"), ("F-86", "F-86F_Sabre"), ("FA-18", "FA-18C_Hornet"),
    ("FW-190A", "Fw-190A-8_Anton"), ("FW-190D", "Fw-190D-9_Dora"), ("I-16", "I-16_Ishak"), ("JF-17", "JF-17_Thunder"),
    ("Ka-50", "Ka-50_Black_Shark"), ("L-39", "L-39_Albatros"), ("La-7", "La-7"), ("M-2000", "M-2000C_Mirage"), ("MB-339", "MB-339"),
    ("Mi-24", "Mi-24P_Hind"), ("Mi-8", "Mi-8MTV2_Hip"), ("MiG-15", "MiG-15bis_Fagot"), ("MiG-19", "MiG-19P_Farmer"),
    ("MiG-21", "MiG-21bis_Fishbed"), ("MiG-29 Fulcrum", "MiG-29A_Fulcrum"), ("MiG-29", "MiG-29_Fulcrum_FC"), ("Mirage-F1", "Mirage_F1"),
    ("Mosquito", "Mosquito_FB_VI"), ("OH58", "OH-58D_Kiowa_Warrior"), ("OH-58", "OH-58D_Kiowa_Warrior"), ("P-47", "P-47D_Thunderbolt"),
    ("P-51", "P-51D_Mustang"), ("TF-51", "P-51D_Mustang"), ("SA342", "SA342_Gazelle"), ("Spitfire", "Spitfire_LF_Mk_IX"),
    ("Su-25", "Su-25_Frogfoot"), ("Su-27", "Su-27_Flanker"), ("J-11", "Su-27_Flanker"), ("Su-33", "Su-33_Flanker_D"),
    ("UH-1", "UH-1H_Huey"), ("Yak-52", "Yak-52"),
  ];

  public static string? IconFor(string aircraft)
  {
    foreach (var (prefix, icon) in Icons)
    {
      if (aircraft.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return icon;
    }

    return null;
  }

  public static MapSymbol For(string aircraft) =>
    Helicopters().IsMatch(aircraft) ? Helicopter
    : aircraft.StartsWith("A-10", StringComparison.OrdinalIgnoreCase) ? Hog
    : Warbirds().IsMatch(aircraft) ? Warbird
    : ColdWarJets().IsMatch(aircraft) ? ColdWar
    : Fighter;

  [GeneratedRegex("^(AH-64|CH-47|Ka-50|Mi-8|Mi-24|OH-?58|SA342|UH-1|UH-60)", RegexOptions.IgnoreCase)]
  private static partial Regex Helicopters();

  [GeneratedRegex("^(Bf-109|FW-190|P-47|P-51|TF-51|Spitfire|Mosquito|F4U|I-16|La-7|Yak-52|Christen)", RegexOptions.IgnoreCase)]
  private static partial Regex Warbirds();

  [GeneratedRegex("^(F-86|MiG-15|MiG-19|MiG-21|F-5E|F-4E|F-100|A-4E|AJS37|Mirage-F1|L-39|C-101|MB-339|Su-25)", RegexOptions.IgnoreCase)]
  private static partial Regex ColdWarJets();
}
