
namespace LuxeStay.Models;

// ABSTRACTION:
// Room is an abstract class. It defines common room behavior.
public abstract class Room
{
    // ENCAPSULATION:
    // Private fields protect the room's internal data.
    private int _roomNumber;
    private decimal _basePrice;
    private bool _isOccupied;

    public int RoomNumber
    {
        get => _roomNumber;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Room number must be positive.");

            _roomNumber = value;
        }
    }

    public string RoomName { get; protected set; }

    public decimal BasePrice
    {
        get => _basePrice;
        set
        {
            if (value < 0)
                throw new ArgumentException("Price cannot be negative.");

            _basePrice = value;
        }
    }

    public bool IsOccupied => _isOccupied;

    public string Status => _isOccupied ? "Occupied" : "Available";

    protected Room(int roomNumber, string roomName, decimal basePrice)
    {
        RoomNumber = roomNumber;
        RoomName = roomName;
        BasePrice = basePrice;
        _isOccupied = false;
    }

    // POLYMORPHISM:
    // Each child class must provide its own pricing behavior.
    public abstract decimal CalculatePrice();

    public void AssignRoom()
    {
        if (_isOccupied)
            throw new InvalidOperationException("Room is already occupied.");

        _isOccupied = true;
    }

    public void ReleaseRoom()
    {
        _isOccupied = false;
    }
}
