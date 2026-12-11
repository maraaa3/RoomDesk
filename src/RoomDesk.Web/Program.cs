using System.Text.Json.Serialization;
using RoomDesk.Core.Exceptions;
using RoomDesk.Core.Infrastructure;
using RoomDesk.Core.Interfaces;
using RoomDesk.Core.Models;
using RoomDesk.Core.Services;

var app = RoomDeskAppFactory.CreateApp(args);
app.Run();

public static class RoomDeskAppFactory
{
    public static WebApplication CreateApp(string[] args, string? webRootPath = null)
    {
        var builder = webRootPath is null
            ? WebApplication.CreateBuilder(args)
            : WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,
                WebRootPath = webRootPath
            });

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        builder.Services.AddSingleton<IRoomRepository, InMemoryRoomRepository>();
        builder.Services.AddSingleton<IBookingRepository, InMemoryBookingRepository>();
        builder.Services.AddSingleton<IPaymentService, SimulatedPaymentService>();
        builder.Services.AddSingleton<INotificationService, ConsoleNotificationService>();
        builder.Services.AddSingleton<IClock, SystemClock>();
        builder.Services.AddSingleton<PriceCalculator>();
        builder.Services.AddSingleton<CancellationPolicy>();
        builder.Services.AddSingleton<BookingService>();

        var app = builder.Build();

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.MapGet("/api/rooms", (BookingService service) => Results.Ok(service.GetRooms()));

        app.MapGet("/api/rooms/availability", (DateOnly checkIn, DateOnly checkOut, BookingService service) =>
        {
            try
            {
                return Results.Ok(service.GetRoomAvailability(checkIn, checkOut));
            }
            catch (BookingValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapGet("/api/summary", (BookingService service) => Results.Ok(service.GetSummary()));

        app.MapGet("/api/quote", (
            int roomId,
            DateOnly checkIn,
            DateOnly checkOut,
            int guests,
            bool includeBreakfast,
            string? promoCode,
            BookingService service) =>
        {
            try
            {
                var quote = service.GetPriceQuote(roomId, checkIn, checkOut, guests, includeBreakfast, promoCode);
                return Results.Ok(quote);
            }
            catch (RoomNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (BookingValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapGet("/api/bookings", (int? roomId, BookingStatus? status, BookingService service) =>
            Results.Ok(service.GetBookings(roomId, status)));

        app.MapPost("/api/bookings", (BookingRequest request, BookingService service) =>
        {
            try
            {
                var booking = service.CreateBooking(request);
                return Results.Created($"/api/bookings/{booking.Id}", booking);
            }
            catch (RoomNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (BookingValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (RoomUnavailableException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (PaymentFailedException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
            }
        });

        app.MapPost("/api/bookings/{id:int}/cancel", (int id, BookingService service) =>
        {
            try
            {
                var result = service.CancelBooking(id);
                return Results.Ok(result);
            }
            catch (BookingNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (InvalidCancellationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (PaymentFailedException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
            }
        });

        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
        {
            app.MapPost("/api/test/reset", (IBookingRepository repo) =>
            {
                repo.Clear();
                return Results.NoContent();
            });
        }

        return app;
    }
}

public partial class Program { }
