using FasorHub.Data;
using FasorHub.Models;

namespace FasorHub.Services;

// Opening and closing sessions (issue #11)
public class ManageScheduleService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    // Saves Available/Closed changes in one transaction with locks in id order;
    // returns true when some sessions were skipped because they were occupied, past, or gone
    public Task<bool> SaveAsync(IReadOnlyDictionary<long, SlotStatus> changes) =>
        throw new NotImplementedException("Issue #11");
}
