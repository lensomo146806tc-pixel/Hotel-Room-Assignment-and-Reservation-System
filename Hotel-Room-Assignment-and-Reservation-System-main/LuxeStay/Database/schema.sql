-- LuxeStay database schema (SQLite)
-- Safe to run repeatedly: every statement is IF NOT EXISTS / INSERT OR IGNORE.

PRAGMA foreign_keys = ON;

-- Staff accounts for the login / signup pages. Passwords are stored hashed (PBKDF2), never as plain text.
CREATE TABLE IF NOT EXISTS Users (
    UserId       INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName     TEXT    NOT NULL,
    Email        TEXT    NOT NULL UNIQUE COLLATE NOCASE,
    PasswordHash TEXT    NOT NULL,
    Role         TEXT    NOT NULL DEFAULT 'Receptionist',
    CreatedAt    TEXT    NOT NULL DEFAULT (datetime('now'))
);

-- Room categories and their pricing (mirrors StandardRoom / DeluxeRoom / SuiteRoom)
CREATE TABLE IF NOT EXISTS RoomTypes (
    TypeId      INTEGER PRIMARY KEY AUTOINCREMENT,
    TypeName    TEXT    NOT NULL UNIQUE,            -- Standard, Deluxe, Suite
    RoomName    TEXT    NOT NULL,                   -- Display name
    BasePrice   REAL    NOT NULL CHECK (BasePrice >= 0),
    Surcharge   REAL    NOT NULL DEFAULT 0 CHECK (Surcharge >= 0)
);

CREATE TABLE IF NOT EXISTS Rooms (
    RoomNumber  INTEGER PRIMARY KEY CHECK (RoomNumber > 0),
    TypeId      INTEGER NOT NULL,
    IsOccupied  INTEGER NOT NULL DEFAULT 0 CHECK (IsOccupied IN (0, 1)),
    FOREIGN KEY (TypeId) REFERENCES RoomTypes (TypeId)
);

CREATE TABLE IF NOT EXISTS Guests (
    GuestId     INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName    TEXT    NOT NULL,
    Email       TEXT    NOT NULL UNIQUE,
    Phone       TEXT,
    CreatedAt   TEXT    NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS Reservations (
    ReservationId INTEGER PRIMARY KEY AUTOINCREMENT,
    GuestId       INTEGER NOT NULL,
    RoomNumber    INTEGER NOT NULL,
    CheckIn       TEXT    NOT NULL,                 -- yyyy-MM-dd
    CheckOut      TEXT    NOT NULL,                 -- yyyy-MM-dd
    Status        TEXT    NOT NULL DEFAULT 'Confirmed'
                  CHECK (Status IN ('Confirmed', 'CheckedIn', 'CheckedOut', 'Cancelled')),
    CreatedAt     TEXT    NOT NULL DEFAULT (datetime('now')),
    CHECK (CheckOut > CheckIn),
    FOREIGN KEY (GuestId)    REFERENCES Guests (GuestId),
    FOREIGN KEY (RoomNumber) REFERENCES Rooms (RoomNumber)
);

CREATE INDEX IF NOT EXISTS IX_Reservations_Room_Dates ON Reservations (RoomNumber, CheckIn, CheckOut);
CREATE INDEX IF NOT EXISTS IX_Reservations_Guest      ON Reservations (GuestId);

-- Prevent double-booking: block overlapping active reservations for the same room.
CREATE TRIGGER IF NOT EXISTS TR_Reservations_NoOverlap
BEFORE INSERT ON Reservations
WHEN EXISTS (
    SELECT 1 FROM Reservations r
    WHERE r.RoomNumber = NEW.RoomNumber
      AND r.Status IN ('Confirmed', 'CheckedIn')
      AND NEW.Status IN ('Confirmed', 'CheckedIn')
      AND NEW.CheckIn  < r.CheckOut
      AND NEW.CheckOut > r.CheckIn
)
BEGIN
    SELECT RAISE(ABORT, 'Room is already reserved for those dates.');
END;

-- Convenience view used by the API
CREATE VIEW IF NOT EXISTS vw_Reservations AS
SELECT r.ReservationId, g.FullName AS GuestName, g.Email, r.RoomNumber,
       r.CheckIn, r.CheckOut, r.Status
FROM Reservations r
JOIN Guests g ON g.GuestId = r.GuestId;

-- ---------- Seed data (same as the old in-memory sample data) ----------
INSERT OR IGNORE INTO RoomTypes (TypeId, TypeName, RoomName, BasePrice, Surcharge) VALUES
    (1, 'Standard', 'Standard Room', 1500, 0),
    (2, 'Deluxe',   'Deluxe Room',   2500, 500),
    (3, 'Suite',    'Luxury Suite',  4000, 1500);

INSERT OR IGNORE INTO Rooms (RoomNumber, TypeId, IsOccupied) VALUES
    (101, 1, 0), (102, 1, 0), (103, 1, 0),
    (201, 2, 1), (202, 2, 0),
    (301, 3, 0);

INSERT OR IGNORE INTO Guests (GuestId, FullName, Email) VALUES
    (1, 'Olivia Smith', 'olivia@example.com');

INSERT INTO Reservations (ReservationId, GuestId, RoomNumber, CheckIn, CheckOut, Status)
SELECT 1001, 1, 201, date('now'), date('now', '+3 days'), 'Confirmed'
WHERE NOT EXISTS (SELECT 1 FROM Reservations WHERE ReservationId = 1001);
