using System.Text.RegularExpressions;
using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.GitHub.Parsing;

/// <summary>
/// Best-effort parser for `dotnet test` console output as it appears in a raw
/// GitHub Actions job log. This is deliberately a heuristic, not a proper log
/// format - it's the fastest way to get useful signal for Day 2.
///
/// Known limitation: scraping console text is fragile against formatting
/// changes. A more robust V1 upgrade is to have CI emit a .trx or JUnit XML
/// file, upload it as a workflow artifact, and parse that structured format
/// instead - but that's another API round-trip (artifacts endpoint + zip
/// extraction) that isn't worth the complexity for the Day 2 MVP.
/// </summary>
public static class DotnetTestLogParser
{
    // GitHub Actions prefixes every log line with an ISO-8601 timestamp -
    // strip it so the patterns below don't have to account for it.
    private static readonly Regex TimestampPrefix = new(
        @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d+Z\s?",
        RegexOptions.Compiled | RegexOptions.Multiline);

    // Matches the dotnet test / VSTest summary line, e.g.:
    // "Failed!  - Failed:     2, Passed:    40, Skipped:     0, Total:    42, Duration: 4 s"
    // A multi-project solution prints one of these per test project, so we sum all matches.
    private static readonly Regex SummaryLine = new(
        @"(?:Passed|Failed)!\s*-\s*Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)",
        RegexOptions.Compiled);

    // Matches individual failing test lines, e.g.:
    // "  Failed OrderServiceTests.Should_Throw_When_Repository_Null [15 ms]"
    private static readonly Regex FailedTestLine = new(
        @"^\s*Failed\s+(?<name>[^\[\r\n]+?)\s*(\[.*\])?\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);

    public static TestParseResult Parse(string rawLogText)
    {
        var result = new TestParseResult();

        if (string.IsNullOrWhiteSpace(rawLogText))
        {
            return result;
        }

        var cleaned = TimestampPrefix.Replace(rawLogText, string.Empty);

        foreach (Match match in SummaryLine.Matches(cleaned))
        {
            result.FailedCount += int.Parse(match.Groups[1].Value);
            result.PassedCount += int.Parse(match.Groups[2].Value);
            result.SkippedCount += int.Parse(match.Groups[3].Value);
        }

        foreach (Match match in FailedTestLine.Matches(cleaned))
        {
            var name = match.Groups["name"].Value.Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                result.FailedTests.Add(new TestFailure { TestName = name });
            }
        }

        return result;
    }
}

public class TestParseResult
{
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<TestFailure> FailedTests { get; set; } = new();
}
