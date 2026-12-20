using Microsoft.Data.Sqlite;

namespace LuxeStay.Services;

// Shared database access used by every service.
public static class Db
{
    // The database file is created in the folder where you run "dotnet run" (the LuxeStay folder).
    private static readonly string ConnectionString =
        $"Data Source={Path.Combine(Directory.GetCurrentDirectory(), "luxestay.db")};Foreign Keys=True";

    private static readonly object InitLock = new();
    private static bool _initialized;

    public static SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    // Creates the tables (and sample data on first run) from Database/schema.sql.
    // Safe to call many times: it only runs once, and the script itself is repeatable.
    public static void Initialize()
{
    lock (InitLock)
    {
        if (_initialized)
            return;

        var schemaPath = Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql");
        using var connection = Open();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = File.ReadAllText(schemaPath);
            command.ExecuteNonQuery();
        }

        // Migration: add Role column sa existing database. Ang unang user mahimong Admin.
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Users') WHERE name = 'Role'";
            if (Convert.ToInt32(check.ExecuteScalar()) == 0)
            {
                using var alter = connection.CreateCommand();
                alter.CommandText = @"
                    ALTER TABLE Users ADD COLUMN Role TEXT NOT NULL DEFAULT 'Receptionist';
                    UPDATE Users SET Role = 'Admin'
                    WHERE UserId = (SELECT MIN(UserId) FROM Users);";
                alter.ExecuteNonQuery();
            }
        }

        _initialized = true;
    }
}
}
