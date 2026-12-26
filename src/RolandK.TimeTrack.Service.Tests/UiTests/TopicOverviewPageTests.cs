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
    private const string PROJECT_CATEGORY = "Projects";
    
    private static readonly string[] EXPECTED_CATEGORIES =
    [
        "Projects", "Projects", "Projects", "Projects", "Projects",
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
        _server.UiOptions.TopicsPage.ProjectCategory = PROJECT_CATEGORY;
        MockUnsortedTopics();

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);

        // Assert
        await ExpectTopicOrderAsync(playwrightSession, EXPECTED_CATEGORIES, EXPECTED_NAMES);
    }

    [Fact]
    public async Task Topics_order_does_not_change_when_clicking_category_header()
    {
        // Arrange
        _server.UiOptions.TopicsPage.ProjectCategory = PROJECT_CATEGORY;
        MockUnsortedTopics();
        
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);
        await ExpectTopicOrderAsync(playwrightSession, EXPECTED_CATEGORIES, EXPECTED_NAMES);

        // Act
        await playwrightSession.Page
            .GetByRole(AriaRole.Columnheader, new PageGetByRoleOptions() { Name = "Category" })
            .ClickAsync();

        // Assert
        await ExpectTopicOrderAsync(playwrightSession, EXPECTED_CATEGORIES, EXPECTED_NAMES);
    }

    [Fact]
    public async Task Topics_are_ordered_by_category_and_name_when_no_project_category_is_configured()
    {
        // Arrange
        _server.UiOptions.TopicsPage.ProjectCategory = null;
        MockUnsortedTopics();

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);

        // Assert
        await ExpectTopicOrderAsync(
            playwrightSession,
            [
                "Allgemein", "Allgemein",
                "Intern", "Intern",
                "Projects", "Projects", "Projects", "Projects", "Projects"
            ],
            [
                "Besprechung", "meeting",
                "Ärger", "Weiterbildung",
                "2025-0003 Test project", "2026-0001 Test project", "2026-0005 Test project", "2026-004", "Sonstiges Projekt"
            ]);
    }

    [Fact]
    public async Task Topics_of_configured_project_category_are_ordered_first()
    {
        // Arrange
        _server.UiOptions.TopicsPage.ProjectCategory = "Intern";
        _server.TopicRepositoryMock.GetAllTopicsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TimeTrackingTopic>>([
                new TimeTrackingTopic("Projects", "2026-0005 Test project"),
                new TimeTrackingTopic("Intern", "Weiterbildung"),
                new TimeTrackingTopic("Allgemein", "meeting"),
                new TimeTrackingTopic("Intern", "2026-0001 Internal project"),
                new TimeTrackingTopic("Projects", "2025-0003 Test project"),
                new TimeTrackingTopic("Intern", "2026-0002 Internal project")
            ]));

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await NavigateToTopicsPageAsync(playwrightSession.Page);

        // Assert
        await ExpectTopicOrderAsync(
            playwrightSession,
            [
                "Intern", "Intern", "Intern",
                "Allgemein",
                "Projects", "Projects"
            ],
            [
                "2026-0002 Internal project", "2026-0001 Internal project", "Weiterbildung",
                "meeting",
                "2025-0003 Test project", "2026-0005 Test project"
            ]);
    }

    private void MockUnsortedTopics()
    {
        _server.TopicRepositoryMock.GetAllTopicsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TimeTrackingTopic>>([
                new TimeTrackingTopic("Intern", "Weiterbildung"),
                new TimeTrackingTopic("Projects", "2025-0003 Test project"),
                new TimeTrackingTopic("Allgemein", "meeting"),
                new TimeTrackingTopic("Projects", "Sonstiges Projekt"),
                new TimeTrackingTopic("Projects", "2026-0001 Test project"),
                new TimeTrackingTopic("Intern", "Ärger"),
                new TimeTrackingTopic("Projects", "2026-0005 Test project"),
                new TimeTrackingTopic("Allgemein", "Besprechung"),
                new TimeTrackingTopic("Projects", "2026-004")
            ]));
    }

    private static async Task NavigateToTopicsPageAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions() { Name = "Topics" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions() { Name = "Topics" }).WaitForAsync();
    }

    private static async Task ExpectTopicOrderAsync(
        PlaywrightPageSession playwrightSession,
        IEnumerable<string> expectedCategories,
        IEnumerable<string> expectedNames)
    {
        var page = playwrightSession.Page;
        await playwrightSession
            .Expect(page.Locator("table tbody tr td:nth-child(1)"))
            .ToHaveTextAsync(expectedCategories);
        await playwrightSession
            .Expect(page.Locator("table tbody tr td:nth-child(2)"))
            .ToHaveTextAsync(expectedNames);
    }
}
