using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace LuxeStay.Services;

public record AuthUser(int UserId, string FullName, string Email, string Role);

public class AuthService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    // Used so a wrong email takes about as long to reject as a wrong password.
    private static readonly string DummyHash = HashPassword("not-a-real-password");

    public AuthService()
    {
        Db.Initialize();
    }

    // Creates a new account. Throws ArgumentException for bad input and
    // InvalidOperationException if the email is already registered.
    public AuthUser Register(string? fullName, string? email, string? password)
    {
        fullName = fullName?.Trim() ?? "";
        email = email?.Trim().ToLowerInvariant() ?? "";

        if (fullName == "")
            throw new ArgumentException("Full name is required.");

        if (!IsValidEmail(email))
            throw new ArgumentException("Please enter a valid email address.");

        if (string.IsNullOrEmpty(password) || password.Length < 8)
            throw new ArgumentException("Password must contain at least 8 characters.");

        using var connection = Db.Open();

// Ang unang account mahimong Admin, ang uban Receptionist
string role;
using (var count = connection.CreateCommand())
{
    count.CommandText = "SELECT COUNT(*) FROM Users";
    role = Convert.ToInt32(count.ExecuteScalar()) == 0 ? "Admin" : "Receptionist";
}

using var command = connection.CreateCommand();
command.CommandText = @"
    INSERT INTO Users (FullName, Email, PasswordHash, Role)
    VALUES ($name, $email, $hash, $role);
    SELECT last_insert_rowid();";
command.Parameters.AddWithValue("$name", fullName);
command.Parameters.AddWithValue("$email", email);
command.Parameters.AddWithValue("$hash", HashPassword(password));
command.Parameters.AddWithValue("$role", role);

try
{
    int userId = Convert.ToInt32(command.ExecuteScalar());
    return new AuthUser(userId, fullName, email, role);
}
catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
{
    throw new InvalidOperationException("An account with this email already exists.");
}
    }

    // Returns the user if the email and password are correct, otherwise null.
    public AuthUser? Login(string? email, string? password)
    {
        email = email?.Trim().ToLowerInvariant() ?? "";
        password ??= "";

        using var connection = Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT UserId, FullName, Email, PasswordHash, Role FROM Users WHERE Email = $email";
        command.Parameters.AddWithValue("$email", email);

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            VerifyPassword(password, DummyHash);
            return null;
        }

        string storedHash = reader.GetString(3);

        if (!VerifyPassword(password, storedHash))
            return null;

        return new AuthUser(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(4));
    }

    // Format: PBKDF2$iterations$salt$hash  (salt and hash are Base64)
    private static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return $"PBKDF2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split('$');

        if (parts.Length != 4 || parts[0] != "PBKDF2" || !int.TryParse(parts[1], out int iterations))
            return false;

        byte[] salt = Convert.FromBase64String(parts[2]);
        byte[] expected = Convert.FromBase64String(parts[3]);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static bool IsValidEmail(string email)
    {
        int at = email.IndexOf('@');

        return at > 0
            && !email.Contains(' ')
            && email.IndexOf('.', at) > at + 1
            && !email.EndsWith('.');
    }
}
