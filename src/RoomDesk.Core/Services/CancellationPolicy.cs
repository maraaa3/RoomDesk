using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Models;

namespace RoomDesk.Core.Services;

public class CancellationPolicy
{
    public const int FreeCancellationMinHours = 48;
    public const decimal LateCancellationFeeRate = 0.30m;
    public static readonly TimeOnly CheckInHour = new(14, 0);

    public (decimal Fee, decimal Refund) Evaluate(Booking booking, DateTime now)
    {
        DateTime checkInDateTime = booking.CheckIn.ToDateTime(CheckInHour);

        if (now >= checkInDateTime)
            throw new InvalidCancellationException("Cannot cancel a booking at or after check-in time.");

        double hoursUntilCheckIn = (checkInDateTime - now).TotalHours;
        if (hoursUntilCheckIn >= FreeCancellationMinHours)
            return (0m, booking.TotalPrice);

        decimal fee = Math.Round(booking.TotalPrice * LateCancellationFeeRate, 2, MidpointRounding.AwayFromZero);
        decimal refund = booking.TotalPrice - fee;
        return (fee, refund);
    }
}
