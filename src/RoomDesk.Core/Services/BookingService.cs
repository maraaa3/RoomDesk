using System.Text.RegularExpressions;
using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Interfaces;
using RoomDesk.Core.Models;

namespace RoomDesk.Core.Services;

public class BookingService
{
    public const int MaxPaymentAttempts = 2;

    // basic email pattern requiring user@domain.tld (e.g. name@yahoo.com, mara@student.upt.ro)
    private static readonly Regex EmailPattern = new(
        @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9-]+(\.[a-zA-Z0-9-]+)*\.[a-zA-Z]{2,}$",
        RegexOptions.Compiled);

    // each name part must have at least 2 letters (supports hyphens/apostrophes and Romanian diacritics)
    private static readonly Regex NamePartPattern = new(
        @"^[\p{L}][\p{L}'-]{1,}$",
        RegexOptions.Compiled);

    private readonly IRoomRepository _roomRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IPaymentService _paymentService;
    private readonly INotificationService _notificationService;
    private readonly IClock _clock;
    private readonly PriceCalculator _priceCalculator;
    private readonly CancellationPolicy _cancellationPolicy;

    // dependencies are injected through the constructor so we can replace them with stubs or mocks in tests
    public BookingService(
        IRoomRepository roomRepository,
        IBookingRepository bookingRepository,
        IPaymentService paymentService,
        INotificationService notificationService,
        IClock clock,
        PriceCalculator? priceCalculator = null,
        CancellationPolicy? cancellationPolicy = null)
    {
        _roomRepository = roomRepository;
        _bookingRepository = bookingRepository;
        _paymentService = paymentService;
        _notificationService = notificationService;
        _clock = clock;
        _priceCalculator = priceCalculator ?? new PriceCalculator();
        _cancellationPolicy = cancellationPolicy ?? new CancellationPolicy();
    }

    public IReadOnlyList<Room> GetRooms() => _roomRepository.GetAll();

    public IReadOnlyList<RoomAvailability> GetRoomAvailability(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
            throw new BookingValidationException("Check-out date must be after check-in date.");

        var rooms = _roomRepository.GetAll();
        var confirmed = _bookingRepository.GetAll()
            .Where(b => b.Status == BookingStatus.Confirmed)
            .ToList();

        // a room is unavailable if any confirmed booking overlaps the requested interval
        return rooms.Select(room =>
        {
            bool booked = confirmed.Any(b =>
                b.RoomId == room.Id &&
                b.CheckIn < checkOut &&
                checkIn < b.CheckOut);
            return new RoomAvailability(room, !booked);
        }).ToList();
    }

    public BookingSummary GetSummary()
    {
        var all = _bookingRepository.GetAll();
        int confirmedCount = all.Count(b => b.Status == BookingStatus.Confirmed);
        int cancelledCount = all.Count(b => b.Status == BookingStatus.Cancelled);
        decimal confirmedRevenue = all
            .Where(b => b.Status == BookingStatus.Confirmed)
            .Sum(b => b.TotalPrice);
        decimal feesCollected = all
            .Where(b => b.Status == BookingStatus.Cancelled)
            .Sum(b => b.CancellationFee);

        return new BookingSummary(all.Count, confirmedCount, cancelledCount, confirmedRevenue, feesCollected);
    }

    public IReadOnlyList<Booking> GetBookings(int? roomId = null, BookingStatus? status = null)
    {
        IEnumerable<Booking> query = _bookingRepository.GetAll();

        if (roomId.HasValue)
            query = query.Where(b => b.RoomId == roomId.Value);

        if (status.HasValue)
            query = query.Where(b => b.Status == status.Value);

        return query.OrderBy(b => b.CheckIn).ThenBy(b => b.Id).ToList();
    }

    public PriceQuote GetPriceQuote(
        int roomId,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests,
        bool includeBreakfast,
        string? promoCode)
    {
        var room = _roomRepository.GetById(roomId) ?? throw new RoomNotFoundException(roomId);
        var today = DateOnly.FromDateTime(_clock.Now);
        return _priceCalculator.Calculate(room, checkIn, checkOut, guests, includeBreakfast, promoCode, today);
    }

    public Booking CreateBooking(BookingRequest request)
    {
        var normalizedName = NormalizeSpaces(request.GuestName);
        if (!IsValidFullName(normalizedName))
            throw new BookingValidationException("Please enter both first and last name (at least 2 letters each).");

        var normalizedEmail = (request.GuestEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (!EmailPattern.IsMatch(normalizedEmail))
            throw new BookingValidationException("Please enter a valid email address (e.g. name@domain.com).");

        var room = _roomRepository.GetById(request.RoomId)
            ?? throw new RoomNotFoundException(request.RoomId);

        var now = _clock.Now;
        var today = DateOnly.FromDateTime(now);
        var quote = _priceCalculator.Calculate(
            room,
            request.CheckIn,
            request.CheckOut,
            request.Guests,
            request.IncludeBreakfast,
            request.PromoCode,
            today);

        // check overlap with existing confirmed bookings (same-day checkout/checkin is allowed)
        var existingBookings = _bookingRepository.GetByRoom(room.Id);
        bool hasConflict = existingBookings.Any(b =>
            b.Status == BookingStatus.Confirmed &&
            b.CheckIn < request.CheckOut &&
            request.CheckIn < b.CheckOut);

        if (hasConflict)
            throw new RoomUnavailableException($"Room '{room.Name}' is already booked for the selected dates.");

        string referenceCode = $"RD-{now:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

        // attempt payment with one retry on transient failure
        bool paid = false;
        for (int attempt = 1; attempt <= MaxPaymentAttempts; attempt++)
        {
            if (_paymentService.Charge(normalizedEmail, quote.TotalPrice, referenceCode))
            {
                paid = true;
                break;
            }
        }

        if (!paid)
            throw new PaymentFailedException("Payment could not be processed. Please try again.");

        var booking = new Booking
        {
            ReferenceCode = referenceCode,
            RoomId = room.Id,
            RoomName = room.Name,
            GuestName = normalizedName,
            GuestEmail = normalizedEmail,
            CheckIn = request.CheckIn,
            CheckOut = request.CheckOut,
            Guests = request.Guests,
            IncludeBreakfast = request.IncludeBreakfast,
            AppliedDiscount = quote.AppliedDiscount,
            BaseAmount = quote.BaseAmount,
            BreakfastAmount = quote.BreakfastAmount,
            DiscountAmount = quote.DiscountAmount,
            TotalPrice = quote.TotalPrice,
            Status = BookingStatus.Confirmed,
            CreatedAt = now
        };

        var saved = _bookingRepository.Add(booking);

        // confirmation email is best-effort so an SMTP issue doesn't fail a paid booking
        try
        {
            _notificationService.SendBookingConfirmation(saved);
        }
        catch
        {
            // ignored intentionally
        }

        return saved;
    }

    public CancellationResult CancelBooking(int bookingId)
    {
        var booking = _bookingRepository.GetById(bookingId)
            ?? throw new BookingNotFoundException(bookingId);

        if (booking.Status == BookingStatus.Cancelled)
            throw new InvalidCancellationException("Booking is already cancelled.");

        var now = _clock.Now;
        var (fee, refund) = _cancellationPolicy.Evaluate(booking, now);

        // refund first, then mark booking as cancelled, then send notification email
        if (refund > 0m)
        {
            bool refunded = _paymentService.Refund(booking.GuestEmail, refund, booking.ReferenceCode);
            if (!refunded)
                throw new PaymentFailedException("Refund could not be processed.");
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.CancellationFee = fee;
        booking.RefundAmount = refund;
        _bookingRepository.Update(booking);

        // notification failure should not undo an already processed cancellation
        try
        {
            _notificationService.SendCancellationNotice(booking, refund);
        }
        catch
        {
            // ignored intentionally
        }

        return new CancellationResult(booking.Id, booking.ReferenceCode, fee, refund);
    }

    private static string NormalizeSpaces(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return string.Join(' ', value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // require at least two words (first + last name), letters only
    private static bool IsValidFullName(string normalizedName)
    {
        if (string.IsNullOrEmpty(normalizedName)) return false;
        var parts = normalizedName.Split(' ');
        return parts.Length >= 2 && parts.All(part => NamePartPattern.IsMatch(part));
    }
}
