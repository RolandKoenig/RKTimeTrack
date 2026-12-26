using Microsoft.Playwright;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class StartupTests
{
    private readonly WebHostServerFixture _server;
    
    public StartupTests(
        WebHostServerFixture server,
        ITestOutputHelper testOutputHelper)
    {
        PlaywrightUtil.EnsureBrowsersInstalled();
        
        _server = server;
        _server.TestOutputHelper = testOutputHelper;
        _server.ProgramStartupMethod = Program.CreateApplication;
        
        _server.Reset();
    }
    
    [Fact]
    public async Task Initial_page_should_have_correct_title()
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        
        // Assert
        await playwrightSession
            .Expect(playwrightSession.Page)
            .ToHaveTitleAsync("RolandK TimeTrack");
    }

    [Fact]
    public async Task Menu_highlights_current_page_on_load_and_navigation()
    {
        await using var session = await _server.StartPlaywrightSessionOnRootPageAsync();
        var timeTracking = session.Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "TimeTracking" });
        var topics = session.Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Topics" });

        await AssertActiveLinkAsync(session, timeTracking, topics);

        await topics.ClickAsync();
        await AssertActiveLinkAsync(session, topics, timeTracking);

        await session.Page.ReloadAsync();
        await AssertActiveLinkAsync(session, topics, timeTracking);

        await timeTracking.ClickAsync();
        await AssertActiveLinkAsync(session, timeTracking, topics);
    }

    private static async Task AssertActiveLinkAsync(PlaywrightPageSession session, ILocator active, ILocator inactive)
    {
        await session.Expect(active).ToHaveAttributeAsync("aria-current", "page");
        await session.Expect(inactive).Not.ToHaveAttributeAsync("aria-current", "page");
        Assert.NotEqual("none", await active.EvaluateAsync<string>("element => getComputedStyle(element).boxShadow"));
        Assert.Equal("none", await inactive.EvaluateAsync<string>("element => getComputedStyle(element).boxShadow"));
    }
}