using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using NSubstitute;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Application.Ports;
using RolandK.TimeTrack.Application.Util;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

/// <summary>
/// Tests for throttled updates to the backend:
///  - Update is sent 1 second after the last change
///  - Update is sent at most 5 seconds after the first change
///  - Pending update is sent immediately on day / week / page change
/// </summary>
[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class TimeTrackingPage_ThrottledUpdateTests
{
    private const int MOCKED_YEAR = 2024;
    private const int MOCKED_WEEK = 51;
    private static readonly DateOnly MONDAY = new(2024, 12, 16);
    private static readonly DateOnly MONDAY_NEXT_WEEK = new(2024, 12, 23);

    private readonly WebHostServerFixture _server;

    public TimeTrackingPage_ThrottledUpdateTests(
        WebHostServerFixture server,
        ITestOutputHelper testOutputHelper)
    {
        PlaywrightUtil.EnsureBrowsersInstalled();

        _server = server;
        _server.TestOutputHelper = testOutputHelper;
        _server.ProgramStartupMethod = Program.CreateApplication;

        _server.Reset();

        _server.TopicRepositoryMock.GetAllTopicsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TimeTrackingTopic>>([
                new TimeTrackingTopic("TestCategory1", "Topic1")
            ]));
    }

    [Fact]
    public async Task Rapid_edits_are_sent_with_a_single_update()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        var updateCounter = new UpdateRequestCounter(page);

        // Act: Browser timers are controlled manually from here on (independent of the speed of the test agent)
        await PauseBrowserTimersAsync(page);
        await page.GetByText("New Entry").ClickAsync();
        await page.Locator("#selected-entry-topic-category").GetByRole(AriaRole.Combobox).ClickAsync();
        await page.GetByLabel("TestCategory1").ClickAsync();
        await page.Locator("#selected-entry-topic-name").GetByRole(AriaRole.Combobox).ClickAsync();
        await page.GetByLabel("Topic1").ClickAsync();
        await page.Locator("#current-row-effort button").First.ClickAsync();
        await page.GetByLabel("Description").PressSequentiallyAsync("Test");
        await page.Clock.RunForAsync(1000);

        // Assert
        await TestUtil.TryXTimesAsync(
            async () =>
            {
                var dayToCheck = await GetStoredDayAsync(MONDAY);
                Assert.Single(dayToCheck.Entries);
                Assert.Equal("TestCategory1", dayToCheck.Entries[0].Topic.Category);
                Assert.Equal("Topic1", dayToCheck.Entries[0].Topic.Name);
                Assert.Equal(0.25, dayToCheck.Entries[0].EffortInHours.Hours, precision: 10);
                Assert.Equal("Test", dayToCheck.Entries[0].Description);
            },
            times: 400,
            delay: TimeSpan.FromMilliseconds(10));

        // No further updates afterward
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        Assert.Equal(1, updateCounter.Count);
    }

    [Fact]
    public async Task Update_is_not_sent_before_the_user_stops_editing()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY, string.Empty);
        var updateCounter = new UpdateRequestCounter(page);

        // Act: Browser timers are controlled manually from here on
        await PauseBrowserTimersAsync(page);
        await page.GetByLabel("Description").PressSequentiallyAsync("Test");
        await page.Clock.RunForAsync(999);

        // Assert: Nothing sent before the debounce time is over
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal(0, updateCounter.Count);
        Assert.Equal(string.Empty, (await GetStoredDayAsync(MONDAY)).Entries[0].Description);

        // Assert: Update sent after the debounce time
        await page.Clock.RunForAsync(1);
        await WaitForStoredDescriptionAsync(MONDAY, "Test");
        await TestUtil.TryXTimesAsync(
            () =>
            {
                Assert.Equal(1, updateCounter.Count);
                return Task.CompletedTask;
            },
            times: 200,
            delay: TimeSpan.FromMilliseconds(10));
    }

    [Fact]
    public async Task Update_is_sent_after_max_wait_time_while_editing_continuously()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY, string.Empty);
        var updateCounter = new UpdateRequestCounter(page);

        // Act: One change every 300ms for ~7 seconds (debounce never fires)
        await page.GetByLabel("Description").PressSequentiallyAsync(
            "abcdefghijklmnopqrstuvwx", new LocatorPressSequentiallyOptions() { Delay = 300 });
        var countDirectlyAfterEditing = updateCounter.Count;

        // Assert
        Assert.True(
            countDirectlyAfterEditing >= 1,
            "Expected at least one update while editing continuously for more than 5 seconds");
        await WaitForStoredDescriptionAsync(MONDAY, "abcdefghijklmnopqrstuvwx");
    }

    [Fact]
    public async Task Pending_update_is_sent_immediately_on_day_change()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY, string.Empty);

        // Act
        await page.GetByLabel("Description").FillAsync("Day change");
        await PauseBrowserTimersAsync(page); // <-- Debounce timer can't fire anymore
        await GetDayButton(page, 1).ClickAsync(); // Tuesday

        // Assert
        await playwrightSession
            .Expect(page.GetByText("2024-12-17", new PageGetByTextOptions(){ Exact = false }))
            .ToBeVisibleAsync();
        await WaitForStoredDescriptionAsync(MONDAY, "Day change");
    }

    [Fact]
    public async Task Pending_update_is_sent_before_week_change()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY, string.Empty);

        // Act
        await page.GetByLabel("Description").FillAsync("Week change");
        await PauseBrowserTimersAsync(page); // <-- Debounce timer can't fire anymore
        await page.Locator("#go_one_week_forward").ClickAsync();
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK + 1);

        // Assert: Update was stored before the new week was displayed
        var storedDay = await GetStoredDayAsync(MONDAY);
        Assert.Single(storedDay.Entries);
        Assert.Equal("Week change", storedDay.Entries[0].Description);

        // Assert: Going back shows the stored data
        await page.Locator("#go_one_week_back").ClickAsync();
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("Week change").First.WaitForAsync();
    }

    [Fact]
    public async Task Pending_update_is_sent_before_page_change()
    {
        // Arrange
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY, string.Empty);

        // Act
        await page.GetByLabel("Description").FillAsync("Page change");
        await PauseBrowserTimersAsync(page); // <-- Debounce timer can't fire anymore
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions() { Name = "Topics" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions() { Name = "Topics" }).WaitForAsync();

        // Assert: Update was stored before the page was left
        var storedDay = await GetStoredDayAsync(MONDAY);
        Assert.Single(storedDay.Entries);
        Assert.Equal("Page change", storedDay.Entries[0].Description);
    }

    [Fact]
    public async Task Pending_update_is_sent_before_second_week_change()
    {
        // Arrange: First week change moves from / to /timetracking/{year}/{week}
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.Locator("#go_one_week_forward").ClickAsync();
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK + 1);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY_NEXT_WEEK, string.Empty);

        // Act
        await page.GetByLabel("Description").FillAsync("Second week change");
        await PauseBrowserTimersAsync(page); // <-- Debounce timer can't fire anymore
        await page.Locator("#go_one_week_forward").ClickAsync();
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR + 1, 1);

        // Assert: Update was stored before the new week was displayed
        var storedDay = await GetStoredDayAsync(MONDAY_NEXT_WEEK);
        Assert.Single(storedDay.Entries);
        Assert.Equal("Second week change", storedDay.Entries[0].Description);
    }

    [Fact]
    public async Task Pending_update_is_sent_before_page_change_after_week_change()
    {
        // Arrange: Week change moves from / to /timetracking/{year}/{week}
        await using var playwrightSession = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = playwrightSession.Page;
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK);
        await page.Locator("#go_one_week_forward").ClickAsync();
        await ExpectWeekHeadingAsync(playwrightSession, MOCKED_YEAR, MOCKED_WEEK + 1);
        await page.GetByText("New Entry").ClickAsync();
        await WaitForStoredDescriptionAsync(MONDAY_NEXT_WEEK, string.Empty);

        // Act
        await page.GetByLabel("Description").FillAsync("Page change");
        await PauseBrowserTimersAsync(page); // <-- Debounce timer can't fire anymore
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions() { Name = "Topics" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions() { Name = "Topics" }).WaitForAsync();

        // Assert: Update was stored before the page was left
        var storedDay = await GetStoredDayAsync(MONDAY_NEXT_WEEK);
        Assert.Single(storedDay.Entries);
        Assert.Equal("Page change", storedDay.Entries[0].Description);
    }

    /// <summary>
    /// Stops all timers in the browser (setTimeout etc.), so the debounce timer can't trigger an update.
    /// </summary>
    private Task PauseBrowserTimersAsync(IPage page)
        => page.Clock.PauseAtAsync(_server.MockedStartTimestamp.UtcDateTime);

    private static ILocator GetDayButton(IPage page, int dayIndex)
        => page.Locator(".navigation-container .buttonBorder button").Nth(dayIndex);

    private Task WaitForStoredDescriptionAsync(DateOnly date, string expectedDescription)
    {
        return TestUtil.TryXTimesAsync(
            async () =>
            {
                var dayToCheck = await GetStoredDayAsync(date);
                Assert.Single(dayToCheck.Entries);
                Assert.Equal(expectedDescription, dayToCheck.Entries[0].Description);
            },
            times: 400,
            delay: TimeSpan.FromMilliseconds(10));
    }

    private async Task<TimeTrackingDay> GetStoredDayAsync(DateOnly date)
    {
        var repository = _server.Services.GetRequiredService<ITimeTrackingRepository>();
        
        var year = date.Year;
        var weekNumber = GermanCalendarWeekUtil.GetCalendarWeek(date, out var nextYear);
        if (nextYear) { year++; }
        
        var week = await repository.GetWeekAsync(year, weekNumber, CancellationToken.None);
        return week.GetAllDays().First(x => x.Date == date);
    }

    private static Task ExpectWeekHeadingAsync(PlaywrightPageSession playwrightSession, int year, int week)
    {
        return playwrightSession
            .Expect(playwrightSession.Page.GetByRole(
                AriaRole.Heading,
                new PageGetByRoleOptions() { Name = $"Year {year}, Week {week}", Exact = true }))
            .ToBeVisibleAsync();
    }

    /// <summary>
    /// Counts update requests (POST /api/ui/day) sent by the browser.
    /// </summary>
    private sealed class UpdateRequestCounter
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public UpdateRequestCounter(IPage page)
        {
            page.Request += (_, request) =>
            {
                if (request.Method != "POST") { return; }
                if (!request.Url.EndsWith("/api/ui/day", StringComparison.OrdinalIgnoreCase)) { return; }

                Interlocked.Increment(ref _count);
            };
        }
    }
}
