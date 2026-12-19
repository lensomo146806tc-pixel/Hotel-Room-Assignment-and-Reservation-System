
using LuxeStay.Models;
using LuxeStay.Services;

var builder = WebApplication.CreateBuilder(args);

// Register the hotel service.
builder.Services.AddSingleton<HotelService>();
builder.Services.AddSingleton<AuthService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/status", () => Results.Ok(new
{
    success = true,
    message = "LuxeStay is running!"
}));

// ---------- Login / Signup ----------

// Create a new account
app.MapPost("/api/auth/register", (RegisterRequest request, AuthService auth) =>
{
    try
    {
        var user = auth.Register(request.FullName, request.Email, request.Password);
        return Results.Ok(new { message = "Account created successfully!", user });
    }
    catch (InvalidOperationException ex)
    {
        // Email already registered
        return Results.Conflict(new { message = ex.Message });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Sign in
app.MapPost("/api/auth/login", (LoginRequest request, AuthService auth) =>
{
    var user = auth.Login(request.Email, request.Password);

    if (user == null)
        return Results.Json(new { message = "Incorrect email or password." }, statusCode: StatusCodes.Status401Unauthorized);

    return Results.Ok(new { message = "Login successful!", user });
});

// Dashboard statistics
app.MapGet("/api/dashboard/stats", (HotelService hotel) =>
{
    return Results.Ok(hotel.GetDashboardStats());
});

// Get all rooms (with current guest / pending check-in)
app.MapGet("/api/rooms", (HotelService hotel) =>
{
    return Results.Ok(hotel.GetRoomBoard());
});

// Add a room
app.MapPost("/api/rooms", (AddRoomRequest request, HotelService hotel) =>
{
    try
    {
        hotel.AddRoom(request.RoomNumber, request.RoomType);
        return Results.Ok(new { message = "Room added successfully!" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Assign a room
app.MapPost("/api/rooms/{roomNumber:int}/assign", (int roomNumber, HotelService hotel) =>
{
    try
    {
        hotel.AssignRoom(roomNumber);
        return Results.Ok(new { message = "Room assigned successfully!" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Get reservations
app.MapGet("/api/reservations", (HotelService hotel) =>
{
    return Results.Ok(hotel.GetReservations());
});

app.MapGet("/api/guests", (HotelService hotel) =>
{
    var reservations = hotel.GetReservations();

    var guests = hotel.GetAllGuests().Select(g =>
    {
        var mine = reservations
            .Where(r => string.Equals(r.Email, g.Email, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.CheckIn)
            .ToList();

        return new
        {
            name = g.Name,
            email = g.Email,
            phone = g.Phone,
            totalReservations = mine.Count,
            totalSpent = mine.Where(r => r.Status != "Cancelled").Sum(r => r.TotalPrice),
            reservations = mine.Select(r => new
            {
                roomNumber = r.RoomNumber,
                checkIn = r.CheckIn,
                checkOut = r.CheckOut,
                nights = r.Nights,
                pricePerNight = r.PricePerNight,
                total = r.Status == "Cancelled" ? 0 : r.TotalPrice,
                status = r.Status
            })
        };
    });

    return Results.Ok(guests);
});

// Add a guest
app.MapPost("/api/guests", (NewGuestRequest request, HotelService hotel) =>
{
    try
    {
        hotel.AddGuest(request.FullName, request.Email, request.Phone);
        return Results.Ok(new { message = "Guest added!" });
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { message = ex.Message });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Available rooms for the chosen dates
app.MapGet("/api/rooms/available", (string checkIn, string checkOut, HotelService hotel) =>
{
    return Results.Ok(hotel.GetAvailableRooms(checkIn, checkOut));
});

// Create a reservation
app.MapPost("/api/reservations", (NewReservationRequest request, HotelService hotel) =>
{
    try
    {
        int id = hotel.AddReservation(request.GuestName, request.Email, request.RoomNumber,
                                    request.CheckIn, request.CheckOut);
        return Results.Ok(new { message = "Reservation created!", reservationId = id });
    }
    catch (Exception ex) when (ex is ArgumentException
                            || ex is InvalidOperationException
                            || ex is KeyNotFoundException)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Cancel a reservation
app.MapPost("/api/reservations/{id:int}/cancel", (int id, HotelService hotel) =>
{
    try
    {
        hotel.CancelReservation(id);
        return Results.Ok(new { message = "Reservation cancelled." });
    }
    catch (Exception ex) when (ex is InvalidOperationException || ex is KeyNotFoundException)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Check in
app.MapPost("/api/reservations/{id:int}/checkin", (int id, HotelService hotel) =>
{
    try
    {
        hotel.CheckIn(id);
        return Results.Ok(new { message = "Guest checked in." });
    }
    catch (Exception ex) when (ex is InvalidOperationException || ex is KeyNotFoundException)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Check out
app.MapPost("/api/reservations/{id:int}/checkout", (int id, HotelService hotel) =>
{
    try
    {
        hotel.CheckOut(id);
        return Results.Ok(new { message = "Guest checked out." });
    }
    catch (Exception ex) when (ex is InvalidOperationException || ex is KeyNotFoundException)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.Run();

public record AddRoomRequest(int RoomNumber, string RoomType);
public record NewReservationRequest(string GuestName, string Email, int RoomNumber, string CheckIn, string CheckOut);
public record NewGuestRequest(string FullName, string Email, string? Phone);
public record RegisterRequest(string FullName, string Email, string Password);
public record LoginRequest(string Email, string Password);
