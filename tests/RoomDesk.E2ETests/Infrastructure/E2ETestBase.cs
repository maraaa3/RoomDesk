using Microsoft.Playwright;
using RoomDesk.E2ETests.Pages;

namespace RoomDesk.E2ETests.Infrastructure;

[Collection("PlaywrightApp")]
public abstract class E2ETestBase : IAsyncLifetime
{
    private readonly PlaywrightAppFixture _fixture;
    private readonly bool _tracing = Environment.GetEnvironmentVariable("TRACE") == "1";

    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;
    protected RoomDeskPage AppPage { get; private set; } = null!;
    protected string BaseUrl => _fixture.BaseUrl;

    protected E2ETestBase(PlaywrightAppFixture fixture)
    {
        _fixture = fixture;
    }

    public virtual async Task InitializeAsync()
    {
        // reset in-memory bookings and open a fresh incognito browser context for every test
        _fixture.ResetState();

        Context = await _fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 850 }
        });

        Context.SetDefaultTimeout(10_000);
        Assertions.SetDefaultExpectTimeout(5_000);

        if (_tracing)
        {
            await Context.Tracing.StartAsync(new TracingStartOptions
            {
                Screenshots = true,
                Snapshots = true,
                Sources = true
            });
        }

        Page = await Context.NewPageAsync();
        AppPage = new RoomDeskPage(Page, BaseUrl);
    }

    public virtual async Task DisposeAsync()
    {
        if (_tracing)
        {
            Directory.CreateDirectory("traces");
            await Context.Tracing.StopAsync(new TracingStopOptions
            {
                Path = Path.Combine("traces", $"{GetType().Name}-{DateTime.Now:HHmmss-fff}.zip")
            });
        }

        await Context.CloseAsync();
    }
}
