using ZamanGames.Application.Hosting;
using Xunit;

namespace ZamanGames.Tests;

/// <summary>
/// A build agent must never be mistaken for the user's machine, and the user's machine must never be
/// mistaken for a build agent: the first would let CI evidence claim support, the second would deny
/// the user the proof row they earned.
/// </summary>
public sealed class BuildAgentTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] pairs) => name =>
        pairs.FirstOrDefault(p => p.Name == name).Value;

    [Fact]
    public void A_github_runner_is_a_build_agent()
    {
        Assert.True(BuildAgent.IsRunningOnBuildAgent(Env(("GITHUB_ACTIONS", "true"))));
    }

    [Fact]
    public void A_gitlab_runner_is_a_build_agent()
    {
        Assert.True(BuildAgent.IsRunningOnBuildAgent(Env(("GITLAB_CI", "1"))));
    }

    [Theory]
    [InlineData("false")]
    [InlineData("0")]
    public void A_variable_set_to_false_does_not_make_a_build_agent(string value)
    {
        Assert.False(BuildAgent.IsRunningOnBuildAgent(Env(("GITHUB_ACTIONS", value))));
    }

    [Fact]
    public void A_plain_ci_variable_is_not_enough()
    {
        Assert.False(BuildAgent.IsRunningOnBuildAgent(Env(("CI", "true"))));
    }

    [Fact]
    public void A_machine_with_none_of_them_is_the_users_own()
    {
        Assert.False(BuildAgent.IsRunningOnBuildAgent(Env()));
    }
}
