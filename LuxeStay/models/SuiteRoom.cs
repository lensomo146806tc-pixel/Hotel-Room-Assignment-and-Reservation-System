
namespace LuxeStay.Models;

public class SuiteRoom : Room
{
    public SuiteRoom(int roomNumber)
        : base(roomNumber, "Luxury Suite", 4000m)
    {
    }

    public override decimal CalculatePrice()
    {
        return BasePrice + 1500m;
    }
}
