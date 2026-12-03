namespace IcpInfo.Tests;

public class DcsExportTests
{
  [Fact]
  public void LineIsAddedOnceKeepingTheFile()
  {
    const string original = "local wwtlfs=require('lfs')\r\ndofile(wwtlfs.writedir()..'Scripts/wwt/wwtExport.lua')\r\n";

    var once = DcsExport.AddLine(original);
    var twice = DcsExport.AddLine(once);

    Assert.StartsWith(original, once);
    Assert.EndsWith(DcsExport.ExportLine + "\r\n", once);
    Assert.Equal(once, twice);
    Assert.True(DcsExport.HasLine(once));
  }

  [Fact]
  public void LineGoesOnItsOwnLine()
  {
    Assert.Equal("require('telemffb')\n" + DcsExport.ExportLine + "\n", DcsExport.AddLine("require('telemffb')"));
    Assert.Equal(DcsExport.ExportLine + "\n", DcsExport.AddLine(""));
  }

  [Fact]
  public void ScriptTalksToTheAppPorts()
  {
    var script = DcsExport.Script();

    Assert.Contains($"APP_PORT = {DcsLink.AppPort}", script);
    Assert.Contains($"COMMAND_PORT = {DcsLink.ExportPort}", script);
    Assert.Contains(DcsState.Header, script);
    Assert.Contains("upstreamAfterNextFrame", script);
  }

  [Fact]
  public void ModeIsReplacedInPlace()
  {
    const string text = "// comment\n{\n  // \"mode\": \"auto\" is the default\n  \"mode\": \"auto\",\n  \"refreshRate\": 20\n}\n";

    var changed = SettingsFile.WithMode(text, "telemetry");

    Assert.Equal(text.Replace("\"mode\": \"auto\",", "\"mode\": \"telemetry\","), changed);
  }

  [Fact]
  public void ModeIsAddedWhenMissing()
  {
    var changed = SettingsFile.WithMode("{\n  \"refreshRate\": 20\n}\n", "controllers");

    Assert.Equal("{\n  \"mode\": \"controllers\",\n  \"refreshRate\": 20\n}\n", changed);
    Assert.Equal("controllers", SettingsFile.Parse(changed).Settings!.Mode);
  }
}
