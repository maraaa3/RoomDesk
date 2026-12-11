using RoomDesk.Core.Interfaces;
using RoomDesk.Core.Models;

namespace RoomDesk.Core.Infrastructure;

// simple in-memory room catalog so the app runs without needing a database
public class InMemoryRoomRepository : IRoomRepository
{
    private readonly List<Room> _rooms =
    [
        new Room
        {
            Id = 1,
            Code = "101",
            Name = "Room 101 - Standard Single",
            Type = RoomType.Standard,
            PricePerNight = 180m,
            MaxGuests = 1,
            Description = "Quiet single room with desk and courtyard view."
        },
        new Room
        {
            Id = 2,
            Code = "102",
            Name = "Room 102 - Classic Double",
            Type = RoomType.Double,
            PricePerNight = 260m,
            MaxGuests = 2,
            Description = "Comfortable double bed with private balcony."
        },
        new Room
        {
            Id = 3,
            Code = "201",
            Name = "Room 201 - Garden Double",
            Type = RoomType.Double,
            PricePerNight = 290m,
            MaxGuests = 2,
            Description = "Bright room overlooking the garden, ideal for weekend stays."
        },
        new Room
        {
            Id = 4,
            Code = "202",
            Name = "Room 202 - Family Double",
            Type = RoomType.Double,
            PricePerNight = 340m,
            MaxGuests = 3,
            Description = "Spacious room with double bed and sofa bed."
        },
        new Room
        {
            Id = 5,
            Code = "301",
            Name = "Room 301 - Panoramic Suite",
            Type = RoomType.Suite,
            PricePerNight = 480m,
            MaxGuests = 4,
            Description = "Top-floor suite with living area and mountain view."
        }
    ];

    public IReadOnlyList<Room> GetAll() => _rooms;

    public Room? GetById(int id) => _rooms.FirstOrDefault(r => r.Id == id);
}

// stores bookings in memory with a basic lock so concurrent HTTP requests stay safe
public class InMemoryBookingRepository : IBookingRepository
{
    private readonly object _lock = new();
    private readonly List<Booking> _bookings = [];
    private int _nextId = 1;

    public IReadOnlyList<Booking> GetAll()
    {
        lock (_lock)
        {
            return _bookings.ToList();
        }
    }

    public Booking? GetById(int id)
    {
        lock (_lock)
        {
            return _bookings.FirstOrDefault(b => b.Id == id);
        }
    }

    public IReadOnlyList<Booking> GetByRoom(int roomId)
    {
        lock (_lock)
        {
            return _bookings.Where(b => b.RoomId == roomId).ToList();
        }
    }

    public Booking Add(Booking booking)
    {
        lock (_lock)
        {
            booking.Id = _nextId++;
            _bookings.Add(booking);
            return booking;
        }
    }

    public void Update(Booking booking)
    {
        lock (_lock)
        {
            int index = _bookings.FindIndex(b => b.Id == booking.Id);
            if (index >= 0)
                _bookings[index] = booking;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _bookings.Clear();
            _nextId = 1;
        }
    }
}

public class SimulatedPaymentService : IPaymentService
{
    public bool Charge(string guestEmail, decimal amount, string referenceCode) => amount > 0m;

    public bool Refund(string guestEmail, decimal amount, string referenceCode) => amount >= 0m;
}

public class ConsoleNotificationService : INotificationService
{
    public void SendBookingConfirmation(Booking booking)
    {
        // simulated email notification for local demo
    }

    public void SendCancellationNotice(Booking booking, decimal refundAmount)
    {
        // simulated email notification for local demo
    }
}
