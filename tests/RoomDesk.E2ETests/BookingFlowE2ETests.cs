using Microsoft.Playwright;
using RoomDesk.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace RoomDesk.E2ETests;

public class BookingFlowE2ETests : E2ETestBase
{
    public BookingFlowE2ETests(PlaywrightAppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task SelectingRoomCard_UpdatesRoomDropdownAndCalculatesPrice()
    {
        await AppPage.OpenAsync();

        await AppPage.SelectRoomFromCatalogAsync("Room 102");
        await Expect(AppPage.RoomSelect).ToHaveValueAsync("2");

        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(5));
        await AppPage.CheckInInput.FillAsync(checkIn.ToString("yyyy-MM-dd"));
        await AppPage.CheckOutInput.FillAsync(checkIn.AddDays(3).ToString("yyyy-MM-dd"));
        await AppPage.GuestsInput.FillAsync("2");
        await AppPage.BreakfastCheckbox.CheckAsync();
        await AppPage.PromoInput.FillAsync("STAY15");
        await AppPage.CalculatePriceButton.ClickAsync();

        await Expect(AppPage.QuoteBox).ToBeVisibleAsync();
        await Expect(AppPage.QuoteNights).ToHaveTextAsync("3 nights");
        await Expect(AppPage.QuoteDiscount).ToContainTextAsync("STAY15 (15%)");
        await Expect(AppPage.QuoteTotal).ToHaveTextAsync("892.5 RON");

        // changing an input clears the stale price quote
        await AppPage.BreakfastCheckbox.UncheckAsync();
        await Expect(AppPage.QuoteBox).ToBeHiddenAsync();
    }

    [Fact]
    public async Task CreateBooking_ValidSubmission_ShowsConfirmationAndAddsBookingCard()
    {
        await AppPage.OpenAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(4));

        await AppPage.CreateBookingAsync(
            roomId: 2,
            guestName: "Mara Broscatan",
            guestEmail: "mara@example.com",
            checkIn: checkIn,
            checkOut: checkIn.AddDays(2),
            guests: 2,
            includeBreakfast: true);

        await Expect(AppPage.FormSuccess).ToBeVisibleAsync();
        await Expect(AppPage.FormSuccess).ToContainTextAsync("Total: 700 RON");
        await Expect(AppPage.BookingsCount).ToHaveTextAsync("1 booking");
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);
        await Expect(AppPage.BookingCards.First).ToContainTextAsync("Mara Broscatan");
        await Expect(AppPage.BookingCards.First).ToContainTextAsync("Confirmed");
        await Expect(AppPage.StatConfirmed).ToHaveTextAsync("1");
        await Expect(AppPage.StatRevenue).ToHaveTextAsync("700 RON");
        await Expect(AppPage.RoomAvailabilityBadge(2)).ToHaveTextAsync("Booked");
        await Expect(AppPage.RoomAvailabilityBadge(1)).ToHaveTextAsync("Available");
    }

    [Fact]
    public async Task CreateBooking_OverlappingDatesOnSameRoom_ShowsConflictAlert()
    {
        await AppPage.OpenAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(7));

        await AppPage.CreateBookingAsync(3, "First Guest", "first@test.com", checkIn, checkIn.AddDays(3), 2);
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);

        await AppPage.CreateBookingAsync(3, "Second Guest", "second@test.com", checkIn.AddDays(1), checkIn.AddDays(4), 1);

        await Expect(AppPage.FormError).ToBeVisibleAsync();
        await Expect(AppPage.FormError).ToContainTextAsync("already booked");
        await Expect(AppPage.BookingCards).ToHaveCountAsync(1);
    }

    [Theory]
    [InlineData(1, 3, "", "Guests must be between 1 and 1")]
    [InlineData(2, 1, "INVALID99", "Invalid promo code.")]
    public async Task CreateBooking_InvalidInput_ShowsValidationError(int roomId, int guests, string promo, string expectedError)
    {
        await AppPage.OpenAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(4));

        await AppPage.CreateBookingAsync(roomId, "Test User", "user@test.com", checkIn, checkIn.AddDays(2), guests, false, promo);

        await Expect(AppPage.FormError).ToBeVisibleAsync();
        await Expect(AppPage.FormError).ToContainTextAsync(expectedError);
        await Expect(AppPage.BookingCards).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData("M", "mara@student.upt.ro", "first and last name")]
    [InlineData("Mara", "mara@student.upt.ro", "first and last name")]
    [InlineData("Mara Broscatan", "mara@", "valid email address")]
    [InlineData("Mara Broscatan", "mara@yahoo", "valid email address")]
    public async Task CreateBooking_InvalidNameOrEmail_ShowsValidationError(string name, string email, string expectedError)
    {
        await AppPage.OpenAsync();
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(4));

        await AppPage.CreateBookingAsync(2, name, email, checkIn, checkIn.AddDays(2), 1);

        await Expect(AppPage.FormError).ToBeVisibleAsync();
        await Expect(AppPage.FormError).ToContainTextAsync(expectedError);
        await Expect(AppPage.BookingCards).ToHaveCountAsync(0);
    }
}
