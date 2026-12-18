using System.Text.Json;
using FasorHub.Infrastructure;
using FasorHub.Models;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /manage-schedule: open or close sessions. Checking a session stages the change in the session
// so it survives moving between dates; Save applies every staged change in one transaction (issue #11)
[Authorize(Roles = Roles.Manager)]
public class ManageScheduleController(ManageScheduleService manage, ScheduleService schedule, FacilityService facilities) : AppController
{
    private const string ChangesKey = "manageScheduleChanges";
    private const string FacilityKey = "manageScheduleFacility";

    [HttpGet("/manage-schedule")]
    public async Task<IActionResult> Index(long? facility, string? month, string? date)
    {
        var all = (await facilities.ListAsync()).Select(row => row.Facility).ToList();
        if (all.Count == 0)
        {
            return View("~/Views/ManageSchedule/Index.cshtml", new ManageSchedulePage { NoFacilities = true });
        }

        var selected = all.FirstOrDefault(f => f.Id == facility) ?? all[0];
        ClearChangesIfFacilityChanged(selected.Id);

        var (year, monthNumber) = ScheduleService.ParseMonth(month);
        var grid = await schedule.MonthGridAsync(selected.Id, year, monthNumber);

        var selectedDate = ScheduleService.ParseDate(date);
        if (selectedDate is { } chosen && (chosen.Year != year || chosen.Month != monthNumber || chosen < Clock.Today()))
        {
            selectedDate = null;
        }

        var slots = new List<TimeSlot>();
        if (selectedDate is { } day)
        {
            slots = await schedule.SlotsOnAsync(selected.Id, day);
            // A date with no sessions cannot be edited
            if (slots.Count == 0)
            {
                selectedDate = null;
            }
        }

        return View("~/Views/ManageSchedule/Index.cshtml", new ManageSchedulePage
        {
            Facilities = all,
            SelectedFacility = selected,
            Grid = grid,
            NoSelectableDates = !ScheduleService.HasSelectableDates(grid),
            SelectedDate = selectedDate,
            Slots = slots,
            Changes = Changes(),
        });
    }

    // Called by the page script when a session is checked or unchecked: 204 staged, 400 malformed, 409 stale
    [HttpPost("/manage-schedule/stage")]
    public async Task<IActionResult> Stage(long? facility, long? slotId, string? originalStatus, string? targetStatus)
    {
        if (facility is null || slotId is null || !IsCurrentFacility(facility.Value)
            || !TryEditableStatus(originalStatus, out var original) || !TryEditableStatus(targetStatus, out var target))
        {
            return BadRequest();
        }

        // Refuse another facility, a past date, an occupied session, or a session that changed since the page loaded
        var slot = await manage.FindSlotAsync(slotId.Value);
        if (slot is null || slot.FacilityId != facility || slot.Date < Clock.Today()
            || slot.Status == SlotStatus.Occupied || slot.Status != original)
        {
            return Conflict();
        }

        var changes = Changes();
        if (target == original)
        {
            changes.Remove(slotId.Value);
        }
        else
        {
            changes[slotId.Value] = target;
        }
        StoreChanges(changes);
        return NoContent();
    }

    [HttpPost("/manage-schedule/save")]
    public async Task<IActionResult> Save(long? facility, string? month, string? date)
    {
        if (facility is null || !IsCurrentFacility(facility.Value))
        {
            return BadRequest();
        }

        var changes = Changes();
        if (changes.Count == 0)
        {
            return Redirect(PageUrl(facility, month, date));
        }

        bool conflict = await manage.SaveAsync(changes);

        // A save ends this batch, also when some sessions conflicted
        HttpContext.Session.Remove(ChangesKey);

        if (conflict)
        {
            FlashWarning("p11");
        }
        else
        {
            FlashSuccess("p10");
        }
        return Redirect(PageUrl(facility, month, date));
    }

    private static bool TryEditableStatus(string? code, out SlotStatus status)
    {
        status = default;
        return int.TryParse(code, out int value)
            && Enum.IsDefined(typeof(SlotStatus), value)
            && (status = (SlotStatus)value) is SlotStatus.Available or SlotStatus.Closed;
    }

    private bool IsCurrentFacility(long facilityId) =>
        long.TryParse(HttpContext.Session.GetString(FacilityKey), out long current) && current == facilityId;

    // Changing facility throws the staged changes away
    private void ClearChangesIfFacilityChanged(long facilityId)
    {
        if (long.TryParse(HttpContext.Session.GetString(FacilityKey), out long previous) && previous != facilityId)
        {
            HttpContext.Session.Remove(ChangesKey);
        }
        HttpContext.Session.SetString(FacilityKey, facilityId.ToString());
    }

    private Dictionary<long, SlotStatus> Changes()
    {
        string? stored = HttpContext.Session.GetString(ChangesKey);
        return stored is null
            ? []
            : JsonSerializer.Deserialize<Dictionary<long, SlotStatus>>(stored) ?? [];
    }

    private void StoreChanges(Dictionary<long, SlotStatus> changes)
    {
        if (changes.Count == 0)
        {
            HttpContext.Session.Remove(ChangesKey);
        }
        else
        {
            HttpContext.Session.SetString(ChangesKey, JsonSerializer.Serialize(changes));
        }
    }

    private static string PageUrl(long? facility, string? month, string? date)
    {
        var query = new List<string>();
        if (facility is not null)
        {
            query.Add("facility=" + facility);
        }
        if (month is not null)
        {
            query.Add("month=" + Uri.EscapeDataString(month));
        }
        if (date is not null)
        {
            query.Add("date=" + Uri.EscapeDataString(date));
        }
        return query.Count == 0 ? "/manage-schedule" : "/manage-schedule?" + string.Join("&", query);
    }
}
