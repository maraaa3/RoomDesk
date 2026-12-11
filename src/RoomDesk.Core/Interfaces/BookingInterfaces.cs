using RoomDesk.Core.Models;

namespace RoomDesk.Core.Interfaces;

public interface IRoomRepository
{
    IReadOnlyList<Room> GetAll();
    Room? GetById(int id);
}

public interface IBookingRepository
{
    IReadOnlyList<Booking> GetAll();
    Booking? GetById(int id);
    IReadOnlyList<Booking> GetByRoom(int roomId);
    Booking Add(Booking booking);
    void Update(Booking booking);
    void Clear();
}

public interface IPaymentService
{
    bool Charge(string guestEmail, decimal amount, string referenceCode);
    bool Refund(string guestEmail, decimal amount, string referenceCode);
}

public interface INotificationService
{
    void SendBookingConfirmation(Booking booking);
    void SendCancellationNotice(Booking booking, decimal refundAmount);
}

public interface IClock
{
    DateTime Now { get; }
}

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}
