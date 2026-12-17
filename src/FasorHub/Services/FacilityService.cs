using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;

namespace FasorHub.Services;

// Adding, editing, and deleting facilities (issue #9)
public class FacilityService(AppDbContext db, ScheduleService schedule)
{
    private readonly AppDbContext db = db;
    private readonly ScheduleService schedule = schedule;

    public const int MaxName = 50;
    public const int MaxDescription = 200;

    // Every facility with its session and booking counts, in id order
    public Task<List<FacilityRow>> ListAsync() =>
        throw new NotImplementedException("Issue #9");

    public Task<Facility?> FindAsync(long id) =>
        throw new NotImplementedException("Issue #9");

    // Adds the facility and its sessions for the next SlotDays days in one transaction
    public Task<long> CreateAsync(string? name, long? typeId, string? description) =>
        throw new NotImplementedException("Issue #9");

    // Changes the details only and leaves the sessions alone
    public Task UpdateAsync(long id, string? name, long? typeId, string? description) =>
        throw new NotImplementedException("Issue #9");

    // Deletes the facility and its sessions unless any booking ever used one of them
    public Task DeleteAsync(long id) =>
        throw new NotImplementedException("Issue #9");
}
