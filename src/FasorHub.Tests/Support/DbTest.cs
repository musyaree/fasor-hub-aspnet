using FasorHub.Data;
using FasorHub.Models;
using FasorHub.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

// One test at a time: they share one database
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace FasorHub.Tests.Support;

// Base of every test that needs the database: it is emptied first, the clock is real, and helpers add the rows a test needs.
// Every service property builds a new service on a new context, so nothing a test reads is stale.
public abstract class DbTest : IDisposable
{
    private readonly List<AppDbContext> contexts = [];

    protected DbTest(bool seed = false)
    {
        Clock.Reset();
        TestDb.Fresh(seed);
    }

    public virtual void Dispose()
    {
        Clock.Reset();
        lock (contexts)
        {
            contexts.ForEach(c => c.Dispose());
        }
        GC.SuppressFinalize(this);
    }

    protected static DateOnly Today => Clock.Today();

    protected AppDbContext Db()
    {
        var db = TestDb.NewContext();
        lock (contexts)
        {
            contexts.Add(db);
        }
        return db;
    }

    protected AuthService Auth => new(Db());
    protected ScheduleService Schedule => new(Db(), NullLogger<ScheduleService>.Instance);
    protected BorrowerBookingService Booking => new(Db());
    protected BookingReviewService Review => new(Db(), NullLogger<BookingReviewService>.Instance);
    protected FacilityTypeService Types => new(Db());
    protected ReportService Report => new(Db());
    protected ManageScheduleService Manage => new(Db());

    protected FacilityService Facilities
    {
        get
        {
            var db = Db();
            return new FacilityService(db, new ScheduleService(db, NullLogger<ScheduleService>.Instance));
        }
    }

    // ---- rows ----

    protected long AddUser(string email = "user@example.test", Role role = Role.Borrower, string name = "Test User")
    {
        using var db = TestDb.NewContext();
        var user = new User { Name = name, Email = email, Password = "not-a-real-hash", Role = role, Identity = "5025251101", Phone = "0812-3456-7890" };
        db.Users.Add(user);
        db.SaveChanges();
        return user.Id;
    }

    protected long AddType(string name = "Futsal")
    {
        using var db = TestDb.NewContext();
        var type = new FacilityType { Name = name };
        db.FacilityTypes.Add(type);
        db.SaveChanges();
        return type.Id;
    }

    // A facility with `days` days of sessions starting `startOffset` days from today (a negative offset gives past days)
    protected long AddFacility(string name = "Court A1", string type = "Futsal", int days = 0, int startOffset = 0)
    {
        using var db = TestDb.NewContext();
        var found = db.FacilityTypes.FirstOrDefault(t => t.Name == type);
        long typeId = found?.Id ?? AddType(type);
        var facility = new Facility { Name = name, TypeId = typeId };
        db.Facilities.Add(facility);
        db.SaveChanges();
        if (days > 0)
        {
            Schedule.GenerateSlotsAsync(facility.Id, Today.AddDays(startOffset), days).GetAwaiter().GetResult();
        }
        return facility.Id;
    }

    // The four session ids of a day, earliest first
    protected List<long> Slots(long facilityId, int dayOffset = 1)
    {
        var date = Today.AddDays(dayOffset);
        using var db = TestDb.NewContext();
        return db.TimeSlots.Where(s => s.FacilityId == facilityId && s.Date == date).OrderBy(s => s.StartTime).Select(s => s.Id).ToList();
    }

    // Inserts a booking linked to the given sessions without changing the sessions themselves
    protected long AddBooking(long userId, IEnumerable<long> slotIds, BookingStatus status = BookingStatus.PendingVerification,
        BookingStatus? previous = null, DateTime? createdAt = null, DateTime? cancelRequestedAt = null, string? cancelReason = null)
    {
        using var db = TestDb.NewContext();
        var wanted = slotIds.ToList();
        var booking = new Booking
        {
            UserId = userId,
            OrganizationUnit = "Unit",
            ParticipantCount = 10,
            Contact = "0812",
            Purpose = "Practice",
            Status = status,
            PreviousStatus = previous,
            CancellationReason = cancelReason,
            CancellationRequestedAt = cancelRequestedAt,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            TimeSlots = db.TimeSlots.Where(s => wanted.Contains(s.Id)).ToList(),
        };
        db.Bookings.Add(booking);
        db.SaveChanges();
        return booking.Id;

    }

    protected void SetSlots(IEnumerable<long> slotIds, SlotStatus status)
    {
        var wanted = slotIds.ToList();
        using var db = TestDb.NewContext();
        db.TimeSlots.Where(s => wanted.Contains(s.Id)).ExecuteUpdate(s => s.SetProperty(x => x.Status, status));
    }

    protected SlotStatus SlotStatusOf(long slotId)
    {
        using var db = TestDb.NewContext();
        return db.TimeSlots.Where(s => s.Id == slotId).Select(s => s.Status).Single();
    }

    protected Booking BookingOf(long bookingId)
    {
        using var db = TestDb.NewContext();
        return db.Bookings.AsNoTracking().Single(b => b.Id == bookingId);
    }

    protected BookingStatus StatusOf(long bookingId) => BookingOf(bookingId).Status;

    // ---- assertions ----

    // The call must fail with this exception type and catalog message key
    protected static async Task Fails<T>(string key, Func<Task> action) where T : AppException
    {
        var error = await Assert.ThrowsAsync<T>(action);
        Assert.Equal(key, error.MessageKey);
    }

    protected static Task Invalid(string key, Func<Task> action) => Fails<ValidationException>(key, action);

    // "ok", the message key of a rule that refused the call, or the unexpected error
    protected static async Task<string> Outcome(Func<Task> action)
    {
        try
        {
            await action();
            return "ok";
        }
        catch (AppException e)
        {
            return e.MessageKey;
        }
        catch (Exception e)
        {
            return "error: " + e.GetType().Name + " " + e.Message;
        }
    }

    // Starts every call at the same moment on its own thread and returns the outcomes
    protected static async Task<string[]> Race(int count, Func<int, Task> action)
    {
        var gate = new TaskCompletionSource();
        var tasks = Enumerable.Range(0, count)
            .Select(i => Task.Run(async () =>
            {
                await gate.Task;
                return await Outcome(() => action(i));
            }))
            .ToArray();
        await Task.Delay(100);
        gate.SetResult();
        return await Task.WhenAll(tasks);
    }
}
