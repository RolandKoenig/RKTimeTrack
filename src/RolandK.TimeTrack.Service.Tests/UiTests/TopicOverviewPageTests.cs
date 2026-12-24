using Microsoft.Playwright;
using NSubstitute;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class TopicOverviewPageTests
{
    private static readonly string[] EXPECTED_CATEGORIES =
    [
        "Projekte", "Projekte", "Projekte", "Projekte", "Projekte",
        "Allgemein", "Allgemein",
        "Intern", "Intern"
    ];

    private static readonly string[] EXPECTED_NAMES =
    [
        "2026-0005 Test project", "2026-004", "2026-0001 Test project", "2025-0003 Test project", "Sonstiges Projekt",
        "Besprechung", "meeting",
        "Ärger", "Weiterbildung"
    ];

    private readonly WebHostServerFixture _server;

    public TopicOverviewPageTests(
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
    public async Task Topics_are_ordered_by_projects_first_then_by_category_and_name()
    {
        // Arrange
        MockUnsortedTopics();

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);

        // Assert
        await ExpectTopicOrderAsync(playwrightSession);
    }

    [Fact]
    public async Task Topics_order_does_not_change_when_clicking_category_header()
    {
        // Arrange
        MockUnsortedTopics();
        
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);
        await ExpectTopicOrderAsync(playwrightSession);

        // Act
        await playwrightSession.Page
            .GetByRole(AriaRole.Columnheader, new PageGetByRoleOptions() { Name = "Category" })
            .ClickAsync();

        // Assert
        await ExpectTopicOrderAsync(playwrightSession);
    }

    private void MockUnsortedTopics()
    {
        _server.TopicRepositoryMock.GetAllTopicsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TimeTrackingTopic>>([
                new TimeTrackingTopic("Intern", "Weiterbildung"),
                new TimeTrackingTopic("Projekte", "2025-0003 Test project"),
                new TimeTrackingTopic("Allgemein", "meeting"),
                new TimeTrackingTopic("Projekte", "Sonstiges Projekt"),
                new TimeTrackingTopic("Projekte", "2026-0001 Test project"),
                new TimeTrackingTopic("Intern", "Ärger"),
                new TimeTrackingTopic("Projekte", "2026-0005 Test project"),
                new TimeTrackingTopic("Allgemein", "Besprechung"),
                new TimeTrackingTopic("Projekte", "2026-004")
            ]));
    }

    private static async Task NavigateToTopicsPageAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions() { Name = "Topics" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions() { Name = "Topics" }).WaitForAsync();
    }

    private static async Task ExpectTopicOrderAsync(PlaywrightPageSession playwrightSession)
    {
        var page = playwrightSession.Page;
        await playwrightSession
            .Expect(page.Locator("table tbody tr td:nth-child(1)"))
            .ToHaveTextAsync(EXPECTED_CATEGORIES);
        await playwrightSession
            .Expect(page.Locator("table tbody tr td:nth-child(2)"))
            .ToHaveTextAsync(EXPECTED_NAMES);
    }
}
