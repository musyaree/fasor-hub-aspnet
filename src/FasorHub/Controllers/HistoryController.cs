using FasorHub.Data;
using FasorHub.Infrastructure;
using FasorHub.Models;
using FasorHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FasorHub.Controllers;

// /history (issue #7)
[Authorize]
public class HistoryController(AppDbContext db, BorrowerBookingService bookingService) : AppController
{
    [HttpGet("/history")]
    public async Task<IActionResult> Index(string? status, long? facility, string? startDate, string? endDate)
    {
        bool isManager = User.IsManager();

        // Parse filters
        BookingStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(status) && Enum.TryParse<BookingStatus>(status, out var parsed))
        {
            statusFilter = parsed;
        }

        DateOnly? start = null;
        DateOnly? end = null;
        if (!string.IsNullOrEmpty(startDate) && DateOnly.TryParse(startDate, out var parsedStart))
        {
            start = parsedStart;
        }
        if (!string.IsNullOrEmpty(endDate) && DateOnly.TryParse(endDate, out var parsedEnd))
        {
            end = parsedEnd;
        }

        // Check date range validity
        if (start is not null && end is not null && start > end)
        {
            ViewData["FilterError"] = "p19";
            return await RenderView(isManager, statusFilter, facility, start, end, []);
        }

        // Load history
        try
        {
            var bookings = await bookingService.HistoryAsync(
                CurrentUserId, isManager, statusFilter, isManager ? facility : null, start, end);

            // Determine empty state
            if (bookings.Count == 0)
            {
                // Check if there are any bookings at all (without filters)
                var hasAny = await bookingService.HistoryAsync(CurrentUserId, isManager, null, null, null, null);
                ViewData["NoBookings"] = hasAny.Count == 0;
                ViewData["FilterEmpty"] = hasAny.Count > 0;
            }

            return await RenderView(isManager, statusFilter, facility, start, end, bookings);
        }
        catch
        {
            ViewData["HistoryLoadError"] = true;
            return await RenderView(isManager, statusFilter, facility, start, end, []);
        }
    }

    private async Task<IActionResult> RenderView(bool isManager, BookingStatus? statusFilter, long? facilityFilter,
        DateOnly? startFilter, DateOnly? endFilter, List<ViewModels.BookingView> bookings)
    {
        ViewData["IsManager"] = isManager;
        ViewData["Bookings"] = bookings;
        ViewData["StatusFilter"] = statusFilter;
        ViewData["FacilityFilter"] = facilityFilter;
        ViewData["StartDateFilter"] = startFilter;
        ViewData["EndDateFilter"] = endFilter;

        // Load facilities for manager filter
        if (isManager)
        {
            var facilities = await db.Facilities.AsNoTracking().OrderBy(f => f.Name).ToListAsync();
            ViewData["Facilities"] = facilities;
        }

        // All statuses for dropdown
        ViewData["Statuses"] = Enum.GetValues<BookingStatus>();

        return View();
    }
}
