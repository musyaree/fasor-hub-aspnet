using FasorHub.Data;
using FasorHub.Models;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Services;

// Opening and closing sessions (issue #11)
public class ManageScheduleService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    public Task<TimeSlot?> FindSlotAsync(long id) =>
        db.TimeSlots.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);

    // Saves Available/Closed changes in one transaction with locks in id order;
    // returns true when some sessions were skipped because they were occupied, past, or gone
    public async Task<bool> SaveAsync(IReadOnlyDictionary<long, SlotStatus> changes)
    {
        if (changes.Count == 0)
        {
            return false;
        }
        if (changes.Values.Any(status => status is not (SlotStatus.Available or SlotStatus.Closed)))
        {
            throw new ArgumentException("Schedule changes must target Available or Closed", nameof(changes));
        }

        // Sorted ids make every save lock the sessions in the same order as an approval does
        var ids = changes.Keys.Order().ToList();
        var today = Clock.Today();

        return await db.InTransactionAsync(async () =>
        {
            var locked = await Locks.SlotsByIdsAsync(db, ids);
            bool conflict = locked.Count != ids.Count;
            foreach (var slot in locked)
            {
                if (slot.Status == SlotStatus.Occupied || slot.Date < today)
                {
                    conflict = true;
                    continue;
                }
                slot.Status = changes[slot.Id];
            }
            await db.SaveChangesAsync();
            return conflict;
        });
    }
}
