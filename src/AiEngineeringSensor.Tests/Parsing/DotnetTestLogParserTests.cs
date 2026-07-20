using AiEngineeringSensor.GitHub.Parsing;
using Xunit;

namespace AiEngineeringSensor.Tests.Parsing;

public class DotnetTestLogParserTests
{
    // Mirrors tools/sample-dotnet-test-log.txt, inlined so this test doesn't
    // depend on a file path.
    private const string SampleLog =
        "2026-07-17T10:02:01.1010000Z Starting test execution, please wait...\n" +
        "2026-07-17T10:02:03.5551110Z   Failed OrderServiceTests.Should_Throw_When_Repository_Null [18 ms]\n" +
        "2026-07-17T10:02:03.5561110Z   Error Message:\n" +
        "2026-07-17T10:02:03.5571110Z    System.ArgumentNullException : Value cannot be null. (Parameter 'repository')\n" +
        "2026-07-17T10:02:03.9001110Z   Failed OrderServiceTests.Should_Return_NotFound_When_Order_Missing [22 ms]\n" +
        "2026-07-17T10:02:04.1201110Z Failed!  - Failed:     2, Passed:    40, Skipped:     0, Total:    42, Duration: 4 s - OrderService.Tests.dll (net8.0)\n";

    [Fact]
    public void Parse_ExtractsSummaryCounts()
    {
        var result = DotnetTestLogParser.Parse(SampleLog);

        Assert.Equal(40, result.PassedCount);
        Assert.Equal(2, result.FailedCount);
        Assert.Equal(0, result.SkippedCount);
    }

    [Fact]
    public void Parse_ExtractsFailingTestNames()
    {
        var result = DotnetTestLogParser.Parse(SampleLog);

        Assert.Equal(2, result.FailedTests.Count);
        Assert.Contains(result.FailedTests, t => t.TestName == "OrderServiceTests.Should_Throw_When_Repository_Null");
        Assert.Contains(result.FailedTests, t => t.TestName == "OrderServiceTests.Should_Return_NotFound_When_Order_Missing");
    }

    [Fact]
    public void Parse_SumsMultipleSummaryLines_AcrossTestProjects()
    {
        var log =
            "Passed!  - Failed:     0, Passed:    10, Skipped:     0, Total:    10, Duration: 1 s - A.Tests.dll\n" +
            "Failed!  - Failed:     1, Passed:     5, Skipped:     1, Total:     7, Duration: 1 s - B.Tests.dll\n";

        var result = DotnetTestLogParser.Parse(log);

        Assert.Equal(15, result.PassedCount);
        Assert.Equal(1, result.FailedCount);
        Assert.Equal(1, result.SkippedCount);
    }

    [Fact]
    public void Parse_ReturnsEmptyResult_ForEmptyInput()
    {
        var result = DotnetTestLogParser.Parse(string.Empty);

        Assert.Equal(0, result.PassedCount);
        Assert.Equal(0, result.FailedCount);
        Assert.Empty(result.FailedTests);
    }

    [Fact]
    public void Parse_DoesNotMisreadSummaryLine_AsAFailingTest()
    {
        var result = DotnetTestLogParser.Parse(SampleLog);

        Assert.DoesNotContain(result.FailedTests, t => t.TestName.Contains('!'));
    }
}
