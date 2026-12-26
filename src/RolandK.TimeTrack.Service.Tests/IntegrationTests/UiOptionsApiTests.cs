using System.Net.Http.Json;
using RolandK.TimeTrack.Service.Options;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.IntegrationTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class UiOptionsApiTests
{
    private readonly WebHostServerFixture _server;
    private readonly HttpClient _httpClient;
    
    public UiOptionsApiTests(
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

    [Fact]
    public async Task GetUiOptions_returns_configured_project_category()
    {
        // Arrange
        _server.UiOptions.TopicsPage.ProjectCategory = "Projects";

        // Act
        var options = await _httpClient.GetFromJsonAsync<UiOptions>(
            "api/ui/options",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(options);
        Assert.Equal("Projects", options.TopicsPage.ProjectCategory);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetUiOptions_returns_null_project_category_when_not_set(string? configuredValue)
    {
        // Arrange
        _server.UiOptions.TopicsPage.ProjectCategory = configuredValue;

        // Act
        var options = await _httpClient.GetFromJsonAsync<UiOptions>(
            "api/ui/options",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(options);
        Assert.Null(options.TopicsPage.ProjectCategory);
    }
}
