using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using NSubstitute;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Application.Ports;
using RolandK.TimeTrack.Application.Util;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class DayEntryEditView_DictateDescriptionTests
{
    /// <summary>
    /// Replaces the browser's SpeechRecognition with a fake. On start(), the fake
    /// delivers the text from window.__fakeTranscript as a final result.
    /// </summary>
    private const string FAKE_SPEECH_RECOGNITION_SCRIPT =
        """
        window.__fakeTranscript = 'Test text';
        class FakeSpeechRecognition extends EventTarget {
            constructor() {
                super();
                this.lang = 'en-US';
                this.continuous = false;
                this.interimResults = false;
                this.maxAlternatives = 1;
                this.onstart = null;
                this.onresult = null;
                this.onerror = null;
                this.onend = null;
            }
            start() {
                setTimeout(() => {
                    if (this.onstart) { this.onstart(new Event('start')); }
                    const result = [{ transcript: window.__fakeTranscript, confidence: 1 }];
                    result.isFinal = true;
                    const event = new Event('result');
                    Object.defineProperty(event, 'resultIndex', { value: 0 });
                    Object.defineProperty(event, 'results', { value: [result] });
                    this.dispatchEvent(event);
                    if (this.onresult) { this.onresult(event); }
                }, 10);
            }
            stop() {
                setTimeout(() => {
                    const event = new Event('end');
                    this.dispatchEvent(event);
                    if (this.onend) { this.onend(event); }
                }, 10);
            }
            abort() { this.stop(); }
        }
        window.SpeechRecognition = FakeSpeechRecognition;
        window.webkitSpeechRecognition = FakeSpeechRecognition;
        """;

    private const string NO_SPEECH_RECOGNITION_SCRIPT =
        """
        delete window.SpeechRecognition;
        delete window.webkitSpeechRecognition;
        window.SpeechRecognition = undefined;
        window.webkitSpeechRecognition = undefined;
        """;

    private readonly WebHostServerFixture _server;

    public DayEntryEditView_DictateDescriptionTests(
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
    public async Task Dictate_into_empty_description()
    {
        // ##### Arrange
        ArrangeTopics();

        // ###### Act
        await using var playwright = await _server.StartPlaywrightSessionOnPageAsync(string.Empty, initScript: FAKE_SPEECH_RECOGNITION_SCRIPT);
        var page = playwright.Page;

        await page.GetByText("New Entry").ClickAsync();
        await SelectTopicAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Start dictation" }).ClickAsync();

        // ##### Assert
        await Assertions.Expect(page.Locator("#current-row-description")).ToHaveValueAsync("Test text");
        await AssertStoredDescriptionAsync("Test text");
    }

    [Fact]
    public async Task Dictate_appends_to_existing_description()
    {
        // ##### Arrange
        ArrangeTopics();

        // ###### Act
        await using var playwright = await _server.StartPlaywrightSessionOnPageAsync(string.Empty, initScript: FAKE_SPEECH_RECOGNITION_SCRIPT);
        var page = playwright.Page;

        await page.GetByText("New Entry").ClickAsync();
        await SelectTopicAsync(page);

        await page.Locator("#current-row-description").FillAsync("Existing");
        await page.Locator("#current-row-description").BlurAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Start dictation" }).ClickAsync();

        // ##### Assert
        await Assertions.Expect(page.Locator("#current-row-description")).ToHaveValueAsync("Existing Test text");
        await AssertStoredDescriptionAsync("Existing Test text");
    }

    [Fact]
    public async Task Description_is_readonly_while_dictating()
    {
        // ##### Arrange
        ArrangeTopics();

        // ###### Act
        await using var playwright = await _server.StartPlaywrightSessionOnPageAsync(string.Empty, initScript: FAKE_SPEECH_RECOGNITION_SCRIPT);
        var page = playwright.Page;

        await page.GetByText("New Entry").ClickAsync();
        await SelectTopicAsync(page);

        var descriptionTextArea = page.Locator("#current-row-description");
        await Assertions.Expect(descriptionTextArea).ToBeEditableAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Start dictation" }).ClickAsync();

        // ##### Assert
        await Assertions.Expect(descriptionTextArea).Not.ToBeEditableAsync();
        await Assertions.Expect(descriptionTextArea).ToHaveValueAsync("Test text");

        await page.GetByRole(AriaRole.Button, new() { Name = "Stop dictation" }).ClickAsync();
        await Assertions.Expect(descriptionTextArea).ToBeEditableAsync();
    }

    [Fact]
    public async Task Dictate_button_hidden_when_speech_recognition_not_supported()
    {
        // ##### Arrange
        ArrangeTopics();

        // ###### Act
        await using var playwright = await _server.StartPlaywrightSessionOnPageAsync(string.Empty, initScript: NO_SPEECH_RECOGNITION_SCRIPT);
        var page = playwright.Page;

        await page.GetByText("New Entry").ClickAsync();

        // ##### Assert
        await Assertions.Expect(page.Locator("#current-row-description")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#current-row-dictate-description")).ToHaveCountAsync(0);
    }

    private void ArrangeTopics()
    {
        _server.TopicRepositoryMock.GetAllTopicsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TimeTrackingTopic>>([
                new TimeTrackingTopic("TestCategory1", "Topic1")
            ]));
    }

    private static async Task SelectTopicAsync(IPage page)
    {
        await page.Locator("#selected-entry-topic-category").GetByRole(AriaRole.Combobox).ClickAsync();
        await page.GetByLabel("TestCategory1").ClickAsync();

        await page.Locator("#selected-entry-topic-name").GetByRole(AriaRole.Combobox).ClickAsync();
        await page.GetByLabel("Topic1").ClickAsync();
    }

    private async Task AssertStoredDescriptionAsync(string expectedDescription)
    {
        await TestUtil.TryXTimesAsync(
            async () =>
            {
                var storedWeekData = await GetCurrentWeekFromRepositoryAsync(
                    _server.MockedStartTimestamp, CancellationToken.None);
                var dayToCheck = storedWeekData
                    .GetAllDays()
                    .First(x => x.Date == DateOnly.FromDateTime(_server.MockedStartTimestamp.DateTime));

                Assert.Single(dayToCheck.Entries);
                Assert.Equal(expectedDescription, dayToCheck.Entries[0].Description);
            },
            times: 400,
            delay: TimeSpan.FromMilliseconds(10));
    }

    private async Task<TimeTrackingWeek> GetCurrentWeekFromRepositoryAsync(
        DateTimeOffset date,
        CancellationToken cancellationToken)
    {
        var repository = _server.Services.GetRequiredService<ITimeTrackingRepository>();

        var year = _server.MockedStartTimestamp.Year;
        var week = GermanCalendarWeekUtil.GetCalendarWeek(
            DateOnly.FromDateTime(date.DateTime),
            out var nextYear);
        if (nextYear)
        {
            year++;
        }

        return await repository.GetWeekAsync(year, week, cancellationToken);
    }
}
