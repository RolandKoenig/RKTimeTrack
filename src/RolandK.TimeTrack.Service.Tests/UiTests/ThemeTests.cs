using Microsoft.Playwright;
using RolandK.TimeTrack.Service.Tests.Util;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.UiTests;

[Collection(nameof(TestEnvironmentCollection))]
[Trait("Category", "NoDependencies")]
public class ThemeTests
{
    private readonly WebHostServerFixture _server;

    public ThemeTests(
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
    public async Task Theme_follows_system_on_startup_and_after_navigation()
    {
        await using var session = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = session.Page;
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await page.ReloadAsync();
        await CheckThemeAsync(page, "dark");

        await page.GetByRole(AriaRole.Link, new() { Name = "Topics" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Topics" }).WaitForAsync();
        await CheckThemeAsync(page, "dark");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await CheckThemeAsync(page, "light");
    }

    [Fact]
    public async Task Returning_to_page_corrects_stale_dark_theme()
    {
        await using var session = await _server.StartPlaywrightSessionOnRootPageAsync();
        var page = session.Page;
        
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await CheckThemeAsync(page, "light");
        
        await page.EvaluateAsync("""
            () => {
                document.documentElement.dataset.bsTheme = 'dark';
                document.documentElement.classList.add('p-color-mode-dark');
            }
            """);
        await CheckThemeAsync(page, "dark");
        
        await page.EvaluateAsync("window.dispatchEvent(new Event('focus'))");
        await CheckThemeAsync(page, "light");
    }

    private static async Task CheckThemeAsync(IPage page, string theme)
    {
        var dark = theme == "dark";
        await Assertions.Expect(page.Locator("body")).ToHaveCSSAsync(
            "background-color", dark ? "rgb(33, 37, 41)" : "rgb(248, 249, 250)");
        await Assertions.Expect(page.Locator(".p-menubar")).ToHaveCSSAsync(
            "background-color", dark ? "rgb(24, 24, 27)" : "rgb(233, 236, 239)");
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-bs-theme", theme);
        await Assertions.Expect(page.Locator("html.p-color-mode-dark")).ToHaveCountAsync(dark ? 1 : 0);
    }
}
