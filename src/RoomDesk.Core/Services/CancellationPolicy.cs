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
        // standard check-in starts at 14:00 on the check-in date
        DateTime checkInDateTime = booking.CheckIn.ToDateTime(CheckInHour);

        if (now >= checkInDateTime)
            throw new InvalidCancellationException("Cannot cancel a booking at or after check-in time.");

        // free cancellation if there are at least 48 hours left before check-in
        double hoursUntilCheckIn = (checkInDateTime - now).TotalHours;
        if (hoursUntilCheckIn >= FreeCancellationMinHours)
            return (0m, booking.TotalPrice);

        // otherwise keep a 30% late cancellation fee and refund the rest
        decimal fee = Math.Round(booking.TotalPrice * LateCancellationFeeRate, 2, MidpointRounding.AwayFromZero);
        decimal refund = booking.TotalPrice - fee;
        return (fee, refund);
    }
}
