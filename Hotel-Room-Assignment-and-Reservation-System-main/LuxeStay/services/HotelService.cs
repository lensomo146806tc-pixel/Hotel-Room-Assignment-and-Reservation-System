using LuxeStay.Models;
using Microsoft.Data.Sqlite;

namespace LuxeStay.Services;

public class HotelService
{
    // The database file is created in the folder where you run "dotnet run" (the LuxeStay folder).
    private readonly string _connectionString =
        $"Data Source={Path.Combine(Directory.GetCurrentDirectory(), "luxestay.db")};Foreign Keys=True";

    public HotelService()
    {
        InitializeDatabase();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    // Creates the tables (and sample data on first run) from Database/schema.sql.
    private void InitializeDatabase()
    {
        var schemaPath = Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql");
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = File.ReadAllText(schemaPath);
        command.ExecuteNonQuery();
    }

    public List<Room> GetRooms()
    {
        var rooms = new List<Room>();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT r.RoomNumber, t.TypeName, r.IsOccupied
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
            SELECT ReservationId, GuestName, Email, RoomNumber, CheckIn, CheckOut, Status
            FROM vw_Reservations
            ORDER BY ReservationId";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            reservations.Add(new Reservation
            {
                ReservationId = reader.GetInt32(0),
                GuestName = reader.GetString(1),
                Email = reader.GetString(2),
                RoomNumber = reader.GetInt32(3),
                CheckIn = DateTime.Parse(reader.GetString(4)),
                CheckOut = DateTime.Parse(reader.GetString(5)),
                Status = reader.GetString(6)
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
                (SELECT COUNT(*) FROM Rooms WHERE IsOccupied = 0),
                (SELECT COUNT(*) FROM Rooms WHERE IsOccupied = 1),
                (SELECT COUNT(*) FROM Reservations)";

        using var reader = command.ExecuteReader();
        reader.Read();

        return new
        {
            totalRooms = reader.GetInt32(0),
            availableRooms = reader.GetInt32(1),
            occupiedRooms = reader.GetInt32(2),
            totalReservations = reader.GetInt32(3)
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
}
