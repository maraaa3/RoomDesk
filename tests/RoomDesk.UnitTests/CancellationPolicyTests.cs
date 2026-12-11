using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Models;
using RoomDesk.Core.Services;

namespace RoomDesk.UnitTests;

public class CancellationPolicyTests
{
    private readonly CancellationPolicy _policy = new();

    private static Booking CreateBooking(DateOnly checkIn, decimal totalPrice = 500m) => new()
    {
        Id = 1,
        ReferenceCode = "RD-20260601-1001",
        CheckIn = checkIn,
        CheckOut = checkIn.AddDays(2),
        TotalPrice = totalPrice
    };

    [Fact]
    public void Evaluate_Exactly48HoursBeforeCheckIn_IsFreeCancellation()
    {
        var booking = CreateBooking(new DateOnly(2026, 6, 10), 500m);
        // check-in is 2026-06-10 14:00 -> exactly 48h earlier is 2026-06-08 14:00
        var now = new DateTime(2026, 6, 8, 14, 0, 0);

        var (fee, refund) = _policy.Evaluate(booking, now);

        Assert.Equal(0m, fee);
        Assert.Equal(500m, refund);
    }

    [Fact]
    public void Evaluate_MoreThan48HoursBeforeCheckIn_IsFreeCancellation()
    {
        var booking = CreateBooking(new DateOnly(2026, 6, 10), 420m);
        var now = new DateTime(2026, 6, 5, 10, 0, 0);

        var (fee, refund) = _policy.Evaluate(booking, now);

        Assert.Equal(0m, fee);
        Assert.Equal(420m, refund);
    }

    [Fact]
    public void Evaluate_JustUnder48HoursBeforeCheckIn_Charges30PercentFee()
    {
        var booking = CreateBooking(new DateOnly(2026, 6, 10), 500m);
        // 47h 59m before check-in -> late cancellation boundary
        var now = new DateTime(2026, 6, 8, 14, 1, 0);

        var (fee, refund) = _policy.Evaluate(booking, now);

        Assert.Equal(150m, fee);
        Assert.Equal(350m, refund);
    }

    [Fact]
    public void Evaluate_AtExactCheckInTime_ThrowsInvalidCancellationException()
    {
        var booking = CreateBooking(new DateOnly(2026, 6, 10), 500m);
        var checkInTime = new DateTime(2026, 6, 10, 14, 0, 0);

        Assert.Throws<InvalidCancellationException>(() => _policy.Evaluate(booking, checkInTime));
    }

    [Fact]
    public void Evaluate_AfterCheckInTime_ThrowsInvalidCancellationException()
    {
        var booking = CreateBooking(new DateOnly(2026, 6, 10), 500m);
        var afterCheckIn = new DateTime(2026, 6, 11, 9, 0, 0);

        Assert.Throws<InvalidCancellationException>(() => _policy.Evaluate(booking, afterCheckIn));
    }
}
