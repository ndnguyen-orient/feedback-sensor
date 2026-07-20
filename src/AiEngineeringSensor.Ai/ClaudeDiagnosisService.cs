using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AiEngineeringSensor.Core.Diagnosis;
using AiEngineeringSensor.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiEngineeringSensor.Ai;

/// <summary>
/// Calls the Anthropic Messages API to turn a failed-build Observation into a
/// short, PR-comment-ready diagnosis. Registered as a typed HttpClient in
/// Program.cs, with BaseAddress set to https://api.anthropic.com/.
/// </summary>
public class ClaudeDiagnosisService : IAiDiagnosisService
{
    private const string SystemPrompt =
        "You are an AI engineering assistant reviewing a failed CI build for a " +
        "software team. Given the pull request context and test results, explain " +
        "the most likely root cause and suggest one concrete next step. Write like " +
        "a senior engineer leaving a short PR comment: 2-4 sentences or a short " +
        "bullet list, no preamble, no restating the raw log. If the cause isn't " +
        "clear from the information given, say what additional info would help " +
        "instead of guessing.";

    private readonly HttpClient _httpClient;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeDiagnosisService> _logger;

    public ClaudeDiagnosisService(
        HttpClient httpClient,
        IOptions<ClaudeOptions> options,
        ILogger<ClaudeDiagnosisService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string?> DiagnoseAsync(Observation observation, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogWarning(
                "Claude:ApiKey is not configured - skipping AI diagnosis for {Repository}@{Sha}",
                observation.Repository, observation.HeadSha);
            return null;
        }

        var requestBody = new
        {
            model = _options.Model,
            max_tokens = _options.MaxTokens,
            system = SystemPrompt,
            messages = new[]
            {
                new { role = "user", content = BuildUserPrompt(observation) }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = JsonContent.Create(requestBody)
        };
        request.Headers.Add("x-api-key", _options.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            // Same graceful-degradation pattern as the GitHub Actions connector:
            // a diagnosis failure shouldn't take down the whole pipeline.
            _logger.LogWarning(
                ex, "Claude API call failed for {Repository}@{Sha}",
                observation.Repository, observation.HeadSha);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ExtractText(json);
    }

    private static string BuildUserPrompt(Observation observation)
    {
        var sb = new StringBuilder();
        sb.AppendLine("A CI build just finished for this pull request:");
        sb.AppendLine();
        sb.AppendLine($"Repository: {observation.Repository}");

        if (observation.PullRequestNumber > 0)
        {
            sb.AppendLine($"Pull Request: #{observation.PullRequestNumber} \"{observation.PullRequestTitle}\"");
            sb.AppendLine($"URL: {observation.PullRequestUrl}");
        }

        sb.AppendLine($"Branch: {observation.HeadBranch} -> {observation.BaseBranch}");
        sb.AppendLine($"Build conclusion: {observation.BuildStatus}");
        sb.AppendLine($"Test summary: {observation.TestSummary}");

        if (!string.IsNullOrWhiteSpace(observation.RepeatedFailuresNote))
        {
            sb.AppendLine();
            sb.AppendLine(observation.RepeatedFailuresNote);
        }

        return sb.ToString();
    }

    private static string? ExtractText(string responseJson)
    {
        using var document = JsonDocument.Parse(responseJson);

        if (!document.RootElement.TryGetProperty("content", out var contentArray))
        {
            return null;
        }

        var sb = new StringBuilder();
        foreach (var block in contentArray.EnumerateArray())
        {
            if (block.TryGetProperty("type", out var typeProperty)
                && typeProperty.GetString() == "text"
                && block.TryGetProperty("text", out var textProperty))
            {
                sb.Append(textProperty.GetString());
            }
        }

        var text = sb.ToString().Trim();
        return text.Length > 0 ? text : null;
    }
}
