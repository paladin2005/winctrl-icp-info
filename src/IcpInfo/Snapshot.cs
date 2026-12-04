using System.Text;

namespace IcpInfo;

internal static class Snapshot
{
  private static readonly ControlValues NoControls = new(null, null, null, [null], null, null, null, false);

  public static void Write(AppSettings settings, string path)
  {
    using var controllers = new Controllers();
    controllers.Resolve(settings.Controllers);
    Thread.Sleep(500);
    controllers.Poll();
    var values = new ControlSources(settings).Read(controllers);

    var frame = new FrameBuffer();
    new ControlsLayout(settings, DedFont.Load()).Draw(frame, values, ControlsLayout.ControllerLines(values));
    WritePbm(frame, path);
  }

  public static void WriteSamples(string folder)
  {
    Directory.CreateDirectory(folder);
    var font = DedFont.Load();
    var settings = new AppSettings { ThrottleDetents = [75] };
    var layout = new ControlsLayout(settings, font);

    var controllers = new ControlValues(0.62, 0.36, 0.44, [0.71, 0.66], 0.35, 0, 0.48, true);
    Sample(folder, "controllers", frame => layout.Draw(frame, controllers, ControlsLayout.ControllerLines(controllers)));

    Telemetry(folder, "dcs-fa18c", layout, settings, NoControls,
      "aircraft FA-18C_hornet", "ias 128.6", "alt 4572", "hdg 1.2217", "g 1.0", "rpm1 85", "rpm2 85",
      "args 74:0.20 71:-0.15 500:0.05 104:0.64 105:0.64 501:0 502:0 240:0",
      "params BASE_SENSOR_FFB_STICK_NEUTRAL_X:0 BASE_SENSOR_FFB_STICK_NEUTRAL_Y:0.10 BASE_SENSOR_FFB_PEDALS_NEUTRAL:0");
    Telemetry(folder, "dcs-ah64d", layout, settings, NoControls,
      "aircraft AH-64D_BLK_II", "seat 0", "ias 4.1", "alt 31", "hdg 3.1416", "g 1.0",
      "args 471:-0.08 470:0.12 476:0.15 398:1 399:1 474:0.55 480:0.40 481:0 634:1",
      "params BASE_SENSOR_FFB_STICK_NEUTRAL_X:0.10 BASE_SENSOR_FFB_STICK_NEUTRAL_Y:0.15 BASE_SENSOR_FFB_PEDALS_NEUTRAL:0.20");
    Telemetry(folder, "dcs-f4e", layout, settings, NoControls with { Roll = 0.80, Pitch = 0.20 },
      "aircraft F-4E-45MC", "seat 0", "ias 180", "alt 7620", "hdg 4.7124", "g 3.5", "rpm1 100", "rpm2 100",
      "args 1:0.45 2:-0.55 54:0.10 752:0.60 753:0.60 6:0 7:0");
    Telemetry(folder, "dcs-bf109k4", layout, settings, NoControls,
      "aircraft Bf-109K-4", "ias 111", "alt 1500", "hdg 0.5236", "g 1.2",
      "params BASE_SENSOR_STICK_ROLL_NORMED:0.10 BASE_SENSOR_STICK_PITCH_NORMED:-0.20 BASE_SENSOR_RUDDER_NORMED:0.05 BASE_SENSOR_LEFT_THROTTLE_POS:0.90",
      "args 162:0.20");

    Ded(folder, "f16-ded-cni", font,
      [" UHF  305.00  STPT a  1", "", " VHF  127.00   11:45:00", "", " M   4   1337      T  1X"],
      ["0111"]);
    Ded(folder, "f16-ded-com1", font,
      ["     UHF     BOTH", "  305.00", "             *305.00*", "  PRE   1 a      TOD", "     305.00       NB"],
      ["", "", "000000000000010000001"]);
    Ded(folder, "f16-ded-list", font,
      ["          LIST        1a", "1DEST 2BNGO 3VIP  RINTG", "4NAV  5MAN  6INS  EDLNK", "7CMDS 8MODE 9VRP  0MISC", ""],
      ["", "1000001000001000001", "1000001000001000001", "1000001000001000001"]);
    Ded(folder, "f16-ded-crus", font,
      ["       CRUS *TOS*     1a", "       TIME  11:45:32", "    DES TOS  11:47:39", "     #1 ETA  12:01:47", "    REQ G/S   537KTS"],
      ["00000000000010001"]);

    Sample(folder, "message-no-axes", frame => TextScreen.Draw(frame, font, Indicator.NoAxesScreen));
    var plain = new ControlsLayout(new AppSettings(), font);
    Sample(folder, "message-waiting-for-dcs", frame => plain.Draw(frame, NoControls, Indicator.WaitingWithoutAxesLines));
    var error = SettingsFile.Parse("{\n  \"mode\": \"auto\",\n  \"refreshrat\": 20\n}\n");
    Sample(folder, "message-settings-error", frame => TextScreen.Draw(frame, font, Indicator.SettingsErrorScreen(error)));
  }

  private static void Telemetry(string folder, string name, ControlsLayout layout, AppSettings settings, ControlValues raw, params string[] lines)
  {
    var dcs = DcsState.Parse(string.Join('\n', [DcsState.Header, .. lines]))!;
    var twin = DcsControls.ShowsTwinEngines(dcs);
    var values = DcsControls.Read(dcs, raw, twin);
    var columns = ControlsLayout.TextColumns(values);
    var units = UnitSystem.For(settings.Telemetry.Units, dcs.Aircraft);
    string[] text = [TelemetryText.Name(dcs, !DcsControls.UsesCockpit(dcs, twin), columns), .. settings.Telemetry.Lines.Select(k => TelemetryText.Line(k, dcs, units, columns))];
    Sample(folder, name, frame => layout.Draw(frame, values, text));
  }

  private static void Ded(string folder, string name, DedFont font, string[] rows, string[] inverse)
  {
    var ded = new DedText(
      [.. Enumerable.Range(0, DedText.RowCount).Select(i => (i < rows.Length ? rows[i] : "").PadRight(DedText.Columns))],
      [.. Enumerable.Range(0, DedText.RowCount).Select(i => (i < inverse.Length ? inverse[i] : "").PadRight(DedText.Columns, '0'))]);
    Sample(folder, name, frame => DedScreen.Draw(frame, font, ded));
  }

  private static void Sample(string folder, string name, Action<FrameBuffer> draw)
  {
    var frame = new FrameBuffer();
    draw(frame);
    WritePbm(frame, Path.Combine(folder, $"{name}.pbm"));
  }

  public static void WritePbm(FrameBuffer frame, string path)
  {
    using var file = File.Create(path);
    file.Write(Encoding.ASCII.GetBytes($"P4\n{FrameBuffer.Width} {FrameBuffer.Height}\n"));
    var row = new byte[IcpProtocol.RowBytes];
    for (var y = 0; y < FrameBuffer.Height; y++)
    {
      Array.Clear(row);
      for (var x = 0; x < FrameBuffer.Width; x++)
      {
        if (frame.Get(x, y)) row[x >> 3] |= (byte)(0x80 >> (x & 7));
      }

      file.Write(row);
    }
  }
}
