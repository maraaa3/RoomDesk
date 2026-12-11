using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using RoomDesk.Core.Interfaces;

namespace RoomDesk.E2ETests.Infrastructure;

public class PlaywrightAppFixture : IAsyncLifetime
{
    private WebApplication _app = null!;
    public string BaseUrl { get; private set; } = null!;
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        int port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";

        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        _app = RoomDeskAppFactory.CreateApp(["--urls", BaseUrl, "--environment", "Testing"], webRoot);
        await _app.StartAsync();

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
