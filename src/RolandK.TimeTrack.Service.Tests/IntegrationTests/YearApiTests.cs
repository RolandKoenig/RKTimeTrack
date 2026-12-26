using System.Net.Http.Json;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.IntegrationTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class YearApiTests
{
    private readonly WebHostServerFixture _server;
    private readonly HttpClient _httpClient;
    
    public YearApiTests(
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
    [InlineData(2022, 52)]
    [InlineData(2023, 52)]
    [InlineData(2024, 52)]
    [InlineData(2025, 52)]
    [InlineData(2026, 53)]
    [InlineData(2027, 52)]
    [InlineData(2028, 52)]
    public async Task GetYearMetadata(int year, int expectedWeekCount)
    {
        // Act
        var yearMetadata = await _httpClient.GetFromJsonAsync<TimeTrackingYearMetadata>(
            $"api/ui/year/{year}/metadata",
            TestContext.Current.CancellationToken);
        
        // Assert
        Assert.NotNull(yearMetadata);
        Assert.Equal(expectedWeekCount, yearMetadata.MaxWeekNumber);
    }

    [Fact]
    public async Task GetYearRange()
    {
        // Act
        var yearRange = await _httpClient.GetFromJsonAsync<TimeTrackingYearRange>(
            "api/ui/year/range",
            TestContext.Current.CancellationToken);
        
        // Assert
        Assert.NotNull(yearRange);
        Assert.Equal(2022, yearRange.MinYear);
        Assert.Equal(_server.MockedStartTimestamp.Year + 1, yearRange.MaxYear);
    }

    [Fact]
    public async Task GetYearRange_follows_current_time()
    {
        // Arrange
        _server.TimeProviderMock.Reset(new DateTimeOffset(2030, 3, 1, 12, 0, 0, TimeSpan.Zero));
        
        // Act
        var yearRange = await _httpClient.GetFromJsonAsync<TimeTrackingYearRange>(
            "api/ui/year/range",
            TestContext.Current.CancellationToken);
        
        // Assert
        Assert.NotNull(yearRange);
        Assert.Equal(2022, yearRange.MinYear);
        Assert.Equal(2031, yearRange.MaxYear);
    }
}
