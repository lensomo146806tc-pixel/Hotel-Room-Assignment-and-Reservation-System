using LuxeStay.Models;
using Microsoft.Data.Sqlite;

namespace LuxeStay.Services;

public class HotelService
{
    public HotelService()
    {
        Db.Initialize();
    }

    private static SqliteConnection OpenConnection() => Db.Open();

        public List<Room> GetRooms()
    {
        var rooms = new List<Room>();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT r.RoomNumber, t.TypeName,
                   EXISTS (SELECT 1 FROM Reservations x
                           WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'CheckedIn')
            FROM Rooms r
            JOIN RoomTypes t ON t.TypeId = r.TypeId
            ORDER BY r.RoomNumber";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            int roomNumber = reader.GetInt32(0);
            string typeName = reader.GetString(1);
            bool occupied = reader.GetInt32(2) == 1;

            Room room = CreateRoom(roomNumber, typeName);
            if (occupied)
                room.AssignRoom();

            rooms.Add(room);
        }

        return rooms;
    }
    public List<Reservation> GetReservations()
    {
        var reservations = new List<Reservation>();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT v.ReservationId, v.GuestName, v.Email, v.RoomNumber, v.CheckIn, v.CheckOut, v.Status, t.TypeName
            FROM vw_Reservations v
            JOIN Rooms r ON r.RoomNumber = v.RoomNumber
            JOIN RoomTypes t ON t.TypeId = r.TypeId
            ORDER BY v.ReservationId";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var checkIn = DateTime.Parse(reader.GetString(4));
            var checkOut = DateTime.Parse(reader.GetString(5));
            int roomNumber = reader.GetInt32(3);
            string typeName = reader.GetString(7);

            decimal pricePerNight = CreateRoom(roomNumber, typeName).CalculatePrice();
            int nights = Math.Max(1, (checkOut - checkIn).Days);

            reservations.Add(new Reservation
            {
                ReservationId = reader.GetInt32(0),
                GuestName = reader.GetString(1),
                Email = reader.GetString(2),
                RoomNumber = roomNumber,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Status = reader.GetString(6),
                PricePerNight = pricePerNight,
                Nights = nights,
                TotalPrice = reader.GetString(6) == "Cancelled" ? 0 : pricePerNight * nights
            });
        }
        return reservations;
    }

        public object GetDashboardStats()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT
                (SELECT COUNT(*) FROM Rooms),
                (SELECT COUNT(DISTINCT RoomNumber) FROM Reservations WHERE Status = 'CheckedIn'),
                (SELECT COUNT(*) FROM Reservations)";

        using var reader = command.ExecuteReader();
        reader.Read();

        int total = reader.GetInt32(0);
        int occupied = reader.GetInt32(1);

        return new
        {
            totalRooms = total,
            availableRooms = total - occupied,
            occupiedRooms = occupied,
            totalReservations = reader.GetInt32(2)
        };
    }

    public void AddRoom(int roomNumber, string roomType)
    {
        // Creating the model object first reuses the existing validation (room number > 0, valid type).
        Room room = CreateRoom(roomNumber, roomType);

        using var connection = OpenConnection();

        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Rooms WHERE RoomNumber = $number";
            check.Parameters.AddWithValue("$number", roomNumber);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Room number already exists.");
        }

        using var insert = connection.CreateCommand();
        insert.CommandText = @"
            INSERT INTO Rooms (RoomNumber, TypeId, IsOccupied)
            SELECT $number, TypeId, 0 FROM RoomTypes WHERE TypeName = $type";
        insert.Parameters.AddWithValue("$number", room.RoomNumber);
        insert.Parameters.AddWithValue("$type", room.GetType().Name.Replace("Room", ""));
        insert.ExecuteNonQuery();
    }

    public void AssignRoom(int roomNumber)
    {
        var room = GetRooms().FirstOrDefault(r => r.RoomNumber == roomNumber);

        if (room == null)
            throw new KeyNotFoundException("Room not found.");

        room.AssignRoom(); // throws if already occupied

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Rooms SET IsOccupied = 1 WHERE RoomNumber = $number";
        command.Parameters.AddWithValue("$number", roomNumber);
        command.ExecuteNonQuery();
    }

    // Rooms nga walay overlapping nga active reservation sa gipili nga dates
    public List<object> GetAvailableRooms(string checkIn, string checkOut)
    {
        var result = new List<object>();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT r.RoomNumber, t.TypeName
            FROM Rooms r
            JOIN RoomTypes t ON t.TypeId = r.TypeId
            WHERE NOT EXISTS (
                SELECT 1 FROM Reservations x
                WHERE x.RoomNumber = r.RoomNumber
                  AND x.Status IN ('Confirmed', 'CheckedIn')
                  AND $checkIn  < x.CheckOut
                  AND $checkOut > x.CheckIn
            )
            ORDER BY r.RoomNumber";
        command.Parameters.AddWithValue("$checkIn", checkIn);
        command.Parameters.AddWithValue("$checkOut", checkOut);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new
            {
                roomNumber = reader.GetInt32(0),
                type = reader.GetString(1)
            });
        }

        return result;
    }

    public int AddReservation(string guestName, string email, int roomNumber,
                              string checkIn, string checkOut)
    {
        if (string.IsNullOrWhiteSpace(guestName))
            throw new ArgumentException("Guest name is required.");
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");
        if (!DateTime.TryParse(checkIn, out var inDate) ||
            !DateTime.TryParse(checkOut, out var outDate))
            throw new ArgumentException("Invalid dates.");
        if (outDate <= inDate)
            throw new ArgumentException("Check-out must be after check-in.");

        using var connection = OpenConnection();
        using var tx = connection.BeginTransaction();

        try
        {
            // 1. Hanapa ang guest pinaagi sa email; himoa kung wala pa
            long guestId;
            using (var find = connection.CreateCommand())
            {
                find.Transaction = tx;
                find.CommandText = "SELECT GuestId FROM Guests WHERE Email = $email COLLATE NOCASE";
                find.Parameters.AddWithValue("$email", email.Trim());
                var existing = find.ExecuteScalar();

                if (existing != null)
                {
                    guestId = Convert.ToInt64(existing);
                }
                else
                {
                    using var insertGuest = connection.CreateCommand();
                    insertGuest.Transaction = tx;
                    insertGuest.CommandText =
                        "INSERT INTO Guests (FullName, Email) VALUES ($name, $email); SELECT last_insert_rowid();";
                    insertGuest.Parameters.AddWithValue("$name", guestName.Trim());
                    insertGuest.Parameters.AddWithValue("$email", email.Trim());
                    guestId = Convert.ToInt64(insertGuest.ExecuteScalar());
                }
            }

            // 2. I-insert ang reservation (ang trigger mo-block kung double-booked)
            long reservationId;
            using (var insert = connection.CreateCommand())
            {
                insert.Transaction = tx;
                insert.CommandText = @"
                    INSERT INTO Reservations (GuestId, RoomNumber, CheckIn, CheckOut, Status)
                    VALUES ($guest, $room, $in, $out, 'Confirmed');
                    SELECT last_insert_rowid();";
                insert.Parameters.AddWithValue("$guest", guestId);
                insert.Parameters.AddWithValue("$room", roomNumber);
                insert.Parameters.AddWithValue("$in", inDate.ToString("yyyy-MM-dd"));
                insert.Parameters.AddWithValue("$out", outDate.ToString("yyyy-MM-dd"));
                reservationId = Convert.ToInt64(insert.ExecuteScalar());
            }

            tx.Commit();
            return (int)reservationId;
        }
        catch (SqliteException ex) when (ex.Message.Contains("already reserved"))
        {
            tx.Rollback();
            throw new InvalidOperationException("Room is already reserved for those dates.");
        }
        catch (SqliteException ex) when (ex.Message.Contains("FOREIGN KEY"))
        {
            tx.Rollback();
            throw new KeyNotFoundException("Room not found.");
        }
    }

    public void CancelReservation(int reservationId)
    {
        using var connection = OpenConnection();

        string? status;
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT Status FROM Reservations WHERE ReservationId = $id";
            check.Parameters.AddWithValue("$id", reservationId);
            status = check.ExecuteScalar() as string;
        }

        if (status == null)
            throw new KeyNotFoundException("Reservation not found.");
        if (status != "Confirmed")
            throw new InvalidOperationException($"Cannot cancel a reservation that is {status}.");

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE Reservations SET Status = 'Cancelled' WHERE ReservationId = $id";
        update.Parameters.AddWithValue("$id", reservationId);
        update.ExecuteNonQuery();
    }

    public void AddGuest(string fullName, string email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Guest name is required.");
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");

        using var connection = OpenConnection();

        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Guests WHERE Email = $email COLLATE NOCASE";
            check.Parameters.AddWithValue("$email", email.Trim());
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                throw new InvalidOperationException("A guest with that email already exists.");
        }

        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO Guests (FullName, Email, Phone) VALUES ($name, $email, $phone)";
        insert.Parameters.AddWithValue("$name", fullName.Trim());
        insert.Parameters.AddWithValue("$email", email.Trim());
        insert.Parameters.AddWithValue("$phone", string.IsNullOrWhiteSpace(phone) ? DBNull.Value : phone.Trim());
        insert.ExecuteNonQuery();
    }

        private static void ValidateGuest(string fullName, string email)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Guest name is required.");
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");
    }

    public void UpdateGuest(int guestId, string fullName, string email, string? phone)
    {
        ValidateGuest(fullName, email);

        using var connection = OpenConnection();

        // The new email must not belong to a different guest
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Guests WHERE Email = $email COLLATE NOCASE AND GuestId <> $id";
            check.Parameters.AddWithValue("$email", email.Trim());
            check.Parameters.AddWithValue("$id", guestId);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Another guest already uses that email.");
        }

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE Guests SET FullName = $name, Email = $email, Phone = $phone WHERE GuestId = $id";
        update.Parameters.AddWithValue("$name", fullName.Trim());
        update.Parameters.AddWithValue("$email", email.Trim());
        update.Parameters.AddWithValue("$phone", string.IsNullOrWhiteSpace(phone) ? DBNull.Value : phone.Trim());
        update.Parameters.AddWithValue("$id", guestId);

        if (update.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException("Guest not found.");
    }
    // Tanang guests (apil ang walay reservation), gikan sa Guests table
    public List<(int Id, string Name, string Email, string? Phone)> GetAllGuests()
{
    var list = new List<(int, string, string, string?)>();

    using var connection = OpenConnection();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT GuestId, FullName, Email, Phone FROM Guests ORDER BY FullName";

    using var reader = command.ExecuteReader();
    while (reader.Read())
    {
        list.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                  reader.IsDBNull(3) ? null : reader.GetString(3)));
    }
    return list;
}

        // Room board: status, guest nga naa sa sulod, ug reservation nga pwede na i-check-in karon
    public List<object> GetRoomBoard()
    {
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var list = new List<object>();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT r.RoomNumber, t.TypeName,
              (SELECT x.ReservationId FROM Reservations x
                WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'CheckedIn' LIMIT 1),
              (SELECT g.FullName FROM Reservations x JOIN Guests g ON g.GuestId = x.GuestId
                WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'CheckedIn' LIMIT 1),
              (SELECT x.CheckOut FROM Reservations x
                WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'CheckedIn' LIMIT 1),
              (SELECT x.ReservationId FROM Reservations x
                WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'Confirmed'
                  AND x.CheckIn <= $today AND x.CheckOut > $today
                ORDER BY x.CheckIn LIMIT 1),
              (SELECT g.FullName FROM Reservations x JOIN Guests g ON g.GuestId = x.GuestId
                WHERE x.RoomNumber = r.RoomNumber AND x.Status = 'Confirmed'
                  AND x.CheckIn <= $today AND x.CheckOut > $today
                ORDER BY x.CheckIn LIMIT 1)
            FROM Rooms r
            JOIN RoomTypes t ON t.TypeId = r.TypeId
            ORDER BY r.RoomNumber";
        command.Parameters.AddWithValue("$today", today);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            int roomNumber = reader.GetInt32(0);
            string typeName = reader.GetString(1);
            Room room = CreateRoom(roomNumber, typeName);
            bool occupied = !reader.IsDBNull(2);

            list.Add(new
            {
                roomNumber,
                roomName = room.RoomName,
                roomType = typeName,
                price = room.CalculatePrice(),
                status = occupied ? "Occupied" : "Available",
                guest = reader.IsDBNull(3) ? null : reader.GetString(3),
                until = reader.IsDBNull(4) ? null : reader.GetString(4),
                occupiedReservationId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2),
                pendingGuest = reader.IsDBNull(6) ? null : reader.GetString(6),
                pendingReservationId = reader.IsDBNull(5) ? (int?)null : reader.GetInt32(5)
            });
        }

        return list;
    }

    public void CheckIn(int reservationId)
    {
        using var connection = OpenConnection();

        string? status = null, checkIn = null, checkOut = null;
        int roomNumber = 0;

        using (var q = connection.CreateCommand())
        {
            q.CommandText = "SELECT Status, RoomNumber, CheckIn, CheckOut FROM Reservations WHERE ReservationId = $id";
            q.Parameters.AddWithValue("$id", reservationId);
            using var r = q.ExecuteReader();
            if (!r.Read())
                throw new KeyNotFoundException("Reservation not found.");
            status = r.GetString(0);
            roomNumber = r.GetInt32(1);
            checkIn = r.GetString(2);
            checkOut = r.GetString(3);
        }

        var today = DateTime.Today.ToString("yyyy-MM-dd");

        if (status != "Confirmed")
            throw new InvalidOperationException($"Cannot check in a reservation that is {status}.");
        if (string.CompareOrdinal(checkIn, today) > 0)
            throw new InvalidOperationException($"Too early to check in. Check-in date is {checkIn}.");
        if (string.CompareOrdinal(checkOut, today) <= 0)
            throw new InvalidOperationException("This reservation has already ended.");

        using (var busy = connection.CreateCommand())
        {
            busy.CommandText = "SELECT COUNT(*) FROM Reservations WHERE RoomNumber = $room AND Status = 'CheckedIn'";
            busy.Parameters.AddWithValue("$room", roomNumber);
            if (Convert.ToInt32(busy.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Room is still occupied by another guest.");
        }

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE Reservations SET Status = 'CheckedIn' WHERE ReservationId = $id";
        update.Parameters.AddWithValue("$id", reservationId);
        update.ExecuteNonQuery();
    }

    public void CheckOut(int reservationId)
    {
        using var connection = OpenConnection();

        string? status;
        using (var q = connection.CreateCommand())
        {
            q.CommandText = "SELECT Status FROM Reservations WHERE ReservationId = $id";
            q.Parameters.AddWithValue("$id", reservationId);
            status = q.ExecuteScalar() as string;
        }

        if (status == null)
            throw new KeyNotFoundException("Reservation not found.");
        if (status != "CheckedIn")
            throw new InvalidOperationException("Only a checked-in guest can be checked out.");

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE Reservations SET Status = 'CheckedOut' WHERE ReservationId = $id";
        update.Parameters.AddWithValue("$id", reservationId);
        update.ExecuteNonQuery();
    }

    private static Room CreateRoom(int roomNumber, string roomType)
    {
        return roomType.ToLower() switch
        {
            "standard" => new StandardRoom(roomNumber),
            "deluxe" => new DeluxeRoom(roomNumber),
            "suite" => new SuiteRoom(roomNumber),
            _ => throw new ArgumentException("Invalid room type.")
        };
    }

    public object GetReport(string? from, string? to)
{
    DateTime start = DateTime.TryParse(from, out var f) ? f : DateTime.MinValue;
    DateTime end   = DateTime.TryParse(to, out var t) ? t : DateTime.MaxValue;

    var inRange = GetReservations()
        .Where(r => r.CheckIn >= start && r.CheckIn <= end)
        .ToList();

    var active = inRange.Where(r => r.Status != "Cancelled").ToList();

    return new
    {
        from, to,
        totalReservations = inRange.Count,
        confirmed  = inRange.Count(r => r.Status == "Confirmed"),
        checkedIn  = inRange.Count(r => r.Status == "CheckedIn"),
        checkedOut = inRange.Count(r => r.Status == "CheckedOut"),
        cancelled  = inRange.Count(r => r.Status == "Cancelled"),
        totalNights = active.Sum(r => r.Nights),
        totalRevenue = active.Sum(r => r.TotalPrice),
        byRoom = active
            .GroupBy(r => r.RoomNumber)
            .Select(g => new { roomNumber = g.Key, bookings = g.Count(), revenue = g.Sum(r => r.TotalPrice) })
            .OrderByDescending(x => x.revenue)
    };
}

}
