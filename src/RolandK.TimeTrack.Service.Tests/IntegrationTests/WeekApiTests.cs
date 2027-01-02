using System.Net.Http.Json;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.IntegrationTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class WeekApiTests
{
    private readonly WebHostServerFixture _server;
    private readonly HttpClient _httpClient;
    
    public WeekApiTests(
        WebHostServerFixture server,
        ITestOutputHelper testOutputHelper)
    {
        _server = server;
        _server.TestOutputHelper = testOutputHelper;
        _server.ProgramStartupMethod = Program.CreateApplication;
        
        _server.Reset();
        
        _httpClient = new HttpClient();
        _httpClient.BaseAddress = _server.RootUri;
    }

    [Theory]
    [InlineData(2024, 12, 1)]
    [InlineData(2024, 12, 30)]
    [InlineData(2024, 12, 31)]
    [InlineData(2025, 1, 1)]
    [InlineData(2025, 6, 1)]
    [InlineData(2027, 1, 1)]
    [InlineData(2027, 1, 3)]
    [InlineData(2027, 1, 4)]
    public async Task GetCurrentWeek_WhichWasNeverAccessedBefore(int year, int month, int day)
    {
        // Arrange
        var startDate = new DateTimeOffset(year, month, day, 8, 0, 0, TimeSpan.Zero);
        _server.TimeProviderMock.Reset(startDate);

        // Act
        var week = await _httpClient.GetFromJsonAsync<TimeTrackingWeek>(
            "api/ui/week",
            TestContext.Current.CancellationToken);
        
        // Assert
        Assert.NotNull(week);
        Assert.Contains(week!.GetAllDays(), x => x.Date == DateOnly.FromDateTime(startDate.DateTime));
    }

    [Fact]
    public async Task GetWeek_WhichWasNeverAccessedBefore()
    {
        // Act
        var week = await _httpClient.GetFromJsonAsync<TimeTrackingWeek>(
            "api/ui/week/2024/51",
            TestContext.Current.CancellationToken);
        
        // Assert
        Assert.NotNull(week);
        
        Assert.NotNull(week!.Monday);
        Assert.Equal(new DateOnly(2024, 12, 16), week.Monday.Date);
        Assert.Equal(TimeTrackingDayType.WorkingDay, week.Monday.Type);
        Assert.Empty(week.Monday.Entries);
        
        Assert.NotNull(week.Tuesday);
        Assert.Equal(new DateOnly(2024, 12, 17), week.Tuesday.Date);
        Assert.Equal(TimeTrackingDayType.WorkingDay, week.Tuesday.Type);
        Assert.Empty(week.Tuesday.Entries);
        
        Assert.NotNull(week.Wednesday);
        Assert.Equal(new DateOnly(2024, 12, 18), week.Wednesday.Date);
        Assert.Equal(TimeTrackingDayType.WorkingDay, week.Wednesday.Type);
        Assert.Empty(week.Wednesday.Entries);
        
        Assert.NotNull(week.Thursday);
        Assert.Equal(new DateOnly(2024, 12, 19), week.Thursday.Date);
        Assert.Equal(TimeTrackingDayType.WorkingDay, week.Thursday.Type);
        Assert.Empty(week.Thursday.Entries);
        
        Assert.NotNull(week.Friday);
        Assert.Equal(new DateOnly(2024, 12, 20), week.Friday.Date);
        Assert.Equal(TimeTrackingDayType.WorkingDay, week.Friday.Type);
        Assert.Empty(week.Friday.Entries);
        
        Assert.NotNull(week.Saturday);
        Assert.Equal(new DateOnly(2024, 12, 21), week.Saturday.Date);
        Assert.Equal(TimeTrackingDayType.Weekend, week.Saturday.Type);
        Assert.Empty(week.Saturday.Entries);
        
        Assert.NotNull(week.Sunday);
        Assert.Equal(new DateOnly(2024, 12, 22), week.Sunday.Date);
        Assert.Equal(TimeTrackingDayType.Weekend, week.Sunday.Type);
        Assert.Empty(week.Sunday.Entries);
    }
}