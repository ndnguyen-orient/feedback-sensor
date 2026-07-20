using AiEngineeringSensor.Core.Models;
using Xunit;

namespace AiEngineeringSensor.Tests.Models;

public class ObservationTests
{
    [Fact]
    public void GetFailedTestNames_ReturnsEmpty_WhenRawIsNull()
    {
        var observation = new Observation();

        Assert.Empty(observation.GetFailedTestNames());
    }

    [Fact]
    public void GetFailedTestNames_ReturnsEmpty_WhenRawIsBlank()
    {
        var observation = new Observation { FailedTestNamesRaw = "   " };

        Assert.Empty(observation.GetFailedTestNames());
    }

    [Fact]
    public void GetFailedTestNames_SplitsAndTrimsCommaSeparatedNames()
    {
        var observation = new Observation
        {
            FailedTestNamesRaw = "TestA, TestB ,TestC"
        };

        var names = observation.GetFailedTestNames();

        Assert.Equal(new[] { "TestA", "TestB", "TestC" }, names);
    }
}
