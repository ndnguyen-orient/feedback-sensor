using AiEngineeringSensor.Core.Analysis;
using AiEngineeringSensor.Core.Models;
using Xunit;

namespace AiEngineeringSensor.Tests.Analysis;

public class RepeatedFailureAnalyzerTests
{
    [Fact]
    public void Aggregate_ReturnsEmpty_WhenNoFailuresRepeat()
    {
        var observations = new List<Observation>
        {
            MakeFailure("TestA", DateTime.UtcNow.AddDays(-1)),
            MakeFailure("TestB", DateTime.UtcNow)
        };

        var result = RepeatedFailureAnalyzer.Aggregate(observations);

        Assert.Empty(result);
    }

    [Fact]
    public void Aggregate_ReturnsRepeatedTest_WhenItFailsMultipleTimes()
    {
        var observations = new List<Observation>
        {
            MakeFailure("TestA", DateTime.UtcNow.AddDays(-2)),
            MakeFailure("TestA", DateTime.UtcNow.AddDays(-1)),
            MakeFailure("TestB", DateTime.UtcNow)
        };

        var result = RepeatedFailureAnalyzer.Aggregate(observations);

        var repeat = Assert.Single(result);
        Assert.Equal("TestA", repeat.TestName);
        Assert.Equal(2, repeat.OccurrenceCount);
    }

    [Fact]
    public void Aggregate_UsesMostRecentReceivedAtUtc_AsLastSeen()
    {
        var earlier = DateTime.UtcNow.AddDays(-3);
        var later = DateTime.UtcNow.AddDays(-1);

        var observations = new List<Observation>
        {
            MakeFailure("TestA", earlier),
            MakeFailure("TestA", later)
        };

        var result = RepeatedFailureAnalyzer.Aggregate(observations);

        Assert.Equal(later, Assert.Single(result).LastSeenUtc);
    }

    [Fact]
    public void Aggregate_IsCaseInsensitive_ForTestNames()
    {
        var observations = new List<Observation>
        {
            MakeFailure("OrderServiceTests.Foo", DateTime.UtcNow.AddDays(-1)),
            MakeFailure("orderservicetests.foo", DateTime.UtcNow)
        };

        var result = RepeatedFailureAnalyzer.Aggregate(observations);

        Assert.Equal(2, Assert.Single(result).OccurrenceCount);
    }

    [Fact]
    public void Aggregate_RespectsMinOccurrencesThreshold()
    {
        var observations = new List<Observation>
        {
            MakeFailure("TestA", DateTime.UtcNow.AddDays(-2)),
            MakeFailure("TestA", DateTime.UtcNow.AddDays(-1)),
            MakeFailure("TestA", DateTime.UtcNow)
        };

        var result = RepeatedFailureAnalyzer.Aggregate(observations, minOccurrences: 5);

        Assert.Empty(result);
    }

    private static Observation MakeFailure(string failedTestName, DateTime receivedAtUtc) =>
        new()
        {
            Repository = "dao/example-repo",
            BuildStatus = "failure",
            FailedTestNamesRaw = failedTestName,
            ReceivedAtUtc = receivedAtUtc
        };
}
