using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using LuxeStay.Models;
using LuxeStay.Services;

var builder = WebApplication.CreateBuilder(args);

// Register the hotel service.
builder.Services.AddSingleton<HotelService>();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "luxestay.auth";
        options.Cookie.HttpOnly = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        // API ni, so 401/403 ang i-return, dili redirect
        options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });

builder.Services.AddAuthorization(options =>
{
    // Default: kinahanglan naka-login para sa tanang API endpoints
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    options.AddPolicy("ManageRooms", p => p.RequireClaim("permission", "manage_rooms"));
    options.AddPolicy("ViewReports", p => p.RequireClaim("permission", "view_reports"));
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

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
}).AllowAnonymous();

// Sign in
app.MapPost("/api/auth/login", async (LoginRequest request, AuthService auth, HttpContext http) =>
{
    var user = auth.Login(request.Email, request.Password);

    if (user == null)
        return Results.Json(new { message = "Incorrect email or password." }, statusCode: StatusCodes.Status401Unauthorized);

    var account = User.Create(user.UserId, user.FullName, user.Email, user.Role);

    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, account.UserId.ToString()),
        new(ClaimTypes.Name, account.FullName),
        new(ClaimTypes.Email, account.Email),
        new(ClaimTypes.Role, account.Role)
    };
    claims.AddRange(account.Permissions.Select(p => new Claim("permission", p)));

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

    return Results.Ok(new { message = "Login successful!", user });
}).AllowAnonymous();

// Kinsa ang naka-login karon (gamit sa dashboard)
app.MapGet("/api/auth/me", (ClaimsPrincipal principal) => Results.Ok(new
{
    fullName = principal.Identity?.Name,
    email = principal.FindFirst(ClaimTypes.Email)?.Value,
    role = principal.FindFirst(ClaimTypes.Role)?.Value,
    permissions = principal.FindAll("permission").Select(c => c.Value)
}));

app.MapPost("/api/auth/logout", async (HttpContext http) =>
{
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Ok(new { message = "Logged out." });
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
}).RequireAuthorization("ManageRooms");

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

// Reports (Admin ra)
app.MapGet("/api/reports/reservations", (string? from, string? to, HotelService hotel) =>
    Results.Ok(hotel.GetReport(from, to))).RequireAuthorization("ViewReports");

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
            id = g.Id,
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

// Add a new guest
app.MapPost("/api/guests", (NewGuestRequest request, HotelService hotel) =>
{
    try
    {
        hotel.AddGuest(request.FullName, request.Email, request.Phone);
        return Results.Ok(new { message = "Guest added!" });
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { message = ex.Message });   // duplicate email
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// Edit a guest (reservations follow automatically because they are linked by GuestId)
app.MapPut("/api/guests/{id:int}", (int id, NewGuestRequest request, HotelService hotel) =>
{
    try
    {
        hotel.UpdateGuest(id, request.FullName, request.Email, request.Phone);
        return Results.Ok(new { message = "Guest updated!" });
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { message = ex.Message });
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
    catch (InvalidOperationException ex)
{
    // Room already booked for those dates (the SQLite trigger blocked it)
    return Results.Conflict(new { message = ex.Message });
}
catch (Exception ex) when (ex is ArgumentException || ex is KeyNotFoundException)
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
