using AiEngineeringSensor.GitHub;
using Xunit;

namespace AiEngineeringSensor.Tests;

public class GitHubEventMapperTests
{
    private readonly GitHubEventMapper _mapper = new();

    [Theory]
    [InlineData("opened")]
    [InlineData("synchronize")]
    [InlineData("reopened")]
    public void MapPullRequestEvent_MapsRelevantActions(string action)
    {
        var payload = BuildPayload(action);

        var observation = _mapper.MapPullRequestEvent(payload);

        Assert.NotNull(observation);
        Assert.Equal("dao/example-repo", observation!.Repository);
        Assert.Equal(42, observation.PullRequestNumber);
        Assert.Equal("Refactor order repository interface", observation.PullRequestTitle);
        Assert.Equal("refactor/order-repo-interface", observation.HeadBranch);
        Assert.Equal("main", observation.BaseBranch);
        Assert.Equal("dao", observation.TriggeredBy);
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("labeled")]
    [InlineData("assigned")]
    public void MapPullRequestEvent_IgnoresIrrelevantActions(string action)
    {
        var payload = BuildPayload(action);

        var observation = _mapper.MapPullRequestEvent(payload);

        Assert.Null(observation);
    }

    private static string BuildPayload(string action) => $$"""
        {
          "action": "{{action}}",
          "number": 42,
          "pull_request": {
            "title": "Refactor order repository interface",
            "html_url": "https://github.com/dao/example-repo/pull/42",
            "head": { "ref": "refactor/order-repo-interface", "sha": "abc123" },
            "base": { "ref": "main" }
          },
          "repository": { "full_name": "dao/example-repo" },
          "sender": { "login": "dao" }
        }
        """;
}
