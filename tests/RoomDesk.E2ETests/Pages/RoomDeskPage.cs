using Microsoft.Playwright;

namespace RoomDesk.E2ETests.Pages;

// Page Object Model for the RoomDesk page so tests stay readable and locators live in one place
public class RoomDeskPage
{
    private readonly IPage _page;
    private readonly string _baseUrl;

    public RoomDeskPage(IPage page, string baseUrl)
    {
        _page = page;
        _baseUrl = baseUrl;
    }

    // page locators (Exact = true on Room avoids matching "Filter by room")
    public ILocator RoomItems => _page.GetByTestId("rooms-list").Locator(".room-item");
    public ILocator RoomSelect => _page.GetByLabel("Room", new() { Exact = true });
    public ILocator CheckInInput => _page.GetByLabel("Check-in");
    public ILocator CheckOutInput => _page.GetByLabel("Check-out");
    public ILocator GuestsInput => _page.GetByLabel("Guests");
    public ILocator GuestNameInput => _page.GetByLabel("Guest name");
    public ILocator GuestEmailInput => _page.GetByLabel("Email");
    public ILocator BreakfastCheckbox => _page.GetByLabel("Include breakfast");
    public ILocator PromoInput => _page.GetByLabel("Promo code");
    public ILocator CalculatePriceButton => _page.GetByRole(AriaRole.Button, new() { Name = "Calculate price" });
    public ILocator ConfirmBookingButton => _page.GetByRole(AriaRole.Button, new() { Name = "Confirm booking" });

    public ILocator QuoteBox => _page.GetByTestId("quote-box");
    public ILocator QuoteNights => _page.GetByTestId("quote-nights");
    public ILocator QuoteDiscount => _page.GetByTestId("quote-discount");
    public ILocator QuoteTotal => _page.GetByTestId("quote-total");

    public ILocator FormError => _page.GetByTestId("form-error");
    public ILocator FormSuccess => _page.GetByTestId("form-success");

    public ILocator FilterRoomSelect => _page.GetByLabel("Filter by room");
    public ILocator FilterStatusSelect => _page.GetByLabel("Filter by status");
    public ILocator BookingsCount => _page.GetByTestId("bookings-count");
    public ILocator BookingsStatus => _page.GetByTestId("bookings-status");
    public ILocator BookingCards => _page.GetByTestId("booking-card");

    public ILocator StatConfirmed => _page.GetByTestId("stat-confirmed");
    public ILocator StatCancelled => _page.GetByTestId("stat-cancelled");
    public ILocator StatRevenue => _page.GetByTestId("stat-revenue");
    public ILocator RoomAvailabilityBadge(int roomId) => _page.GetByTestId($"room-avail-{roomId}");

    // user actions
    public async Task OpenAsync()
    {
        await _page.GotoAsync(_baseUrl);
        await Assertions.Expect(RoomItems).ToHaveCountAsync(5);
    }

    public async Task SelectRoomFromCatalogAsync(string roomNamePart)
    {
        var card = RoomItems.Filter(new() { HasText = roomNamePart });
        await card.GetByRole(AriaRole.Button, new() { Name = "Select" }).ClickAsync();
    }

    public async Task FillStayDetailsAsync(
        int roomId,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests,
        bool includeBreakfast = false,
        string? promoCode = null)
    {
        await RoomSelect.SelectOptionAsync(roomId.ToString());
        await CheckInInput.FillAsync(checkIn.ToString("yyyy-MM-dd"));
        await CheckOutInput.FillAsync(checkOut.ToString("yyyy-MM-dd"));
        await GuestsInput.FillAsync(guests.ToString());
        await BreakfastCheckbox.SetCheckedAsync(includeBreakfast);
        await PromoInput.FillAsync(promoCode ?? string.Empty);
    }

    public async Task CreateBookingAsync(
        int roomId,
        string guestName,
        string guestEmail,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests = 1,
        bool includeBreakfast = false,
        string? promoCode = null)
    {
        await FillStayDetailsAsync(roomId, checkIn, checkOut, guests, includeBreakfast, promoCode);
        await GuestNameInput.FillAsync(guestName);
        await GuestEmailInput.FillAsync(guestEmail);
        await ConfirmBookingButton.ClickAsync();
    }
}
