
namespace LuxeStay.Models;

public class DeluxeRoom : Room
{
    public DeluxeRoom(int roomNumber)
        : base(roomNumber, "Deluxe Room", 2500m)
    {
    }

    public override decimal CalculatePrice()
    {
        return BasePrice + 500m;
    }
}
