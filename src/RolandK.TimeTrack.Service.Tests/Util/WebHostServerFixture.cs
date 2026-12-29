using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;
using NSubstitute;
using NSubstitute.ClearExtensions;
using RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter;
using RolandK.TimeTrack.Application.Ports;
using RolandK.TimeTrack.Application.State;
using RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter.Testing;
using RolandK.TimeTrack.Service.Options;
using RolandK.TimeTrack.Service.Security.Services;
using Serilog;
using Xunit;

namespace RolandK.TimeTrack.Service.Tests.Util;

// ReSharper disable once ClassNeverInstantiated.Global
public class WebHostServerFixture : IDisposable
{
    private static readonly DateTimeOffset _mockedStartTimestamp = new(
        2024, 12, 16, 11, 0, 0, TimeSpan.FromHours(1));
    private readonly Lazy<Uri> _rootUriInitializer;

    private IHost? _host;
    private IBrowser? _browser;
    private IPlaywright? _playwright;
    
    /// <summary>
    /// Dependency for startup
    /// </summary>
    public Func<string[], Action<WebApplicationBuilder>?, Action<LoggerConfiguration>?, IHost>? ProgramStartupMethod { get; set; }
    
    /// <summary>
    /// Dependency for logging into test results
    /// </summary>
    public ITestOutputHelper? TestOutputHelper { get; set; }

    public DateTimeOffset MockedStartTimestamp => _mockedStartTimestamp;
    
    public ITopicRepository TopicRepositoryMock { get; } = Substitute.For<ITopicRepository>();

    public ICspNonceGenerator CspNonceGeneratorMock { get; } = Substitute.For<ICspNonceGenerator>();

    public TimeTrackApplicationState ApplicationState { get; } = new TimeTrackApplicationState();
    
    public UiOptions UiOptions { get; } = new();
    
    public ResettableFakeTimeProvider TimeProviderMock { get; } = new(_mockedStartTimestamp);
    
    public IServiceProvider Services => _host?.Services ?? throw new InvalidOperationException("Host seems not to be initialized!");
    
    public Uri RootUri => _rootUriInitializer.Value;
    
    public WebHostServerFixture()
    {
        _rootUriInitializer = new Lazy<Uri>(() => new Uri(StartAndGetRootUri()));
    }

    /// <summary>
    /// Open a Playwright session and navigate to root page.
    /// </summary>
    /// <param name="initScript">Optional JavaScript which is executed before any script of the page.</param>
    public Task<PlaywrightPageSession> StartPlaywrightSessionOnRootPageAsync(string? initScript = null)
        => StartPlaywrightSessionOnPageAsync(string.Empty, initScript);

    /// <summary>
    /// Open a Playwright session and navigate to the given page (relative to the root page).
    /// </summary>
    /// <param name="relativeUrl">The url to navigate to (relative to the root page).</param>
    /// <param name="initScript">Optional JavaScript which is executed before any script of the page.</param>
    public async Task<PlaywrightPageSession> StartPlaywrightSessionOnPageAsync(string relativeUrl, string? initScript = null)
    {
        _playwright ??= await Playwright.CreateAsync();
        _browser ??= await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions()
        {
            Headless = TestSettings.HEADLESS_MODE,
            SlowMo = TestSettings.SLOW_MODE_MILLISECONDS
        });
        
        var browserContext = await _browser.NewContextAsync();
        var page = await browserContext.NewPageAsync();
        if (!string.IsNullOrEmpty(initScript))
        {
            await page.AddInitScriptAsync(initScript);
        }
 
        // Set browser clock to backend clock
        await page.Clock.SetFixedTimeAsync(this.MockedStartTimestamp.UtcDateTime);
        await page.GotoAsync(new Uri(this.RootUri, relativeUrl).AbsoluteUri);
        
        return new PlaywrightPageSession(browserContext, page);
    }

    public void Reset()
    {
        this.UiOptions.TopicsPage.ProjectCategory = null;
        
        // We need this line to allow dynamic styles from PrimeVue during tests
        this.CspNonceGeneratorMock.GetNonceForCurrentScope().Returns("ui-test-nonce");
        
        if (_host == null) { return; }
        
        var fileBasedTimeTrackingRepositoryTestInterface = 
            _host!.Services.GetRequiredService<IFileBasedTimeTrackingRepositoryTestInterface>();
        fileBasedTimeTrackingRepositoryTestInterface.ResetRepository();
        
        this.TopicRepositoryMock.ClearSubstitute();
        this.TimeProviderMock.Reset();
    }

    private static void RunInBackgroundThread(Action action)
    {
        using var isDone = new ManualResetEvent(false);

        ExceptionDispatchInfo? edi = null;
        new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                edi = ExceptionDispatchInfo.Capture(ex);
            }

            // ReSharper disable once AccessToDisposedClosure
            isDone.Set();
            
        }).Start();

        if (!isDone.WaitOne(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException("Timed out waiting for: " + action);
        }

        if (edi != null)
        {
            throw edi.SourceException;
        }
    }

    private string StartAndGetRootUri()
    {
        // As the port is generated automatically, we can use IServerAddressesFeature to get the actual server URL
        _host = CreateWebHost();
        RunInBackgroundThread(_host.Start);
        return _host.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses.Single();
    }

    private IHost CreateWebHost()
    {
        if (this.ProgramStartupMethod == null)
        {
            throw new InvalidOperationException($"{nameof(ProgramStartupMethod)} not set!");
        }
        
        return this.ProgramStartupMethod(
            ["--environment", "IntegrationTests"], 
            webAppBuilder =>
            {
                var services = webAppBuilder.Services;
                
                services.AddFileBasedTimeTrackingRepositoryTestInterface();

                services.Replace(ServiceDescriptor.Singleton(TopicRepositoryMock));
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(TimeProviderMock));
                services.Replace(ServiceDescriptor.Singleton(ApplicationState));
                services.Replace(ServiceDescriptor.Singleton(UiOptions));
                services.Replace(ServiceDescriptor.Scoped<ICspNonceGenerator>(_ => CspNonceGeneratorMock));
            },
            loggerConfig =>
            {
                loggerConfig.WriteTo.Sink(new TestLoggerSink(this));
            });
    }

    [SuppressMessage("ReSharper", "AsyncVoidMethod")]
    public async void Dispose()
    {
        if (_host != null)
        {
            try
            {
                await _host.StopAsync();
                _host.Dispose();
            }
            catch
            {
                // Nothing to do...
            }
        }

        if (_browser != null)
        {
            try
            {
                await _browser.DisposeAsync();
            }
            catch
            {
                // Nothing to do...
            }
        }

        if (_playwright != null)
        {
            try
            {
                _playwright.Dispose();
            }
            catch (Exception)
            {
                // Nothing to do
            }
        }
    }
}