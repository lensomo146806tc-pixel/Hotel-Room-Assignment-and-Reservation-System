namespace LuxeStay.Models;

// ABSTRACTION + INHERITANCE: common data/behavior sa tanang users
public abstract class User
{
    public int UserId { get; }
    public string FullName { get; }
    public string Email { get; }

    public abstract string Role { get; }

    // POLYMORPHISM: lahi ang permissions kada role
    public abstract IReadOnlyList<string> Permissions { get; }

    protected User(int userId, string fullName, string email)
    {
        UserId = userId;
        FullName = fullName;
        Email = email;
    }

    public bool Can(string permission) => Permissions.Contains(permission);

    public static User Create(int userId, string fullName, string email, string role) => role switch
    {
        "Admin" => new Admin(userId, fullName, email),
        _ => new Receptionist(userId, fullName, email)   // least privilege
    };
}

public class Admin : User
{
    public Admin(int id, string name, string email) : base(id, name, email) { }

    public override string Role => "Admin";
    public override IReadOnlyList<string> Permissions { get; } =
        new[] { "manage_rooms", "view_reports", "assign_rooms", "manage_reservations", "manage_guests" };
}

public class Receptionist : User
{
    public Receptionist(int id, string name, string email) : base(id, name, email) { }

    public override string Role => "Receptionist";
    public override IReadOnlyList<string> Permissions { get; } =
        new[] { "assign_rooms", "manage_reservations", "manage_guests" };
}