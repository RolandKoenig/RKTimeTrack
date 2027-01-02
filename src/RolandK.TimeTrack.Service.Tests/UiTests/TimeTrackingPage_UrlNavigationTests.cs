using Microsoft.Playwright;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class TimeTrackingPage_UrlNavigationTests
{
    private readonly WebHostServerFixture _server;

    public TimeTrackingPage_UrlNavigationTests(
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
    public async Task Root_page_shows_current_week_and_keeps_url()
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 51);
        await playwrightSession
            .Expect(playwrightSession.Page)
            .ToHaveURLAsync(_server.RootUri.AbsoluteUri);
    }

    [Theory]
    [InlineData(2024, 12, 30, 2025, 1)]
    [InlineData(2026, 12, 31, 2026, 53)]
    [InlineData(2027, 1, 1, 2026, 53)]
    [InlineData(2027, 1, 3, 2026, 53)]
    [InlineData(2027, 1, 4, 2027, 1)]
    public async Task Root_page_shows_current_week_at_turn_of_the_year(
        int year, int month, int day, int expectedYear, int expectedWeek)
    {
        // Arrange
        _server.TimeProviderMock.Reset(new DateTimeOffset(year, month, day, 11, 0, 0, TimeSpan.FromHours(1)));

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, expectedYear, expectedWeek);
    }

    [Fact]
    public async Task Root_page_selects_current_day_in_last_week_of_previous_year()
    {
        // Arrange
        _server.TimeProviderMock.Reset(new DateTimeOffset(2027, 1, 2, 11, 0, 0, TimeSpan.FromHours(1)));

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();

        // Assert (search for the heading only, because the footer contains dates too)
        await playwrightSession
            .Expect(playwrightSession.Page.GetByRole(
                AriaRole.Heading,
                new PageGetByRoleOptions() { Name = "2027-01-02 (Saturday)", Exact = true }))
            .ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(2022, 1)]
    [InlineData(2023, 10)]
    [InlineData(2024, 52)]
    [InlineData(2025, 30)]
    public async Task Week_url_shows_given_week(int year, int week)
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(year, week));

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, year, week);
        await ExpectWeekUrlAsync(playwrightSession, year, week);
    }

    [Fact]
    public async Task Week_navigation_buttons_change_url()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 51);

        // Act / Assert: forward
        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 52);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 52);

        // Act / Assert: back
        await ClickWeekBackAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 51);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 51);

        await ClickWeekBackAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 50);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 50);
    }

    [Fact]
    public async Task Browser_back_and_forward_move_between_weeks()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(2024, 10));
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 10);

        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 11);

        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 12);

        // Act / Assert: browser back
        await playwrightSession.Page.GoBackAsync();
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 11);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 11);

        await playwrightSession.Page.GoBackAsync();
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 10);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 10);

        // Act / Assert: browser forward
        await playwrightSession.Page.GoForwardAsync();
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 11);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 11);
    }

    [Fact]
    public async Task Week_navigation_over_turn_of_the_year()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(2024, 52));
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 52);

        // Act / Assert: forward into next year
        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2025, 1);
        await ExpectWeekUrlAsync(playwrightSession, 2025, 1);

        // Act / Assert: back into previous year
        await ClickWeekBackAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 52);
        await ExpectWeekUrlAsync(playwrightSession, 2024, 52);
    }

    [Fact]
    public async Task Week_navigation_over_turn_of_the_year_with_week_53()
    {
        // Arrange (2026 has 53 weeks)
        _server.TimeProviderMock.Reset(new DateTimeOffset(2026, 6, 15, 11, 0, 0, TimeSpan.FromHours(2)));
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(2026, 52));
        await ExpectWeekHeadingAsync(playwrightSession, 2026, 52);

        // Act / Assert
        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2026, 53);
        await ExpectWeekUrlAsync(playwrightSession, 2026, 53);

        await ClickWeekForwardAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2027, 1);
        await ExpectWeekUrlAsync(playwrightSession, 2027, 1);

        await ClickWeekBackAsync(playwrightSession);
        await ExpectWeekHeadingAsync(playwrightSession, 2026, 53);
        await ExpectWeekUrlAsync(playwrightSession, 2026, 53);
    }

    [Theory]
    [InlineData(2024, 0, 2024, 1)]
    [InlineData(2024, 53, 2024, 52)]
    [InlineData(2024, 60, 2024, 52)]
    public async Task Invalid_week_redirects_to_nearest_valid_week(
        int year, int week, int expectedYear, int expectedWeek)
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(year, week));

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, expectedYear, expectedWeek);
        await ExpectWeekUrlAsync(playwrightSession, expectedYear, expectedWeek);
    }

    [Fact]
    public async Task Invalid_week_redirects_to_last_week_of_year_with_53_weeks()
    {
        // Arrange (2026 has 53 weeks)
        _server.TimeProviderMock.Reset(new DateTimeOffset(2026, 6, 15, 11, 0, 0, TimeSpan.FromHours(2)));

        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(2026, 60));

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, 2026, 53);
        await ExpectWeekUrlAsync(playwrightSession, 2026, 53);
    }

    [Theory]
    [InlineData(2000, 10, 2022, 10)]
    [InlineData(2021, 52, 2022, 52)]
    [InlineData(2026, 10, 2025, 10)] // Max year is current year + 1 (mocked current year is 2024)
    [InlineData(2100, 60, 2025, 52)]
    public async Task Invalid_year_redirects_to_nearest_valid_year(
        int year, int week, int expectedYear, int expectedWeek)
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(year, week));

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, expectedYear, expectedWeek);
        await ExpectWeekUrlAsync(playwrightSession, expectedYear, expectedWeek);
    }

    [Fact]
    public async Task Redirect_does_not_stay_in_browser_history()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 51);

        // Act
        await playwrightSession.Page.GotoAsync(new Uri(_server.RootUri, GetWeekUrl(2024, 60)).AbsoluteUri);
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 52);
        await playwrightSession.Page.GoBackAsync();

        // Assert
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 51);
        await playwrightSession
            .Expect(playwrightSession.Page)
            .ToHaveURLAsync(_server.RootUri.AbsoluteUri);
    }

    [Fact]
    public async Task TimeTracking_menu_item_is_active_on_week_url()
    {
        // Act
        await using var playwrightSession = await _server.StartPlaywrightSessionOnPageAsync(
            GetWeekUrl(2024, 10));
        await ExpectWeekHeadingAsync(playwrightSession, 2024, 10);

        // Assert
        var activeMenuItem = playwrightSession.Page.Locator("a[aria-current='page']");
        await playwrightSession
            .Expect(activeMenuItem)
            .ToHaveCountAsync(1);
        await playwrightSession
            .Expect(activeMenuItem)
            .ToHaveTextAsync("TimeTracking");
    }

    private static string GetWeekUrl(int year, int week) => $"timetracking/{year}/{week}";

    private Task ExpectWeekUrlAsync(PlaywrightPageSession playwrightSession, int year, int week)
    {
        return playwrightSession
            .Expect(playwrightSession.Page)
            .ToHaveURLAsync(new Uri(_server.RootUri, GetWeekUrl(year, week)).AbsoluteUri);
    }

    private static Task ExpectWeekHeadingAsync(PlaywrightPageSession playwrightSession, int year, int week)
    {
        return playwrightSession
            .Expect(playwrightSession.Page.GetByRole(
                AriaRole.Heading,
                new PageGetByRoleOptions() { Name = $"Year {year}, Week {week}", Exact = true }))
            .ToBeVisibleAsync();
    }

    private static Task ClickWeekForwardAsync(PlaywrightPageSession playwrightSession)
        => playwrightSession.Page.Locator("#go_one_week_forward").ClickAsync();

    private static Task ClickWeekBackAsync(PlaywrightPageSession playwrightSession)
        => playwrightSession.Page.Locator("#go_one_week_back").ClickAsync();
}
