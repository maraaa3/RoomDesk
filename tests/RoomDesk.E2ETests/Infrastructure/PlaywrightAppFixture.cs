using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using RoomDesk.Core.Interfaces;

namespace RoomDesk.E2ETests.Infrastructure;

// starts the web app and one shared Playwright browser instance once for all E2E tests
public class PlaywrightAppFixture : IAsyncLifetime
{
    private WebApplication _app = null!;
    public string BaseUrl { get; private set; } = null!;
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // pick any free local port so tests never collide with another running server
        int port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";

        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        _app = RoomDeskAppFactory.CreateApp(["--urls", BaseUrl, "--environment", "Testing"], webRoot);
        await _app.StartAsync();

        // supports switching browsers via BROWSER=chromium or BROWSER=firefox
        var browserName = (Environment.GetEnvironmentVariable("BROWSER") ?? "chromium").ToLowerInvariant();
        var exitCode = Microsoft.Playwright.Program.Main(["install", browserName]);
        if (exitCode != 0)
            throw new InvalidOperationException($"Playwright browser install failed for '{browserName}' (exit code {exitCode}).");

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();

        var launchOptions = new BrowserTypeLaunchOptions
        {
            Headless = Environment.GetEnvironmentVariable("HEADED") != "1",
            SlowMo = float.TryParse(Environment.GetEnvironmentVariable("SLOWMO"), out var slowMo) ? slowMo : 0
        };

        IBrowserType browserType = browserName switch
        {
            "firefox" => Playwright.Firefox,
            "webkit" => Playwright.Webkit,
            _ => Playwright.Chromium
        };

        Browser = await browserType.LaunchAsync(launchOptions);
    }

    public void ResetState()
    {
        var repo = _app.Services.GetRequiredService<IBookingRepository>();
        repo.Clear();
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        Playwright?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    // opens a temporary socket on port 0 so the OS assigns an unused port
    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

[CollectionDefinition("PlaywrightApp")]
public class PlaywrightAppCollection : ICollectionFixture<PlaywrightAppFixture>
{
}
