using System.Security.Cryptography;
using System.Text;
using AiEngineeringSensor.GitHub.Security;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AiEngineeringSensor.Tests.Security;

public class GitHubWebhookValidatorTests
{
    private const string Secret = "test-secret";

    [Fact]
    public void IsValid_ReturnsTrue_ForCorrectlySignedPayload()
    {
        var validator = CreateValidator();
        var payload = "{\"hello\":\"world\"}";
        var signature = ComputeSignature(payload, Secret);

        Assert.True(validator.IsValid(payload, signature));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenSignatureDoesNotMatch()
    {
        var validator = CreateValidator();
        var payload = "{\"hello\":\"world\"}";
        var wrongSignature = ComputeSignature(payload, "a-different-secret");

        Assert.False(validator.IsValid(payload, wrongSignature));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenSignatureHeaderMissing()
    {
        var validator = CreateValidator();

        Assert.False(validator.IsValid("{}", signatureHeader: null));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenSignatureHeaderMissingShaPrefix()
    {
        var validator = CreateValidator();

        Assert.False(validator.IsValid("{}", "not-a-real-signature"));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenPayloadWasTampered()
    {
        var validator = CreateValidator();
        var signature = ComputeSignature("{\"original\":true}", Secret);

        Assert.False(validator.IsValid("{\"tampered\":true}", signature));
    }

    private static GitHubWebhookValidator CreateValidator()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GitHub:WebhookSecret"] = Secret
            })
            .Build();

        return new GitHubWebhookValidator(configuration);
    }

    private static string ComputeSignature(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();
    }
}
