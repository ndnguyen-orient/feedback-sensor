namespace AiEngineeringSensor.Ai;

/// <summary>
/// Bound from the "Claude" configuration section (appsettings.json, user-secrets,
/// or the Claude__ApiKey / Claude__Model / Claude__MaxTokens env vars).
/// </summary>
public class ClaudeOptions
{
    public const string SectionName = "Claude";

    public string ApiKey { get; set; } = string.Empty;

    // Current Sonnet-tier model as of this writing. Swap to a Haiku model here
    // if you want cheaper/faster diagnoses once you're calling this on every
    // build instead of just failures.
    public string Model { get; set; } = "claude-sonnet-5";

    public int MaxTokens { get; set; } = 1024;
}
