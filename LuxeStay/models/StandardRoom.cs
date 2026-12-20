
namespace LuxeStay.Models;

// INHERITANCE:
// StandardRoom inherits properties and behavior from Room.
public class StandardRoom : Room
{
    public StandardRoom(int roomNumber)
        : base(roomNumber, "Standard Room", 1500m)
    {
    }

    // POLYMORPHISM:
    // Standard room uses its own pricing calculation.
    public override decimal CalculatePrice()
    {
        return BasePrice;
    }
}
