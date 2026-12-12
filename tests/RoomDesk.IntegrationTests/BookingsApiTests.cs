using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using RoomDesk.Core.Models;

namespace RoomDesk.IntegrationTests;

// integration tests using WebApplicationFactory to test the real HTTP endpoints in memory
public class BookingsApiTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public BookingsApiTests(WebApplicationFactory<Program> factory)
    {
        // run the test host in "Testing" environment so /api/test/reset is enabled
        _client = factory.WithWebHostBuilder(b => b.UseEnvironment("Testing")).CreateClient();
    }

    // clear bookings before each test so tests do not affect each other
    public async Task InitializeAsync()
    {
        await _client.PostAsync("/api/test/reset", null);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetRooms_ReturnsFivePreloadedRooms()
    {
        var response = await _client.GetAsync("/api/rooms");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rooms = await response.Content.ReadFromJsonAsync<List<Room>>(JsonOptions);
        Assert.NotNull(rooms);
        Assert.Equal(5, rooms.Count);
    }

    [Fact]
    public async Task GetQuote_ValidRequestWithBreakfastAndPromo_ReturnsCalculatedPrice()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(5));
        var checkOut = checkIn.AddDays(3);

        var url = $"/api/quote?roomId=2&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests=2&includeBreakfast=true&promoCode=STAY15";
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<PriceQuote>(JsonOptions);
        Assert.NotNull(quote);
        Assert.Equal(3, quote.Nights);
        Assert.Equal(780m, quote.BaseAmount);       // 3 * 260
        Assert.Equal(270m, quote.BreakfastAmount);  // 3 * 2 * 45
        Assert.Equal(157.5m, quote.DiscountAmount); // 15% of 1050
        Assert.Equal(892.5m, quote.TotalPrice);
    }

    [Fact]
    public async Task GetQuote_UnknownRoom_Returns404()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        var checkOut = checkIn.AddDays(2);

        var response = await _client.GetAsync($"/api/quote?roomId=99&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests=1&includeBreakfast=false");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_ValidRequest_Returns201AndAppearsInList()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(4));
        var request = new BookingRequest(2, "Mara Broscatan", "mara@example.com", checkIn, checkIn.AddDays(2), 2, false);

        var createRes = await _client.PostAsJsonAsync("/api/bookings", request);

        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<Booking>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(BookingStatus.Confirmed, created.Status);
        Assert.Equal(520m, created.TotalPrice);

        var list = await _client.GetFromJsonAsync<List<Booking>>("/api/bookings", JsonOptions);
        Assert.NotNull(list);
        Assert.Single(list);
        Assert.Equal(created.ReferenceCode, list[0].ReferenceCode);
    }

    [Fact]
    public async Task CreateBooking_OverlappingDates_Returns409Conflict()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(6));
        var first = new BookingRequest(3, "Alex Marin", "alex@yahoo.com", checkIn, checkIn.AddDays(3), 2, false);
        var overlapping = new BookingRequest(3, "Ioana Stan", "ioana@outlook.com", checkIn.AddDays(1), checkIn.AddDays(4), 1, false);

        var res1 = await _client.PostAsJsonAsync("/api/bookings", first);
        var res2 = await _client.PostAsJsonAsync("/api/bookings", overlapping);

        Assert.Equal(HttpStatusCode.Created, res1.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, res2.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_InvalidGuestsExceedingCapacity_Returns400BadRequest()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(4));
        // Room 1 is Standard Single (max 1 guest)
        var invalid = new BookingRequest(1, "Alex Marin", "alex@yahoo.com", checkIn, checkIn.AddDays(2), 3, false);

        var res = await _client.PostAsJsonAsync("/api/bookings", invalid);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task CancelBooking_MoreThan48HoursAhead_ReturnsFullRefundAndUpdatesFilter()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var createRes = await _client.PostAsJsonAsync("/api/bookings",
            new BookingRequest(1, "Mara Broscatan", "mara@student.upt.ro", checkIn, checkIn.AddDays(2), 1, false));
        var created = await createRes.Content.ReadFromJsonAsync<Booking>(JsonOptions);
        Assert.NotNull(created);

        var cancelRes = await _client.PostAsync($"/api/bookings/{created.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);

        var result = await cancelRes.Content.ReadFromJsonAsync<CancellationResult>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(0m, result.CancellationFee);
        Assert.Equal(created.TotalPrice, result.RefundAmount);

        var confirmedOnly = await _client.GetFromJsonAsync<List<Booking>>("/api/bookings?status=Confirmed", JsonOptions);
        var cancelledOnly = await _client.GetFromJsonAsync<List<Booking>>("/api/bookings?status=Cancelled", JsonOptions);
        Assert.Empty(confirmedOnly!);
        Assert.Single(cancelledOnly!);
    }

    [Fact]
    public async Task CancelBooking_UnknownId_Returns404()
    {
        var res = await _client.PostAsync("/api/bookings/9999/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task GetRoomAvailability_ReflectsBookedAndFreeRooms()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(8));
        var checkOut = checkIn.AddDays(2);
        await _client.PostAsJsonAsync("/api/bookings",
            new BookingRequest(2, "Alex Marin", "alex@yahoo.com", checkIn, checkOut, 2, false));

        var res = await _client.GetAsync($"/api/rooms/availability?checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var list = await res.Content.ReadFromJsonAsync<List<RoomAvailability>>(JsonOptions);
        Assert.NotNull(list);
        Assert.False(list.Single(x => x.Room.Id == 2).IsAvailable);
        Assert.True(list.Single(x => x.Room.Id == 1).IsAvailable);
    }

    [Fact]
    public async Task GetSummary_ReturnsCountsAndRevenue()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.Today.AddDays(5));
        await _client.PostAsJsonAsync("/api/bookings",
            new BookingRequest(1, "Alex Marin", "alex@yahoo.com", checkIn, checkIn.AddDays(2), 1, false));

        var summary = await _client.GetFromJsonAsync<BookingSummary>("/api/summary", JsonOptions);

        Assert.NotNull(summary);
        Assert.Equal(1, summary.ConfirmedCount);
        Assert.Equal(0, summary.CancelledCount);
        Assert.Equal(360m, summary.ConfirmedRevenue);
    }
}
