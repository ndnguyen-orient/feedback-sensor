using AiEngineeringSensor.GitHub.Parsing;

// Lets you sanity-check DotnetTestLogParser against a real (or fixture) log
// file offline, before ever wiring up a live GitHub Actions run.
//
// Usage: dotnet run --project src/AiEngineeringSensor.ParserSandbox -- <path-to-log-file>
// Defaults to tools/sample-dotnet-test-log.txt if no path is given.

var path = args.Length > 0
    ? args[0]
    : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "tools", "sample-dotnet-test-log.txt");

path = Path.GetFullPath(path);

if (!File.Exists(path))
{
    Console.WriteLine($"Log file not found: {path}");
    Console.WriteLine("Pass a path explicitly: dotnet run -- <path-to-log-file>");
    return 1;
}

var logText = File.ReadAllText(path);
var result = DotnetTestLogParser.Parse(logText);

Console.WriteLine($"Parsed: {path}");
Console.WriteLine($"  Passed:  {result.PassedCount}");
Console.WriteLine($"  Failed:  {result.FailedCount}");
Console.WriteLine($"  Skipped: {result.SkippedCount}");
Console.WriteLine($"  Failing tests:");

foreach (var failure in result.FailedTests)
{
    Console.WriteLine($"    - {failure.TestName}");
}

if (result.FailedTests.Count == 0)
{
    Console.WriteLine("    (none)");
}

return 0;
