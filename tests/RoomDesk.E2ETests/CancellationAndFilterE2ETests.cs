using Microsoft.Playwright;
using RoomDesk.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace RoomDesk.E2ETests;

public class CancellationAndFilterE2ETests : E2ETestBase
{
    public CancellationAndFilterE2ETests(PlaywrightAppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task CancelBooking_DismissConfirmDialog_KeepsBookingConfirmed()
    {
        await AppPage.OpenAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        await AppPage.CreateBookingAsync(1, "Elena Pop", "elena@test.com", checkIn, checkIn.AddDays(2), 1);
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);

        // capture dialog details and click Cancel (Dismiss)
        string? dialogType = null;
        string? dialogMessage = null;
        Page.Dialog += async (_, dialog) =>
        {
            dialogType = dialog.Type;
            dialogMessage = dialog.Message;
            await dialog.DismissAsync();
        };

        await AppPage.BookingCards.First.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        Assert.Equal(DialogType.Confirm, dialogType);
        Assert.Contains("Are you sure you want to cancel booking", dialogMessage);
        await Expect(AppPage.BookingCards.First).ToContainTextAsync("Confirmed");
    }

    [Fact]
    public async Task CancelBooking_AcceptConfirmDialog_UpdatesStatusAndFilterWorks()
    {
        await AppPage.OpenAsync();
        var checkIn1 = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var checkIn2 = DateOnly.FromDateTime(DateTime.Today.AddDays(15));

        await AppPage.CreateBookingAsync(1, "Elena Pop", "elena@test.com", checkIn1, checkIn1.AddDays(2), 1);
        await AppPage.CreateBookingAsync(2, "Dan Ionescu", "dan@test.com", checkIn2, checkIn2.AddDays(2), 2);
        await Expect(AppPage.BookingCards).ToHaveCountAsync(2);

        // accept the browser confirm dialog so the cancellation proceeds
        Page.Dialog += async (_, dialog) => await dialog.AcceptAsync();

        var elenaCard = AppPage.BookingCards.Filter(new() { HasText = "Elena Pop" });
        await elenaCard.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        await Expect(AppPage.BookingsStatus).ToContainTextAsync("cancelled");
        await Expect(elenaCard).ToContainTextAsync("Cancelled");
        await Expect(AppPage.StatConfirmed).ToHaveTextAsync("1");
        await Expect(AppPage.StatCancelled).ToHaveTextAsync("1");

        // filter by Confirmed only -> only Dan remains visible
        await AppPage.FilterStatusSelect.SelectOptionAsync("Confirmed");
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);
        await Expect(AppPage.BookingCards.First).ToContainTextAsync("Dan Ionescu");

        // filter by Cancelled only -> only Elena remains visible
        await AppPage.FilterStatusSelect.SelectOptionAsync("Cancelled");
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);
        await Expect(AppPage.BookingCards.First).ToContainTextAsync("Elena Pop");
    }
}
