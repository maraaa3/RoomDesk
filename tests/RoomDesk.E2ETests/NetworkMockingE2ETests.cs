using Microsoft.Playwright;
using RoomDesk.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace RoomDesk.E2ETests;

public class NetworkMockingE2ETests : E2ETestBase
{
    public NetworkMockingE2ETests(PlaywrightAppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task BookingsApiReturns500_DisplaysErrorStatusBanner()
    {
        // intercept the bookings request and simulate a 500 server error
        await Page.RouteAsync("**/api/bookings*", route => route.FulfillAsync(new()
        {
            Status = 500,
            ContentType = "application/json",
            Body = "{\"error\":\"Internal Server Error\"}"
        }));

        await AppPage.OpenAsync();

        await Expect(AppPage.BookingsStatus).ToBeVisibleAsync();
        await Expect(AppPage.BookingsStatus).ToHaveTextAsync("Error loading reservations. Please try again later.");
    }

    [Fact]
    public async Task SlowBookingsApi_ShowsLoadingStateBeforeRenderingResults()
    {
        // simulate a slow backend response so we can verify the loading message appears first
        await Page.RouteAsync("**/api/bookings*", async route =>
        {
            await Task.Delay(800);
            await route.FulfillAsync(new()
            {
                Status = 200,
                ContentType = "application/json",
                Body = "[]"
            });
        });

        await Page.GotoAsync(BaseUrl);

        await Expect(AppPage.BookingsStatus).ToHaveTextAsync("Loading reservations...");
        await Expect(AppPage.BookingsCount).ToHaveTextAsync("0 bookings");
    }
}
