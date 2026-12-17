using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Calendar grids, the sessions of one day, and keeping every facility stocked with sessions
public class ScheduleService(AppDbContext db, ILogger<ScheduleService> log)
{
    // Every day has four two hour sessions
    public static readonly IReadOnlyList<(TimeOnly Start, TimeOnly End)> Sessions =
    [
        (new(8, 0), new(10, 0)),
        (new(10, 0), new(12, 0)),
        (new(13, 0), new(15, 0)),
        (new(15, 0), new(17, 0)),
    ];

    // Number of days of sessions every facility keeps, counting today
    public const int SlotDays = 35;

    // Adds the missing sessions of one facility for a number of days and returns how many were new.
    // Existing sessions are never touched whatever their status, so running it twice is harmless.
    public async Task<int> GenerateSlotsAsync(long facilityId, DateOnly from, int days)
    {
        DateOnly to = from.AddDays(days - 1);
        var existing = (await db.TimeSlots
                .Where(s => s.FacilityId == facilityId && s.Date >= from && s.Date <= to)
                .Select(s => new { s.Date, s.StartTime })
                .ToListAsync())
            .Select(s => (s.Date, s.StartTime))
            .ToHashSet();

        var rows = new List<string>();
        var values = new List<object>();
        for (int day = 0; day < days; day++)
        {
            DateOnly date = from.AddDays(day);
            foreach (var (start, end) in Sessions)
            {
                if (existing.Contains((date, start)))
                {
                    continue;
                }
                int n = values.Count;
                rows.Add($"({{{n}}}, {{{n + 1}}}, {{{n + 2}}}, {{{n + 3}}}, '1')");
                values.AddRange([facilityId, date, start, end]);
            }
        }
        if (rows.Count == 0)
        {
            return 0;
        }
        // INSERT IGNORE skips a session that another run added a moment ago
        string sql = "INSERT IGNORE INTO time_slots (facility_id, `date`, start_time, end_time, status) VALUES " + string.Join(", ", rows);
        return await db.Database.ExecuteSqlRawAsync(sql, values);
    }

    // Keeps every facility stocked from today through the horizon, one facility per transaction,
    // so one failure never rolls back the others. The facility row is locked first, as deleting it does.
    public async Task<int> GenerateForAllFacilitiesAsync()
    {
        DateOnly today = Clock.Today();
        var ids = await db.Facilities.Select(f => f.Id).OrderBy(id => id).ToListAsync();
        int created = 0;
        foreach (long id in ids)
        {
            try
            {
                created += await db.InTransactionAsync(async () =>
                    await Locks.FacilityAsync(db, id) is null ? 0 : await GenerateSlotsAsync(id, today, SlotDays));
            }
            catch (Exception e)
            {
                log.LogWarning(e, "Could not generate sessions for facility {FacilityId}", id);
            }
        }
        return created;
    }

    // The monthly calendar of one facility; weeks start on Monday
    public async Task<MonthGrid> MonthGridAsync(long facilityId, int year, int month)
    {
        DateOnly today = Clock.Today();
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);

        var byDate = (await db.TimeSlots.AsNoTracking()
                .Where(s => s.FacilityId == facilityId && s.Date >= first && s.Date <= last)
                .ToListAsync())
            .GroupBy(s => s.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var cells = new List<Cell>();
        int padding = ((int)first.DayOfWeek + 6) % 7;
        for (int i = 0; i < padding; i++)
        {
            cells.Add(Cell.Padding());
        }
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            cells.Add(new Cell(date, ComputeStatus(date, byDate.GetValueOrDefault(date), today), date == today));
        }

        // A month entirely in the past cannot be opened; later months always can, sessions may be generated later
        bool hasPrevious = new DateOnly(today.Year, today.Month, 1) < first;
        return new MonthGrid(year, month, cells, hasPrevious, true);
    }

    // The sessions of one facility on one date, earliest first
    public Task<List<TimeSlot>> SlotsOnAsync(long facilityId, DateOnly date) =>
        db.TimeSlots.AsNoTracking()
            .Where(s => s.FacilityId == facilityId && s.Date == date)
            .OrderBy(s => s.StartTime)
            .ToListAsync();

    public static bool HasSelectableDates(MonthGrid grid) => grid.Cells.Any(c => c.IsSelectable);

    // Derives the calendar status of one day from its sessions
    public static DateStatus ComputeStatus(DateOnly date, List<TimeSlot>? slots, DateOnly today)
    {
        if (date < today)
        {
            return DateStatus.Past;
        }
        if (slots is null || slots.Count == 0)
        {
            return DateStatus.Empty;
        }
        int available = slots.Count(s => s.Status == SlotStatus.Available);
        int occupied = slots.Count(s => s.Status == SlotStatus.Occupied);
        int closed = slots.Count(s => s.Status == SlotStatus.Closed);
        if (available == slots.Count)
        {
            return DateStatus.Available;
        }
        if (closed == slots.Count)
        {
            return DateStatus.Closed;
        }
        if (available == 0 && occupied > 0)
        {
            return DateStatus.Full;
        }
        return DateStatus.Partial;
    }

    // Reads ?month=yyyy-MM, falling back to the current month
    public static (int Year, int Month) ParseMonth(string? value)
    {
        if (value is not null && DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", out var parsed))
        {
            return (parsed.Year, parsed.Month);
        }
        var today = Clock.Today();
        return (today.Year, today.Month);
    }

    // Reads ?date=yyyy-MM-dd, or null when it is missing or malformed
    public static DateOnly? ParseDate(string? value) =>
        value is not null && DateOnly.TryParseExact(value, "yyyy-MM-dd", out var parsed) ? parsed : null;
}
