
using LuxeStay.Models;
using LuxeStay.Services;

var builder = WebApplication.CreateBuilder(args);

// Register the hotel service.
builder.Services.AddSingleton<HotelService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/status", () => Results.Ok(new
{
    success = true,
    message = "LuxeStay is running!"
}));

// Dashboard statistics
app.MapGet("/api/dashboard/stats", (HotelService hotel) =>
{
    return Results.Ok(hotel.GetDashboardStats());
});

// Get all rooms
app.MapGet("/api/rooms", (HotelService hotel) =>
{
    var rooms = hotel.GetRooms().Select(room => new
    {
        roomNumber = room.RoomNumber,
        roomName = room.RoomName,
        roomType = room.GetType().Name.Replace("Room", ""),
        price = room.CalculatePrice(),
        status = room.Status
    });

    return Results.Ok(rooms);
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
 
app.Run();

public record AddRoomRequest(int RoomNumber, string RoomType);