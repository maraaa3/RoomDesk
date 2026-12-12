using Moq;
using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Interfaces;
using RoomDesk.Core.Models;
using RoomDesk.Core.Services;

namespace RoomDesk.UnitTests;

public class BookingServiceMoqTests
{
    private readonly Mock<IRoomRepository> _roomRepo = new();
    private readonly Mock<IBookingRepository> _bookingRepo = new();
    private readonly Mock<IPaymentService> _payment = new();
    private readonly Mock<INotificationService> _notifier = new();
    private readonly Mock<IClock> _clock = new();

    private static readonly Room SampleRoom = new()
    {
        Id = 1,
        Code = "101",
        Name = "Room 101 - Standard Single",
        Type = RoomType.Standard,
        PricePerNight = 180m,
        MaxGuests = 1
    };

    public BookingServiceMoqTests()
    {
        _clock.Setup(c => c.Now).Returns(new DateTime(2026, 6, 1, 10, 0, 0));
        _roomRepo.Setup(r => r.GetById(1)).Returns(SampleRoom);
        _bookingRepo.Setup(r => r.GetByRoom(1)).Returns(Array.Empty<Booking>());
        _bookingRepo.Setup(r => r.Add(It.IsAny<Booking>())).Returns<Booking>(b => { b.Id = 10; return b; });
    }

    private BookingService CreateService() =>
        new(_roomRepo.Object, _bookingRepo.Object, _payment.Object, _notifier.Object, _clock.Object);

    [Fact]
    public void CreateBooking_TransientPaymentFailure_RetriesOnceAndSucceeds()
    {
        // first charge fails, second succeeds to verify the retry loop
        _payment.SetupSequence(p => p.Charge("ana@test.com", 360m, It.IsAny<string>()))
            .Returns(false)
            .Returns(true);

        var service = CreateService();
        var booking = service.CreateBooking(new BookingRequest(1, "Ana Pop", "ana@test.com", new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false));

        Assert.Equal(10, booking.Id);
        _payment.Verify(p => p.Charge("ana@test.com", 360m, It.IsAny<string>()), Times.Exactly(2));
        _bookingRepo.Verify(r => r.Add(It.IsAny<Booking>()), Times.Once);
        _notifier.Verify(n => n.SendBookingConfirmation(It.Is<Booking>(b => b.Id == 10)), Times.Once);
    }

    [Fact]
    public void CreateBooking_PaymentFailsTwice_ThrowsWithoutSavingOrNotifying()
    {
        _payment.Setup(p => p.Charge(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>())).Returns(false);

        var service = CreateService();

        Assert.Throws<PaymentFailedException>(() =>
            service.CreateBooking(new BookingRequest(1, "Ana Pop", "ana@test.com", new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false)));

        _payment.Verify(p => p.Charge(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>()), Times.Exactly(2));
        _bookingRepo.Verify(r => r.Add(It.IsAny<Booking>()), Times.Never);
        _notifier.Verify(n => n.SendBookingConfirmation(It.IsAny<Booking>()), Times.Never);
    }

    [Fact]
    public void CreateBooking_NotificationThrows_DoesNotFailConfirmedBooking()
    {
        // email failure should not break a booking that was already paid and saved
        _payment.Setup(p => p.Charge(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>())).Returns(true);
        _notifier.Setup(n => n.SendBookingConfirmation(It.IsAny<Booking>())).Throws(new IOException("SMTP unavailable"));

        var service = CreateService();
        var booking = service.CreateBooking(new BookingRequest(1, "Ana Pop", "ana@test.com", new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false));

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        _bookingRepo.Verify(r => r.Add(It.IsAny<Booking>()), Times.Once);
    }

    [Fact]
    public void CancelBooking_CallsRefundUpdateAndNotifyInStrictOrder()
    {
        var booking = new Booking
        {
            Id = 5,
            ReferenceCode = "RD-20260601-5555",
            GuestEmail = "ana@test.com",
            CheckIn = new DateOnly(2026, 6, 10),
            CheckOut = new DateOnly(2026, 6, 12),
            TotalPrice = 360m,
            Status = BookingStatus.Confirmed
        };

        // MockSequence + Strict verifies the exact order: GetById -> Refund -> Update -> SendCancellationNotice
        var bookingRepo = new Mock<IBookingRepository>(MockBehavior.Strict);
        var payment = new Mock<IPaymentService>(MockBehavior.Strict);
        var notifier = new Mock<INotificationService>(MockBehavior.Strict);

        var seq = new MockSequence();
        bookingRepo.InSequence(seq).Setup(r => r.GetById(5)).Returns(booking);
        payment.InSequence(seq).Setup(p => p.Refund("ana@test.com", 360m, "RD-20260601-5555")).Returns(true);
        bookingRepo.InSequence(seq).Setup(r => r.Update(booking));
        notifier.InSequence(seq).Setup(n => n.SendCancellationNotice(booking, 360m));

        var service = new BookingService(_roomRepo.Object, bookingRepo.Object, payment.Object, notifier.Object, _clock.Object);
        var result = service.CancelBooking(5);

        Assert.Equal(0m, result.CancellationFee);
        Assert.Equal(360m, result.RefundAmount);
        bookingRepo.VerifyAll();
        payment.VerifyAll();
        notifier.VerifyAll();
    }

    [Theory]
    [InlineData("", "ana@yahoo.com")]
    [InlineData("   ", "ana@yahoo.com")]
    [InlineData("M", "mara@student.upt.ro")]
    [InlineData("Mara", "mara@student.upt.ro")]
    [InlineData("M Pop", "mara@student.upt.ro")]
    [InlineData("Mara 123", "mara@student.upt.ro")]
    [InlineData("Ana Pop", "")]
    [InlineData("Ana Pop", "invalid-email")]
    [InlineData("Ana Pop", "mara@")]
    [InlineData("Ana Pop", "mara@yahoo")]
    [InlineData("Ana Pop", "mara@.ro")]
    [InlineData("Ana Pop", "@outlook.com")]
    public void CreateBooking_InvalidGuestDetails_ThrowsWithoutCallingPayment(string name, string email)
    {
        var service = CreateService();

        Assert.Throws<BookingValidationException>(() =>
            service.CreateBooking(new BookingRequest(1, name, email, new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false)));

        _payment.Verify(p => p.Charge(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("mara@student.upt.ro")]
    [InlineData("alex@yahoo.com")]
    [InlineData("elena.pop@outlook.com")]
    public void CreateBooking_ValidEmailDomains_Succeeds(string email)
    {
        _payment.Setup(p => p.Charge(email, 360m, It.IsAny<string>())).Returns(true);
        var service = CreateService();

        var booking = service.CreateBooking(new BookingRequest(1, "Mara Broscatan", email, new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false));

        Assert.Equal(email, booking.GuestEmail);
    }

    [Fact]
    public void CreateBooking_UnknownRoom_ThrowsRoomNotFoundException()
    {
        _roomRepo.Setup(r => r.GetById(999)).Returns((Room?)null);
        var service = CreateService();

        Assert.Throws<RoomNotFoundException>(() =>
            service.CreateBooking(new BookingRequest(999, "Ana Pop", "ana@test.com", new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 7), 1, false)));
    }

    [Fact]
    public void CancelBooking_UnknownBooking_ThrowsBookingNotFoundException()
    {
        _bookingRepo.Setup(r => r.GetById(404)).Returns((Booking?)null);
        var service = CreateService();

        Assert.Throws<BookingNotFoundException>(() => service.CancelBooking(404));
    }

    [Fact]
    public void CancelBooking_AlreadyCancelled_ThrowsInvalidCancellationException()
    {
        var cancelled = new Booking { Id = 7, Status = BookingStatus.Cancelled };
        _bookingRepo.Setup(r => r.GetById(7)).Returns(cancelled);
        var service = CreateService();

        Assert.Throws<InvalidCancellationException>(() => service.CancelBooking(7));
        _payment.Verify(p => p.Refund(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>()), Times.Never);
    }
}
