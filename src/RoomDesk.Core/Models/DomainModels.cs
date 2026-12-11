namespace RoomDesk.Core.Models;

public enum RoomType
{
    Standard,
    Double,
    Suite
}

public enum BookingStatus
{
    Confirmed,
    Cancelled
}

public class Room
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public RoomType Type { get; init; }
    public decimal PricePerNight { get; init; }
    public int MaxGuests { get; init; }
    public string Description { get; init; } = string.Empty;
}

public class Booking
{
    public int Id { get; set; }
    public string ReferenceCode { get; init; } = string.Empty;
    public int RoomId { get; init; }
    public string RoomName { get; init; } = string.Empty;
    public string GuestName { get; init; } = string.Empty;
    public string GuestEmail { get; init; } = string.Empty;
    public DateOnly CheckIn { get; init; }
    public DateOnly CheckOut { get; init; }
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
    public int Guests { get; init; }
    public bool IncludeBreakfast { get; init; }
    public string? AppliedDiscount { get; init; }
    public decimal BaseAmount { get; init; }
    public decimal BreakfastAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TotalPrice { get; init; }
    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;
    public DateTime CreatedAt { get; init; }
    public DateTime? CancelledAt { get; set; }
    public decimal CancellationFee { get; set; }
    public decimal RefundAmount { get; set; }
}

public record BookingRequest(
    int RoomId,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests,
    bool IncludeBreakfast,
    string? PromoCode = null);

public record PriceQuote(
    int Nights,
    decimal BaseAmount,
    decimal BreakfastAmount,
    decimal DiscountAmount,
    decimal TotalPrice,
    string? AppliedDiscount);

public record CancellationResult(
    int BookingId,
    string ReferenceCode,
    decimal CancellationFee,
    decimal RefundAmount);

public record RoomAvailability(
    Room Room,
    bool IsAvailable);

public record BookingSummary(
    int TotalBookings,
    int ConfirmedCount,
    int CancelledCount,
    decimal ConfirmedRevenue,
    decimal CancellationFeesCollected);
