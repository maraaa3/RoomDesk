using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Models;
using RoomDesk.Core.Services;

namespace RoomDesk.UnitTests;

public class PriceCalculatorTests
{
    private readonly PriceCalculator _calculator = new();
    private readonly DateOnly _today = new(2026, 6, 1);

    private static Room DoubleRoom => new()
    {
        Id = 2,
        Code = "102",
        Name = "Room 102 - Classic Double",
        Type = RoomType.Double,
        PricePerNight = 200m,
        MaxGuests = 2
    };

    [Theory]
    [InlineData(1, 200)]   // min boundary (1 night)
    [InlineData(5, 1000)]  // normal value
    [InlineData(30, 6000)] // max boundary (30 nights)
    public void Calculate_ValidNightsBoundaries_ReturnsExpectedTotal(int nights, decimal expectedBase)
    {
        var checkIn = _today.AddDays(2);
        var checkOut = checkIn.AddDays(nights);

        var quote = _calculator.Calculate(DoubleRoom, checkIn, checkOut, guests: 1, includeBreakfast: false, promoCode: null, _today);

        Assert.Equal(nights, quote.Nights);
        Assert.Equal(expectedBase, quote.BaseAmount);
        Assert.Equal(expectedBase, quote.TotalPrice);
        Assert.Null(quote.AppliedDiscount);
    }

    [Theory]
    [InlineData(0)]   // same-day checkout
    [InlineData(-2)]  // checkout before checkin
    [InlineData(31)]  // above max boundary (30)
    public void Calculate_InvalidNightsBoundaries_ThrowsValidationException(int nights)
    {
        var checkIn = _today.AddDays(2);
        var checkOut = checkIn.AddDays(nights);

        Assert.Throws<BookingValidationException>(() =>
            _calculator.Calculate(DoubleRoom, checkIn, checkOut, guests: 1, includeBreakfast: false, promoCode: null, _today));
    }

    [Fact]
    public void Calculate_CheckInInThePast_ThrowsValidationException()
    {
        var yesterday = _today.AddDays(-1);

        Assert.Throws<BookingValidationException>(() =>
            _calculator.Calculate(DoubleRoom, yesterday, _today.AddDays(1), guests: 1, includeBreakfast: false, promoCode: null, _today));
    }

    [Fact]
    public void Calculate_CheckInToday_IsAllowed()
    {
        var quote = _calculator.Calculate(DoubleRoom, _today, _today.AddDays(1), guests: 1, includeBreakfast: false, promoCode: null, _today);

        Assert.Equal(200m, quote.TotalPrice);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(3)] // DoubleRoom MaxGuests is 2
    public void Calculate_InvalidGuestsCount_ThrowsValidationException(int guests)
    {
        var checkIn = _today.AddDays(2);

        Assert.Throws<BookingValidationException>(() =>
            _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(2), guests, includeBreakfast: false, promoCode: null, _today));
    }

    [Fact]
    public void Calculate_WithBreakfast_Adds45PerGuestPerNight()
    {
        var checkIn = _today.AddDays(2);

        var quote = _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(3), guests: 2, includeBreakfast: true, promoCode: null, _today);

        Assert.Equal(600m, quote.BaseAmount);
        Assert.Equal(270m, quote.BreakfastAmount); // 45 * 2 guests * 3 nights
        Assert.Equal(870m, quote.TotalPrice);
    }

    [Theory]
    [InlineData(13, 0, 400, null)]                   // 13 days ahead -> just below Early-Bird threshold
    [InlineData(14, 40, 360, "Early-Bird (10%)")]    // 14 days ahead -> exact Early-Bird boundary
    [InlineData(30, 40, 360, "Early-Bird (10%)")]    // well above threshold
    public void Calculate_EarlyBirdBoundary_AppliesDiscountOnlyAt14DaysOrMore(
        int daysAhead, decimal expectedDiscount, decimal expectedTotal, string? expectedLabel)
    {
        var checkIn = _today.AddDays(daysAhead);

        var quote = _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(2), guests: 1, includeBreakfast: false, promoCode: null, _today);

        Assert.Equal(expectedDiscount, quote.DiscountAmount);
        Assert.Equal(expectedTotal, quote.TotalPrice);
        Assert.Equal(expectedLabel, quote.AppliedDiscount);
    }

    [Theory]
    [InlineData("welcome10", 2, 40, 360)]
    [InlineData(" WELCOME10 ", 2, 40, 360)]
    [InlineData("STAY15", 3, 90, 510)] // exact min nights boundary (3 nights)
    public void Calculate_ValidPromoCodes_AppliesExpectedDiscount(string promo, int nights, decimal expectedDiscount, decimal expectedTotal)
    {
        var checkIn = _today.AddDays(2);

        var quote = _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(nights), guests: 1, includeBreakfast: false, promoCode: promo, _today);

        Assert.Equal(expectedDiscount, quote.DiscountAmount);
        Assert.Equal(expectedTotal, quote.TotalPrice);
    }

    [Fact]
    public void Calculate_Stay15UnderThreeNights_ThrowsValidationException()
    {
        var checkIn = _today.AddDays(2);

        Assert.Throws<BookingValidationException>(() =>
            _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(2), guests: 1, includeBreakfast: false, promoCode: "STAY15", _today));
    }

    [Fact]
    public void Calculate_InvalidPromoCode_ThrowsValidationException()
    {
        var checkIn = _today.AddDays(2);

        Assert.Throws<BookingValidationException>(() =>
            _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(2), guests: 1, includeBreakfast: false, promoCode: "FREE99", _today));
    }

    [Fact]
    public void Calculate_EarlyBirdAndStay15_DoesNotStackDiscounts_PicksHigher()
    {
        var checkIn = _today.AddDays(20); // eligible for Early-Bird (10%)

        var quote = _calculator.Calculate(DoubleRoom, checkIn, checkIn.AddDays(3), guests: 1, includeBreakfast: false, promoCode: "STAY15", _today);

        Assert.Equal(90m, quote.DiscountAmount); // 15% of 600, not 25%
        Assert.Equal(510m, quote.TotalPrice);
        Assert.Equal("Promo STAY15 (15%)", quote.AppliedDiscount);
    }
}
