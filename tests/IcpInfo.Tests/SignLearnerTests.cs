using System.Globalization;

namespace IcpInfo.Tests;

public class SignLearnerTests
{
  [Fact]
  public void GenericParamsThatMoveOppositeToTheControllerAreReversed()
  {
    var learner = new SignLearner();
    DcsState? state = null;
    double physical = 0;
    for (var i = 0; i <= 60; i++)
    {
      physical = i % 20 / 19.0;
      var normed = (-(physical * 2 - 1)).ToString("0.0000", CultureInfo.InvariantCulture);
      state = DcsState.Parse($"icpinfo 1\naircraft FW-190A8\nparams BASE_SENSOR_STICK_ROLL_NORMED:{normed} BASE_SENSOR_STICK_PITCH_NORMED:0.0000")!;
      learner.Observe("FW-190A8 seat 0", DcsControls.Profile(state, false), state, role => role == "roll" ? physical : null);
    }

    var values = DcsControls.Read(state!, new ControlValues(null, null, null, [null], null, null, null, false), reversed: learner.Flipped);

    Assert.Contains("roll", learner.Flipped);
    Assert.DoesNotContain("pitch", learner.Flipped);
    Assert.Equal(physical, values.Roll!.Value, 3);
  }

  [Fact]
  public void AircraftWithTheirOwnTableAreNeverReversed()
  {
    var learner = new SignLearner();
    for (var i = 0; i <= 60; i++)
    {
      var physical = i % 20 / 19.0;
      var arg = (-(physical * 2 - 1)).ToString("0.0000", CultureInfo.InvariantCulture);
      var state = DcsState.Parse($"icpinfo 1\naircraft FA-18C_hornet\nargs 74:{arg}")!;
      learner.Observe("FA-18C_hornet seat 0", DcsControls.Profile(state, false), state, role => role == "roll" ? physical : null);
    }

    Assert.Empty(learner.Flipped);
  }

  [Fact]
  public void ANewFlightStartsOver()
  {
    var learner = new SignLearner();
    for (var i = 0; i <= 60; i++)
    {
      var physical = i % 20 / 19.0;
      var normed = (-(physical * 2 - 1)).ToString("0.0000", CultureInfo.InvariantCulture);
      var state = DcsState.Parse($"icpinfo 1\naircraft FW-190A8\nparams BASE_SENSOR_STICK_ROLL_NORMED:{normed}")!;
      learner.Observe("FW-190A8 seat 0", DcsControls.Profile(state, false), state, role => role == "roll" ? physical : null);
    }

    var next = DcsState.Parse("icpinfo 1\naircraft P-47D-30\nargs 51:0.0000")!;
    learner.Observe("P-47D-30 seat 0", DcsControls.Profile(next, false), next, _ => null);

    Assert.Empty(learner.Flipped);
  }

  [Fact]
  public void LearnedSignsAreRememberedForTheNextFlight()
  {
    var store = Path.Combine(Path.GetTempPath(), $"icpinfo-learned-{Guid.NewGuid():N}.json");
    try
    {
      var first = new SignLearner(store);
      for (var i = 0; i <= 60; i++)
      {
        var physical = i % 20 / 19.0;
        var normed = (-(physical * 2 - 1)).ToString("0.0000", CultureInfo.InvariantCulture);
        var state = DcsState.Parse($"icpinfo 1\naircraft FW-190D9\nparams BASE_SENSOR_STICK_ROLL_NORMED:{normed}")!;
        first.Observe("FW-190D9 seat 0", DcsControls.Profile(state, false), state, role => role == "roll" ? physical : null);
      }

      var next = new SignLearner(store);
      var start = DcsState.Parse("icpinfo 1\naircraft FW-190D9\nparams BASE_SENSOR_STICK_ROLL_NORMED:0.0000")!;
      next.Observe("FW-190D9 seat 0", DcsControls.Profile(start, false), start, _ => null);

      Assert.Contains("roll", next.Flipped);
      Assert.Contains("FW-190D9", File.ReadAllText(store));
    }
    finally
    {
      File.Delete(store);
    }
  }
}
