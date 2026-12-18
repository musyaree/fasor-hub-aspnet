using FasorHub.Data;
using FasorHub.Infrastructure;
using FasorHub.Models;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Controllers;

// /schedule (issue #3 and #4)
[Authorize(Roles = Roles.Borrower)]
public class ScheduleController(AppDbContext db, ScheduleService schedule, BorrowerBookingService booking) : AppController
{
    [HttpGet("/schedule")]
    public async Task<IActionResult> Index(long? facility, string? month, string? date)
    {
        // Load all facilities with their types, ordered by id
        var facilities = await db.Facilities
            .Include(f => f.Type)
            .OrderBy(f => f.Id)
            .ToListAsync();

        // No facilities: show empty state
        if (facilities.Count == 0)
        {
            ViewData["NoFacilities"] = true;
            return View();
        }

        // Select facility: use param or default to first
        var selectedFacility = facilities.FirstOrDefault(f => f.Id == facility) ?? facilities[0];
        ViewData["Facilities"] = facilities;
        ViewData["SelectedFacility"] = selectedFacility;

        // Parse month: default to current month
        var (year, mo) = ScheduleService.ParseMonth(month);
        var grid = await schedule.MonthGridAsync(selectedFacility.Id, year, mo);
        ViewData["Grid"] = grid;
        ViewData["NoSelectableDates"] = !ScheduleService.HasSelectableDates(grid);

        // Parse date: validate it belongs to selected month, is not past, and has slots
        var selectedDate = ScheduleService.ParseDate(date);
        var today = Clock.Today();
        List<TimeSlot>? slots = null;

        if (selectedDate is { } d)
        {
            // Clear date if it's in a different month
            if (d.Year != year || d.Month != mo)
            {
                selectedDate = null;
            }
            // Clear date if it's in the past
            else if (d < today)
            {
                selectedDate = null;
            }
            else
            {
                // Load slots for the selected date
                slots = await schedule.SlotsOnAsync(selectedFacility.Id, d);
                // Clear date if no slots exist
                if (slots.Count == 0)
                {
                    selectedDate = null;
                    slots = null;
                }
            }
        }

        ViewData["SelectedDate"] = selectedDate;
        ViewData["Slots"] = slots;
        ViewData["Today"] = today;

        // Pass user info for the form
        ViewData["UserName"] = User.DisplayName();
        ViewData["UserPhone"] = User.PhoneNumber();

        return View();
    }

    [HttpPost("/schedule")]
    public async Task<IActionResult> Submit(long facility, string? month, string? date,
        [FromForm(Name = "slots")] long[]? slots,
        string? unit, int participants, string? contact, string? purpose)
    {
        try
        {
            var slotIds = slots ?? [];
            await booking.SubmitAsync(CurrentUserId, unit, participants, contact, purpose, slotIds);
            FlashSuccess("p02");
            return Redirect("/booking-status");
        }
        catch (ValidationException e)
        {
            FlashError(e.Message);
            // Redirect back to the schedule page with the same params
            string redirectUrl = $"/schedule?facility={facility}";
            if (!string.IsNullOrEmpty(month)) redirectUrl += $"&month={month}";
            if (!string.IsNullOrEmpty(date)) redirectUrl += $"&date={date}";
            return Redirect(redirectUrl);
        }
    }
}
