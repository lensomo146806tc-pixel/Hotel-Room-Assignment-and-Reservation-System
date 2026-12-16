
namespace LuxeStay.Models;

public class Reservation
{
    public int ReservationId { get; set; }
    public string GuestName { get; set; } = "";
    public string Email { get; set; } = "";
    public int RoomNumber { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public string Status { get; set; } = "Confirmed";

    public decimal PricePerNight { get; set; }
    public int Nights { get; set; }
    public decimal TotalPrice { get; set; }
}
