using FasorHub.Data;
using FasorHub.Models;
using FasorHub.ViewModels;

namespace FasorHub.Services;

// Booking activity and facility usage for a period (issue #8)
public class ReportService(AppDbContext db)
{
    private readonly AppDbContext db = db;

    public Task<List<Facility>> FacilitiesAsync() =>
        throw new NotImplementedException("Issue #8");

    // Status totals, booking details, and approved-only facility usage; P19 for a bad period, P20 when it is empty
    public Task<Report> GenerateAsync(DateOnly start, DateOnly end, long? facilityId) =>
        throw new NotImplementedException("Issue #8");
}
