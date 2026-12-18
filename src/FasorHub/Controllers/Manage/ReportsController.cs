using FasorHub.Infrastructure;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /reports (issue #8)
[Authorize(Roles = Roles.Manager)]
public class ReportsController(ReportService reportService) : AppController
{
    [HttpGet("/reports")]
    public async Task<IActionResult> Index(bool run, string? startDate, string? endDate, long? facility)
    {
        // Load facilities for dropdown
        var facilities = await reportService.FacilitiesAsync();
        ViewData["Facilities"] = facilities;
        ViewData["SelectedFacilityId"] = facility;

        // If not running report, just show form
        if (!run)
        {
            return View();
        }

        // Parse dates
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

        ViewData["StartDate"] = startDate;
        ViewData["EndDate"] = endDate;

        // Validate: dates are required
        if (start is null || end is null)
        {
            ViewData["ReportMessage"] = Messages.Get("p19");
            return View();
        }

        // Validate: start <= end
        if (start > end)
        {
            ViewData["ReportMessage"] = Messages.Get("p19");
            return View();
        }

        // Validate: facility exists if specified
        if (facility is not null && !facilities.Any(f => f.Id == facility))
        {
            return BadRequest();
        }

        // Generate report
        var report = await reportService.GenerateAsync(start.Value, end.Value, facility);

        // Check if empty
        if (report.Details.Count == 0)
        {
            ViewData["ReportMessage"] = Messages.Get("p20");
            return View();
        }

        ViewData["Report"] = report;
        return View();
    }
}
