using FasorHub.Models;
using FasorHub.Services;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Data;

// Fills an empty database with demo accounts, facilities, sessions, and bookings dated relative to today
public static class Seeder
{
    // Does nothing when any user exists, so real data is never overwritten
    public static async Task<bool> SeedIfEmptyAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync())
        {
            return false;
        }
        await db.InTransactionAsync(() => SeedAsync(db));
        return true;
    }

    // One sample booking: day offsets count from today, times are (days ago, hour, minute)
    private record Row(string Email, int Facility, int DayOffset, int[] Slots, BookingStatus Status, (int Days, int H, int M) Created,
        string Purpose, BookingStatus? Previous = null, string? CancelReason = null, (int Days, int H, int M)? CancelAt = null,
        string? RejectReason = null);

    private static async Task SeedAsync(AppDbContext db)
    {
        string hash = Passwords.Hash("password");
        db.Users.AddRange(
            new User { Name = "Alice Johnson", Email = "alice@example.com", Password = hash, Role = Role.Borrower, Identity = "5025251101", Phone = "0812-3456-7890" },
            new User { Name = "Bob Smith", Email = "bob@example.com", Password = hash, Role = Role.Borrower, Identity = "5025251102", Phone = "0813-1111-2222" },
            new User { Name = "Carol Davis", Email = "carol@example.com", Password = hash, Role = Role.Borrower, Identity = "Example Student Association", Phone = "0857-3333-4444" },
            new User { Name = "Facility Manager", Email = "manager@example.com", Password = hash, Role = Role.Manager });

        var futsal = new FacilityType { Name = "Futsal" };
        var basketball = new FacilityType { Name = "Basketball" };
        var badminton = new FacilityType { Name = "Badminton" };
        var tennis = new FacilityType { Name = "Tennis" };
        var facilities = new List<Facility>
        {
            new() { Name = "Lapangan Futsal A", Type = futsal },
            new() { Name = "Lapangan Basket A", Type = basketball },
            new() { Name = "Lapangan Badminton 1", Type = badminton },
            new() { Name = "Lapangan Tenis 1", Type = tennis },
        };
        db.Facilities.AddRange(facilities);

        // 35 days of sessions starting 13 days ago; a few are closed so the calendar shows every status
        DateOnly today = Clock.Today();
        DateOnly first = today.AddDays(-13);
        for (int position = 0; position < facilities.Count; position++)
        {
            for (int day = 0; day < 35; day++)
            {
                int offset = day - 13;
                for (int index = 0; index < ScheduleService.Sessions.Count; index++)
                {
                    var (start, end) = ScheduleService.Sessions[index];
                    bool closed = (position == 0 && offset == 3 && index >= 2) || (position == 1 && offset == 7);
                    facilities[position].TimeSlots.Add(new TimeSlot
                    {
                        Date = first.AddDays(day),
                        StartTime = start,
                        EndTime = end,
                        Status = closed ? SlotStatus.Closed : SlotStatus.Available,
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        const BookingStatus ap = BookingStatus.Approved;
        const BookingStatus pe = BookingStatus.PendingVerification;
        const BookingStatus pc = BookingStatus.PendingCancellation;
        Row[] rows =
        [
            new("alice@example.com", 1, -5, [0], ap, (7, 9, 10), "Regular futsal practice"),
            new("alice@example.com", 2, 3, [0, 3], BookingStatus.Rejected, (1, 8, 5), "Basketball practice", RejectReason: Messages.Get("p16")),
            new("alice@example.com", 1, 4, [1], pe, (1, 8, 15), "Futsal practice"),
            new("alice@example.com", 4, 5, [2], ap, (2, 10, 30), "Tennis sparring"),
            new("bob@example.com", 1, 4, [1], pe, (1, 9, 40), "Lecturer sports activity"),
            new("bob@example.com", 3, 4, [2, 3], pe, (1, 11, 0), "Badminton practice"),
            new("carol@example.com", 4, 6, [0], pc, (3, 13, 0), "Tennis practice", ap, "The event was cancelled", (0, 7, 30)),
            new("carol@example.com", 1, 8, [1], pc, (2, 15, 20), "Futsal practice", pe, "Clashes with a class schedule", (0, 8, 45)),
            new("carol@example.com", 2, -3, [2], BookingStatus.Cancelled, (6, 12, 0), "Basketball practice", ap, "Rain", (4, 9, 0)),
            new("carol@example.com", 2, -4, [0], BookingStatus.Rejected, (7, 12, 0), "Basketball practice", RejectReason: "The court is in use for another activity"),
            new("bob@example.com", 2, 9, [0, 1, 2, 3], ap, (5, 10, 0), "Internal tournament"),
            new("bob@example.com", 1, -3, [1], pe, (6, 16, 0), "Lecturer futsal practice"),
            new("carol@example.com", 4, -2, [1], pc, (5, 9, 0), "Tennis practice", ap, "The activity was moved", (3, 8, 0)),
        ];

        var users = await db.Users.ToDictionaryAsync(u => u.Email);
        foreach (var row in rows)
        {
            var user = users[row.Email];
            var facility = facilities[row.Facility - 1];
            DateOnly date = today.AddDays(row.DayOffset);
            var daySlots = facility.TimeSlots.Where(s => s.Date == date).OrderBy(s => s.StartTime).ToList();
            var booking = new Booking
            {
                UserId = user.Id,
                OrganizationUnit = user.Identity == "Example Student Association" ? "Example Student Association" : "Informatics Student",
                ParticipantCount = 10,
                Contact = user.Phone ?? "",
                Purpose = row.Purpose,
                Status = row.Status,
                RejectionReason = row.RejectReason,
                CancellationReason = row.CancelReason,
                PreviousStatus = row.Previous,
                CancellationRequestedAt = row.CancelAt is { } at ? At(today, at) : null,
                CreatedAt = At(today, row.Created),
            };
            // Approved bookings, and cancellations of approved ones, hold their sessions
            bool holds = row.Status == ap || (row.Status == pc && row.Previous == ap);
            foreach (int index in row.Slots)
            {
                booking.TimeSlots.Add(daySlots[index]);
                if (holds)
                {
                    daySlots[index].Status = SlotStatus.Occupied;
                }
            }
            db.Bookings.Add(booking);
        }
        await db.SaveChangesAsync();
    }

    private static DateTime At(DateOnly today, (int Days, int H, int M) time) =>
        today.AddDays(-time.Days).ToDateTime(new TimeOnly(time.H, time.M));
}
