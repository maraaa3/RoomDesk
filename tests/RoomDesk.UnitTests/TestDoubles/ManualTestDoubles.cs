using RoomDesk.Core.Interfaces;
using RoomDesk.Core.Models;

namespace RoomDesk.UnitTests.TestDoubles;

// manual test doubles (Stub, Spy, Fake) written without a mocking framework
// Stub: returns a fixed DateTime so time-based rules are deterministic in tests
public class FixedClockStub : IClock
{
    public DateTime Now { get; set; }

    public FixedClockStub(DateTime fixedNow) => Now = fixedNow;
}

// Stub: returns preconfigured payment/refund outcomes and tracks call counts
public class PaymentServiceStub : IPaymentService
{
    private readonly Queue<bool> _chargeResults = new();
    public bool RefundResult { get; set; } = true;
    public int ChargeCallCount { get; private set; }
    public int RefundCallCount { get; private set; }
    public decimal LastRefundedAmount { get; private set; }

    public PaymentServiceStub(params bool[] chargeResults)
    {
        foreach (var r in chargeResults)
            _chargeResults.Enqueue(r);
    }

    public bool Charge(string guestEmail, decimal amount, string referenceCode)
    {
        ChargeCallCount++;
        return _chargeResults.Count > 0 ? _chargeResults.Dequeue() : true;
    }

    public bool Refund(string guestEmail, decimal amount, string referenceCode)
    {
        RefundCallCount++;
        LastRefundedAmount = amount;
        return RefundResult;
    }
}

// Spy: records sent notifications so tests can assert what was emailed
public class NotificationServiceSpy : INotificationService
{
    public List<Booking> ConfirmationsSent { get; } = [];
    public List<(Booking Booking, decimal RefundAmount)> CancellationsSent { get; } = [];

    public void SendBookingConfirmation(Booking booking) => ConfirmationsSent.Add(booking);

    public void SendCancellationNotice(Booking booking, decimal refundAmount) =>
        CancellationsSent.Add((booking, refundAmount));
}

// Fake: lightweight in-memory repository used to test booking workflows in isolation
public class FakeBookingRepository : IBookingRepository
{
    private readonly List<Booking> _items = [];
    private int _nextId = 1;

    public IReadOnlyList<Booking> GetAll() => _items.ToList();
    public Booking? GetById(int id) => _items.FirstOrDefault(b => b.Id == id);
    public IReadOnlyList<Booking> GetByRoom(int roomId) => _items.Where(b => b.RoomId == roomId).ToList();

    public Booking Add(Booking booking)
    {
        booking.Id = _nextId++;
        _items.Add(booking);
        return booking;
    }

    public void Update(Booking booking)
    {
        int idx = _items.FindIndex(b => b.Id == booking.Id);
        if (idx >= 0) _items[idx] = booking;
    }

    public void Clear()
    {
        _items.Clear();
        _nextId = 1;
    }
}
