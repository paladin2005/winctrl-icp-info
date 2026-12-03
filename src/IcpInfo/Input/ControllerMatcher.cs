namespace IcpInfo;

internal sealed record AttachedController(Guid Guid, UsbId? Usb, string Name);

internal sealed record ControllerMatch(AttachedController Device, bool ByUsb);

internal static class ControllerMatcher
{
  public static Dictionary<int, ControllerMatch> Match(IReadOnlyList<ControllerSettings> wanted, IReadOnlyList<AttachedController> attached)
  {
    var result = new Dictionary<int, ControllerMatch>();
    for (var i = 0; i < wanted.Count; i++)
    {
      if (wanted[i].ParsedGuid is { } guid && attached.FirstOrDefault(a => a.Guid == guid) is { } exact) result[i] = new ControllerMatch(exact, false);
    }

    var taken = result.Values.Select(m => m.Device.Guid).ToHashSet();
    var unmatched = Enumerable.Range(0, wanted.Count).Where(i => !result.ContainsKey(i) && wanted[i].ParsedUsb is not null).ToList();
    foreach (var i in unmatched)
    {
      var usb = wanted[i].ParsedUsb;
      if (unmatched.Count(u => wanted[u].ParsedUsb == usb) != 1) continue;
      var candidates = attached.Where(a => a.Usb == usb && !taken.Contains(a.Guid)).ToList();
      if (candidates.Count != 1) continue;
      result[i] = new ControllerMatch(candidates[0], true);
      taken.Add(candidates[0].Guid);
    }

    return result;
  }

  public static string FormatGuid(Guid guid) => guid.ToString("D").ToUpperInvariant();
}
