
using LuxeStay.Models;

namespace LuxeStay.Services;

public class HotelService
{
    private readonly List<Room> _rooms = new();
    private readonly List<Reservation> _reservations = new();

    public HotelService()
    {
        // Sample rooms
        _rooms.Add(new StandardRoom(101));
        _rooms.Add(new StandardRoom(102));
        _rooms.Add(new StandardRoom(103));

        _rooms.Add(new DeluxeRoom(201));
        _rooms.Add(new DeluxeRoom(202));

        _rooms.Add(new SuiteRoom(301));

        // Sample reservation
        _reservations.Add(new Reservation
        {
            ReservationId = 1001,
            GuestName = "Olivia Smith",
            Email = "olivia@example.com",
            RoomNumber = 201,
            CheckIn = DateTime.Today,
            CheckOut = DateTime.Today.AddDays(3),
            Status = "Confirmed"
        });

        // Mark the reserved room occupied for this demo.
        _rooms.First(room => room.RoomNumber == 201).AssignRoom();
    }

    public List<Room> GetRooms()
    {
        return _rooms;
    }

    public List<Reservation> GetReservations()
    {
        return _reservations;
    }

    public object GetDashboardStats()
    {
        return new
        {
            totalRooms = _rooms.Count,
            availableRooms = _rooms.Count(room => !room.IsOccupied),
            occupiedRooms = _rooms.Count(room => room.IsOccupied),
            totalReservations = _reservations.Count
        };
    }

    public void AddRoom(int roomNumber, string roomType)
    {
        if (_rooms.Any(room => room.RoomNumber == roomNumber))
            throw new InvalidOperationException("Room number already exists.");

        Room room = roomType.ToLower() switch
        {
            "standard" => new StandardRoom(roomNumber),
            "deluxe" => new DeluxeRoom(roomNumber),
            "suite" => new SuiteRoom(roomNumber),
            _ => throw new ArgumentException("Invalid room type.")
        };

        _rooms.Add(room);
    }

    public void AssignRoom(int roomNumber)
    {
        var room = _rooms.FirstOrDefault(r => r.RoomNumber == roomNumber);

        if (room == null)
            throw new KeyNotFoundException("Room not found.");

        room.AssignRoom();
    }
}