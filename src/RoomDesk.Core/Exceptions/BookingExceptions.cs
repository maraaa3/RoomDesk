namespace RoomDesk.Core.Exceptions;

public class BookingValidationException : Exception
{
    public BookingValidationException(string message) : base(message) { }
}

public class RoomNotFoundException : Exception
{
    public RoomNotFoundException(int roomId) : base($"Room with id {roomId} was not found.") { }
}

public class BookingNotFoundException : Exception
{
    public BookingNotFoundException(int bookingId) : base($"Booking with id {bookingId} was not found.") { }
}

public class RoomUnavailableException : Exception
{
    public RoomUnavailableException(string message) : base(message) { }
}

public class PaymentFailedException : Exception
{
    public PaymentFailedException(string message) : base(message) { }
}

public class InvalidCancellationException : Exception
{
    public InvalidCancellationException(string message) : base(message) { }
}
