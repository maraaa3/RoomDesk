using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Models;

namespace RoomDesk.Core.Services;

public class PriceCalculator
{
    public const int MinNights = 1;
    public const int MaxNights = 30;
    public const decimal BreakfastPricePerGuestPerNight = 45m;
    public const int EarlyBirdMinDays = 14;
    public const decimal EarlyBirdRate = 0.10m;
    public const decimal WelcomePromoRate = 0.10m;
    public const decimal Stay15PromoRate = 0.15m;
    public const int Stay15MinNights = 3;

    public PriceQuote Calculate(
        Room room,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests,
        bool includeBreakfast,
        string? promoCode,
        DateOnly today)
    {
        if (checkIn < today)
            throw new BookingValidationException("Check-in date cannot be in the past.");

        int nights = checkOut.DayNumber - checkIn.DayNumber;
        if (nights < MinNights)
            throw new BookingValidationException("Check-out date must be after check-in date.");

        if (nights > MaxNights)
            throw new BookingValidationException($"Stay cannot exceed {MaxNights} nights.");

        if (guests < 1 || guests > room.MaxGuests)
            throw new BookingValidationException($"Guests must be between 1 and {room.MaxGuests} for this room.");

        decimal baseAmount = room.PricePerNight * nights;
        decimal breakfastAmount = includeBreakfast
            ? BreakfastPricePerGuestPerNight * guests * nights
            : 0m;

        decimal subtotal = baseAmount + breakfastAmount;

        // check early-bird eligibility (>= 14 days ahead)
        int daysAhead = checkIn.DayNumber - today.DayNumber;
        decimal bestRate = 0m;
        string? appliedDiscount = null;

        if (daysAhead >= EarlyBirdMinDays)
        {
            bestRate = EarlyBirdRate;
            appliedDiscount = "Early-Bird (10%)";
        }

        // evaluate optional promo code; highest single discount applies (non-stackable)
        if (!string.IsNullOrWhiteSpace(promoCode))
        {
            var code = promoCode.Trim().ToUpperInvariant();
            decimal promoRate;
            string promoLabel;

            if (code == "WELCOME10")
            {
                promoRate = WelcomePromoRate;
                promoLabel = "Promo WELCOME10 (10%)";
            }
            else if (code == "STAY15")
            {
                if (nights < Stay15MinNights)
                    throw new BookingValidationException($"Promo code STAY15 requires at least {Stay15MinNights} nights.");

                promoRate = Stay15PromoRate;
                promoLabel = "Promo STAY15 (15%)";
            }
            else
            {
                throw new BookingValidationException("Invalid promo code.");
            }

            if (promoRate > bestRate)
            {
                bestRate = promoRate;
                appliedDiscount = promoLabel;
            }
        }

        decimal discountAmount = Math.Round(subtotal * bestRate, 2, MidpointRounding.AwayFromZero);
        decimal totalPrice = subtotal - discountAmount;

        return new PriceQuote(
            nights,
            baseAmount,
            breakfastAmount,
            discountAmount,
            totalPrice,
            appliedDiscount);
    }
}
