using System.Globalization;
using System.Text;

namespace IcpInfo;

internal static class DeviceReport
{
  public static string Build(SettingsFile settingsFile)
  {
    var loaded = settingsFile.Load();
    var settings = loaded.Settings;
    var text = new StringBuilder();
    text.AppendLine(CultureInfo.InvariantCulture, $"ICP Info: connected controllers ({DateTimeOffset.Now:yyyy-MM-dd HH:mm})");
    text.AppendLine();
    text.AppendLine("How to use this list");
    text.AppendLine("  1. Copy a controller's line into the \"controllers\" list of IcpInfo.jsonc.");
    text.AppendLine("  2. In its \"axes\", write what each of its axes shows on the ICP, for example \"roll\": \"JOY_X\".");
    text.AppendLine("     A minus in front inverts the axis: \"throttle\": \"-JOY_X\".");
    text.AppendLine(CultureInfo.InvariantCulture, $"     What an axis can show: {string.Join(", ", AppSettings.Indicators)}.");
    text.AppendLine("     throttle2 to throttle4 are more engines; they share the throttle bar, left to right.");
    text.AppendLine("  3. To find which axis a control is, hold it at one end and choose Show controllers again:");
    text.AppendLine("     its value under \"Axes now\" goes to 0% or 100%.");

    using var controllers = new Controllers();
    var attached = controllers.Attached().OrderBy(a => a.Info.Name, StringComparer.OrdinalIgnoreCase).ToList();
    var matches = settings is null ? [] : ControllerMatcher.Match(settings.Controllers, [.. attached.Select(a => a.Info)]);
    var opened = attached.Select(a => (a.Info, Controller: controllers.Open(a.Instance, out var error), Error: error)).ToList();
    Thread.Sleep(500);

    foreach (var (info, controller, error) in opened)
    {
      text.AppendLine();
      var configured = matches.Where(m => m.Value.Device.Guid == info.Guid).Select(m => settings!.Controllers[m.Key]).FirstOrDefault();
      text.AppendLine(CultureInfo.InvariantCulture, $"{info.Name}{(configured is not null ? "   (in your settings)" : "")}");
      text.AppendLine(CultureInfo.InvariantCulture, $"  {{ \"name\": \"{info.Name}\", \"guid\": \"{ControllerMatcher.FormatGuid(info.Guid)}\", \"usb\": \"{info.Usb?.ToString() ?? ""}\", \"axes\": {Axes(configured)} }},");
      if (controller is null)
      {
        text.AppendLine(CultureInfo.InvariantCulture, $"  Cannot be read: {error}");
        continue;
      }

      controller.Poll();
      var axes = controller.AxisNames.Select(a => $"{a} {controller.Read(a) * 100:0}%").ToList();
      text.AppendLine(CultureInfo.InvariantCulture, $"  Axes now: {(axes.Count > 0 ? string.Join("  ", axes) : "none")}");
      controller.Dispose();
    }

    text.AppendLine();
    text.AppendLine("Your settings");
    if (!File.Exists(settingsFile.Path))
    {
      text.AppendLine("  No IcpInfo.jsonc yet: ICP Info creates it the first time it starts.");
    }
    else if (settings is null)
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"  IcpInfo.jsonc has an error{(loaded.Line is { } line ? $" on line {line}" : "")}: {loaded.Error}");
    }
    else if (settings.Controllers.Count == 0)
    {
      text.AppendLine("  No controllers yet.");
    }
    else
    {
      for (var i = 0; i < settings.Controllers.Count; i++)
      {
        var label = settings.Controllers[i].Label(i);
        if (!matches.TryGetValue(i, out var match)) text.AppendLine(CultureInfo.InvariantCulture, $"  {label}: NOT CONNECTED");
        else if (match.ByUsb) text.AppendLine(CultureInfo.InvariantCulture, $"  {label}: its guid is not connected, so the controller with the same USB id is used. Put its new guid in the settings: \"{ControllerMatcher.FormatGuid(match.Device.Guid)}\"");
        else text.AppendLine(CultureInfo.InvariantCulture, $"  {label}: connected");
      }
    }

    text.AppendLine();
    var usb = (settings ?? new AppSettings()).Icp;
    var icp = HidCollections.Find(usb.VendorId, usb.ProductId);
    if (icp.Any(c => c.OutputReportLength == IcpProtocol.ReportLength))
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"ICP: connected (USB {usb})");
    }
    else
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"ICP: NOT CONNECTED (USB {usb})");
      text.AppendLine("  If your ICP is in the list above with another USB id, write that id in \"icpUsb\" in IcpInfo.jsonc.");
    }

    var ufcUsb = (settings ?? new AppSettings()).Ufc;
    var ufc = HidCollections.Find(ufcUsb.VendorId, ufcUsb.ProductId);
    if (ufc.Any(c => c.OutputReportLength == UfcProtocol.ReportLength))
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"UFC: connected (USB {ufcUsb})");
    }
    else
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"UFC: not connected (USB {ufcUsb}), it is optional");
      text.AppendLine("  If your UFC is in the list above with another USB id, write that id in \"ufcUsb\" in IcpInfo.jsonc.");
    }

    var pto2Usb = (settings ?? new AppSettings()).Pto2;
    var pto = HidCollections.Find(pto2Usb.VendorId, pto2Usb.ProductId);
    if (pto.Any(c => c.OutputReportLength == PtoProtocol.ReportLength))
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"PTO2: connected (USB {pto2Usb})");
    }
    else
    {
      text.AppendLine(CultureInfo.InvariantCulture, $"PTO2: not connected (USB {pto2Usb}), it is optional");
      text.AppendLine("  If your PTO2 is in the list above with another USB id, write that id in \"pto2Usb\" in IcpInfo.jsonc.");
    }
    return text.ToString();
  }

  private static string Axes(ControllerSettings? configured)
  {
    if (configured is null || configured.Axes.Count == 0) return "{ }";
    return $"{{ {string.Join(", ", configured.Axes.Select(a => $"\"{a.Key}\": \"{a.Value}\""))} }}";
  }
}
