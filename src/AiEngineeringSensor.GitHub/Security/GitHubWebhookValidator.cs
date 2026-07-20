using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace AiEngineeringSensor.GitHub.Security;

/// <summary>
/// Verifies the X-Hub-Signature-256 header GitHub sends on every webhook delivery,
/// so we only ever act on payloads that actually came from GitHub with our secret.
/// Configure the secret via GitHub:WebhookSecret (appsettings or env var
/// GitHub__WebhookSecret) - must match the "Secret" field on the webhook in
/// your GitHub repo settings.
/// </summary>
public class GitHubWebhookValidator
{
    private readonly string _secret;

    public GitHubWebhookValidator(IConfiguration configuration)
    {
        _secret = configuration["GitHub:WebhookSecret"]
            ?? throw new InvalidOperationException(
                "GitHub:WebhookSecret is not configured. Set it in appsettings.Development.json " +
                "or as environment variable GitHub__WebhookSecret.");
    }

    public bool IsValid(string payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256="))
        {
            return false;
        }

        var expectedSignature = signatureHeader["sha256=".Length..];

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        var computedSignature = Convert.ToHexString(hash).ToLowerInvariant();

        var expectedBytes = Encoding.UTF8.GetBytes(expectedSignature);
        var computedBytes = Encoding.UTF8.GetBytes(computedSignature);

        // Constant-time comparison so we don't leak timing information about the secret.
        return expectedBytes.Length == computedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, computedBytes);
    }
}
