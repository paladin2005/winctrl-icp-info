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
    Assert.Equal("require('telemffb')\n" + DcsExport.ExportLine, DcsExport.AddLine("require('telemffb')"));
    Assert.Equal(DcsExport.ExportLine + "\n", DcsExport.AddLine(""));
  }

  [Theory]
  [InlineData("local wwtlfs=require('lfs')\r\ndofile(wwtlfs.writedir()..'Scripts/wwt/wwtExport.lua')\r\n")]
  [InlineData("dofile('a.lua')\ndofile('b.lua')\n")]
  [InlineData("dofile('a.lua')\r\ndofile('b.lua')")]
  [InlineData("dofile('a.lua')  \n\n\n   ")]
  [InlineData("")]
  [InlineData("ï»¿-- café été\r\ndofile('a.lua')\r\n")]
  public void RemovingGivesBackTheExactFile(string original)
  {
    var installed = DcsExport.AddLine(original);

    Assert.StartsWith(original, installed);
    Assert.Equal(original, DcsExport.RemoveLine(installed));
  }

  [Fact]
  public void LinesAddedAfterOursAreKept()
  {
    var installed = DcsExport.AddLine("dofile('a.lua')\r\n") + "dofile('simapppro.lua')\r\n";

    Assert.Equal("dofile('a.lua')\r\ndofile('simapppro.lua')\r\n", DcsExport.RemoveLine(installed));
  }

  [Fact]
  public void AChangedLineIsNotTouched()
  {
    var changed = "dofile('a.lua')\n  " + DcsExport.ExportLine + "\n";

    Assert.True(DcsExport.HasLine(changed));
    Assert.Null(DcsExport.RemoveLine(changed));
    Assert.Null(DcsExport.RemoveLine("dofile('a.lua')\n"));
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
