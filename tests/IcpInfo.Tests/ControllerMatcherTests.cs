namespace IcpInfo.Tests;

public class ControllerMatcherTests
{
  private static readonly UsbId RhinoUsb = new(0xFFFF, 0x2055);
  private static readonly UsbId PedalsUsb = new(0x4098, 0xBEF0);
  private static readonly Guid RhinoGuid = Guid.Parse("2C384580-DFC6-11F1-8001-444553540000");
  private static readonly Guid NewRhinoGuid = Guid.Parse("11111111-DFC6-11F1-8001-444553540000");

  [Fact]
  public void GuidWins()
  {
    var wanted = Wanted(("stick", RhinoGuid, RhinoUsb));
    var attached = new[] { new AttachedController(RhinoGuid, RhinoUsb, "VPforce Rhino FFB Joystick") };

    var match = ControllerMatcher.Match(wanted, attached)[0];

    Assert.Equal(RhinoGuid, match.Device.Guid);
    Assert.False(match.ByUsb);
  }

  [Fact]
  public void UsbIdRescuesAChangedGuid()
  {
    var wanted = Wanted(("stick", RhinoGuid, RhinoUsb));
    var attached = new[] { new AttachedController(NewRhinoGuid, RhinoUsb, "VPforce Rhino FFB Joystick") };

    var match = ControllerMatcher.Match(wanted, attached)[0];

    Assert.Equal(NewRhinoGuid, match.Device.Guid);
    Assert.True(match.ByUsb);
  }

  [Fact]
  public void TwoIdenticalControllersAreNeverGuessed()
  {
    var wanted = Wanted(("left", Guid.NewGuid(), PedalsUsb));
    var attached = new[] { new AttachedController(Guid.NewGuid(), PedalsUsb, "Pedals"), new AttachedController(Guid.NewGuid(), PedalsUsb, "Pedals") };

    Assert.Empty(ControllerMatcher.Match(wanted, attached));
  }

  [Fact]
  public void AControllerFoundByGuidIsNotTakenByAnother()
  {
    var first = Guid.NewGuid();
    var wanted = Wanted(("one", first, PedalsUsb), ("two", Guid.NewGuid(), PedalsUsb));
    var other = Guid.NewGuid();
    var attached = new[] { new AttachedController(first, PedalsUsb, "Pedals"), new AttachedController(other, PedalsUsb, "Pedals") };

    var matches = ControllerMatcher.Match(wanted, attached);

    Assert.Equal(first, matches[0].Device.Guid);
    Assert.Equal(other, matches[1].Device.Guid);
    Assert.True(matches[1].ByUsb);
  }

  [Fact]
  public void MissingControllerIsNotMatched()
  {
    var wanted = Wanted(("stick", RhinoGuid, RhinoUsb));
    var attached = new[] { new AttachedController(Guid.NewGuid(), PedalsUsb, "Pedals") };

    Assert.Empty(ControllerMatcher.Match(wanted, attached));
  }

  [Fact]
  public void GuidIsWrittenLikeDcs()
  {
    Assert.Equal("2C384580-DFC6-11F1-8001-444553540000", ControllerMatcher.FormatGuid(RhinoGuid));
  }

  private static List<ControllerSettings> Wanted(params (string Name, Guid Guid, UsbId Usb)[] items) =>
    [.. items.Select(i => new ControllerSettings { Name = i.Name, Guid = i.Guid.ToString(), Usb = i.Usb.ToString() })];
}
