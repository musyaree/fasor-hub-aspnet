using FasorHub.Models;

namespace FasorHub.ViewModels;

// What the manage schedule page shows: the calendar of one facility and the sessions of one date
public class ManageSchedulePage
{
    public bool NoFacilities { get; init; }
    public List<Facility> Facilities { get; init; } = [];
    public Facility? SelectedFacility { get; init; }
    public MonthGrid? Grid { get; init; }
    public bool NoSelectableDates { get; init; }
    public DateOnly? SelectedDate { get; init; }
    public List<TimeSlot> Slots { get; init; } = [];

    // Changes staged in the session and not saved yet, by session id
    public IReadOnlyDictionary<long, SlotStatus> Changes { get; init; } = new Dictionary<long, SlotStatus>();

    // What the manager sees for a session: the staged status when there is one
    public SlotStatus EffectiveStatus(TimeSlot slot) => Changes.TryGetValue(slot.Id, out var staged) ? staged : slot.Status;
}
