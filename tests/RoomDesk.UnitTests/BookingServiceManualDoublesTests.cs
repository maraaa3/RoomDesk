using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Infrastructure;
using RoomDesk.Core.Models;
using RoomDesk.Core.Services;
using RoomDesk.UnitTests.TestDoubles;

namespace RoomDesk.UnitTests;

public class BookingServiceManualDoublesTests
{
    private readonly InMemoryRoomRepository _roomRepo = new();
    private readonly FakeBookingRepository _bookingRepo = new();
    private readonly PaymentServiceStub _paymentStub = new();
    private readonly NotificationServiceSpy _notificationSpy = new();
    private readonly FixedClockStub _clockStub = new(new DateTime(2026, 6, 1, 10, 0, 0));

    private BookingService CreateService() =>
        new(_roomRepo, _bookingRepo, _paymentStub, _notificationSpy, _clockStub);

    [Fact]
    public void CreateBooking_ValidRequest_SavesBookingChargesAndSendsConfirmation()
    {
        var service = CreateService();
        var request = new BookingRequest(
            RoomId: 2,
            GuestName: "Mara Broscatan",
            GuestEmail: "mara@example.com",
            CheckIn: new DateOnly(2026, 6, 5),
            CheckOut: new DateOnly(2026, 6, 7),
            Guests: 2,
            IncludeBreakfast: true);

        var booking = service.CreateBooking(request);

        Assert.Equal(1, booking.Id);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(700m, booking.TotalPrice); // 2*260 + 2*2*45 = 520 + 180
        Assert.Equal(1, _paymentStub.ChargeCallCount);
        Assert.Single(_notificationSpy.ConfirmationsSent);
        Assert.Single(_bookingRepo.GetAll());
    }

    [Fact]
    public void CreateBooking_OverlappingDatesOnSameRoom_ThrowsRoomUnavailableException()
    {
        var service = CreateService();
        service.CreateBooking(new BookingRequest(2, "Guest One", "g1@test.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 14), 2, false));

        var overlapping = new BookingRequest(2, "Guest Two", "g2@test.com", new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 15), 1, false);

        Assert.Throws<RoomUnavailableException>(() => service.CreateBooking(overlapping));
        Assert.Single(_bookingRepo.GetAll());
    }

    [Fact]
    public void CreateBooking_BackToBackCheckOutEqualsCheckIn_IsAllowed()
    {
        var service = CreateService();
        service.CreateBooking(new BookingRequest(2, "Guest One", "g1@test.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 2, false));

        var nextGuest = new BookingRequest(2, "Guest Two", "g2@test.com", new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 14), 2, false);
        var saved = service.CreateBooking(nextGuest);

        Assert.Equal(2, saved.Id);
        Assert.Equal(2, _bookingRepo.GetAll().Count);
    }

    [Fact]
    public void CreateBooking_SameDatesAfterPreviousBookingCancelled_IsAllowed()
    {
        var service = CreateService();
        var first = service.CreateBooking(new BookingRequest(2, "Guest One", "g1@test.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 2, false));
        service.CancelBooking(first.Id);

        var second = service.CreateBooking(new BookingRequest(2, "Guest Two", "g2@test.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 2, false));

        Assert.Equal(BookingStatus.Confirmed, second.Status);
    }

    [Fact]
    public void CancelBooking_LateCancellationUsingClockStub_Applies30PercentFeeAndNotifies()
    {
        var service = CreateService();
        var booking = service.CreateBooking(new BookingRequest(1, "Alex Marin", "alex@yahoo.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 1, false));
        // advance clock to 24h before check-in (14:00 on June 10 -> June 9 14:00)
        _clockStub.Now = new DateTime(2026, 6, 9, 14, 0, 0);

        var result = service.CancelBooking(booking.Id);

        Assert.Equal(108m, result.CancellationFee); // 30% of 360
        Assert.Equal(252m, result.RefundAmount);
        Assert.Equal(1, _paymentStub.RefundCallCount);
        Assert.Equal(252m, _paymentStub.LastRefundedAmount);
        Assert.Single(_notificationSpy.CancellationsSent);
    }

    [Fact]
    public void GetRoomAvailability_MarksOverlappingRoomUnavailableAndOthersAvailable()
    {
        var service = CreateService();
        service.CreateBooking(new BookingRequest(2, "Alex Marin", "alex@yahoo.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 13), 2, false));

        var availability = service.GetRoomAvailability(new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 14));

        Assert.Equal(5, availability.Count);
        Assert.False(availability.Single(a => a.Room.Id == 2).IsAvailable);
        Assert.True(availability.Single(a => a.Room.Id == 1).IsAvailable);
    }

    [Fact]
    public void GetRoomAvailability_CheckOutNotAfterCheckIn_ThrowsValidationException()
    {
        var service = CreateService();

        Assert.Throws<BookingValidationException>(() =>
            service.GetRoomAvailability(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 10)));
    }

    [Fact]
    public void GetSummary_ComputesConfirmedCancelledRevenueAndCancellationFees()
    {
        var service = CreateService();
        var b1 = service.CreateBooking(new BookingRequest(1, "Alex Marin", "alex@yahoo.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 1, false));
        service.CreateBooking(new BookingRequest(2, "Ioana Stan", "ioana@outlook.com", new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 12), 2, false));

        // cancel b1 late (24h before check-in) so 30% fee is collected
        _clockStub.Now = new DateTime(2026, 6, 9, 14, 0, 0);
        service.CancelBooking(b1.Id);

        var summary = service.GetSummary();

        Assert.Equal(2, summary.TotalBookings);
        Assert.Equal(1, summary.ConfirmedCount);
        Assert.Equal(1, summary.CancelledCount);
        Assert.Equal(520m, summary.ConfirmedRevenue);
        Assert.Equal(108m, summary.CancellationFeesCollected);
    }
}
