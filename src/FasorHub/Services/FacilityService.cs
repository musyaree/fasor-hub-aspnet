using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Adding, editing, and deleting facilities (issue #9)
public class FacilityService(AppDbContext db, ScheduleService schedule)
{
    private readonly AppDbContext db = db;
    private readonly ScheduleService schedule = schedule;

    public const int MaxName = 50;
    public const int MaxDescription = 200;

    // Every facility with its session and booking counts, in id order
    public async Task<List<FacilityRow>> ListAsync()
    {
        var rows = await db.Facilities.AsNoTracking()
            .OrderBy(f => f.Id)
            .Select(f => new
            {
                Facility = f,
                Type = f.Type,
                Sessions = f.TimeSlots.Count,
                Bookings = db.Bookings.Count(b => b.TimeSlots.Any(s => s.FacilityId == f.Id)),
            })
            .ToListAsync();
        return rows.Select(r =>
        {
            r.Facility.Type = r.Type;
            return new FacilityRow(r.Facility, r.Sessions, r.Bookings);
        }).ToList();
    }

    public Task<Facility?> FindAsync(long id) =>
        db.Facilities.AsNoTracking().Include(f => f.Type).FirstOrDefaultAsync(f => f.Id == id);

    // Adds the facility and its sessions for the next SlotDays days in one transaction
    public async Task<long> CreateAsync(string? name, long? typeId, string? description)
    {
        var (cleanName, type, cleanDescription) = Validate(name, typeId, description);
        return await db.InTransactionAsync(async () =>
        {
            if (await Locks.TypeSharedAsync(db, type) is null)
            {
                throw new ValidationException("p39");
            }
            var facility = new Facility { Name = cleanName, TypeId = type, Description = cleanDescription };
            db.Facilities.Add(facility);
            await db.SaveChangesAsync();
            await schedule.GenerateSlotsAsync(facility.Id, Clock.Today(), ScheduleService.SlotDays);
            return facility.Id;
        });
    }

    // Changes the details only and leaves the sessions alone
    public Task UpdateAsync(long id, string? name, long? typeId, string? description)
    {
        var (cleanName, type, cleanDescription) = Validate(name, typeId, description);
        return db.InTransactionAsync(async () =>
        {
            var facility = await Locks.FacilityAsync(db, id) ?? throw new ValidationException("p01");
            if (await Locks.TypeSharedAsync(db, type) is null)
            {
                throw new ValidationException("p39");
            }
            facility.Name = cleanName;
            facility.TypeId = type;
            facility.Description = cleanDescription;
            await db.SaveChangesAsync();
        });
    }

    // Deletes the facility and its sessions unless any booking ever used one of them
    public Task DeleteAsync(long id) =>
        db.InTransactionAsync(async () =>
        {
            var facility = await Locks.FacilityAsync(db, id) ?? throw new ValidationException("p01");
            await Locks.SlotIdsOfFacilityAsync(db, id);
            if (await db.Bookings.AnyAsync(b => b.TimeSlots.Any(s => s.FacilityId == id)))
            {
                throw new ValidationException("p37");
            }
            await db.TimeSlots.Where(s => s.FacilityId == id).ExecuteDeleteAsync();
            db.Facilities.Remove(facility);
            await db.SaveChangesAsync();
        });

    private static (string Name, long TypeId, string? Description) Validate(string? name, long? typeId, string? description)
    {
        string cleanName = name?.Trim() ?? "";
        if (cleanName.Length == 0 || cleanName.Length > MaxName)
        {
            throw new ValidationException("p38");
        }
        if (typeId is null)
        {
            throw new ValidationException("p39");
        }
        string? cleanDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (cleanDescription is { Length: > MaxDescription })
        {
            throw new ValidationException("p40");
        }
        return (cleanName, typeId.Value, cleanDescription);
    }
}
