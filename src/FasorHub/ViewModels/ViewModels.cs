using System.Globalization;
using FasorHub.Models;

namespace FasorHub.ViewModels;

// A booking with everything the status, cancellation, history, and queue pages show
public class BookingView
{
    // The invariant culture writes English month names and works with InvariantGlobalization
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public required Booking Booking { get; init; }
    public required Facility Facility { get; init; }
    public required List<TimeSlot> Slots { get; init; }

    // When the booking was submitted, or for the cancellation queue when cancellation was requested
    public required DateTime ListedAt { get; init; }

    // Whether every session can still be occupied, which approval needs
    public bool AllAvailable { get; init; } = true;

    public long Id => Booking.Id;
    public BookingStatus Status => Booking.Status;
    public DateOnly Date => Slots[0].Date;
    public string FacilityName => Facility.Name;
    public string RequesterName => Booking.User.Name;
    public string? RequesterIdentity => Booking.User.Identity;
    public string Requester => string.IsNullOrWhiteSpace(RequesterIdentity) ? RequesterName : RequesterIdentity;
    public string DateLabel => Date.ToString("d MMM yyyy", English);
    public string SubmittedLabel => ListedAt.ToString("d MMM yyyy, HH:mm", English);
    public string SlotRanges => string.Join(", ", Slots.Select(s => s.Range));

    // Builds the view from a booking whose user, slots, and slot facilities are loaded, or null when it has no slots
    public static BookingView? From(Booking booking, DateOnly today, bool cancellationQueue = false)
    {
        var slots = booking.TimeSlots.OrderBy(s => s.StartTime).ToList();
        if (slots.Count == 0)
        {
            return null;
        }
        return new BookingView
        {
            Booking = booking,
            Facility = slots[0].Facility,
            Slots = slots,
            ListedAt = cancellationQueue && booking.CancellationRequestedAt is { } requested ? requested : booking.CreatedAt,
            AllAvailable = slots.All(s => s.IsAvailable(today)),
        };
    }
}

// One day in the monthly calendar; a null date is padding before the first day
public record Cell(DateOnly? Date, DateStatus? Status, bool Today)
{
    public static Cell Padding() => new(null, null, false);

    public bool IsPadding => Date is null;
    public string Day => Date?.Day.ToString() ?? "";
    public bool IsSelectable => Status is { } status && status.IsSelectable();
    public string Css => Status?.Css() ?? "";
}

// The monthly calendar of one facility, with what the previous and next links need
public record MonthGrid(int Year, int Month, List<Cell> Cells, bool HasPrevious, bool HasNext)
{
    private DateOnly First => new(Year, Month, 1);

    public string Title => First.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    public string Param => First.ToString("yyyy-MM");
    public string PrevParam => First.AddMonths(-1).ToString("yyyy-MM");
    public string NextParam => First.AddMonths(1).ToString("yyyy-MM");
}

// A status badge for the _Badge partial: <partial name="_Badge" model="Badge.Of(item.Status)" />
public record Badge(string Css, string Icon, string Label)
{
    public static Badge Of(BookingStatus status) => new(status.Css(), status.Icon(), status.Label());

    public static Badge Of(SlotStatus status) => new(status.Css(), status.Icon(), status.Label());
}

// An empty state for the _Empty partial; the message comes from the catalog
public record EmptyState(string Message, string Icon = "info");

// What the shared calendar partial needs to draw and link the grid
public record CalendarModel(MonthGrid Grid, long FacilityId, DateOnly? SelectedDate, string BaseUrl);

// A facility with the counts the manager needs to decide whether it can be deleted
public record FacilityRow(Facility Facility, int Sessions, int Bookings)
{
    public bool Deletable => Bookings == 0;
}

// A type together with the number of facilities that use it
public record FacilityTypeRow(FacilityType Type, int Facilities)
{
    public bool Used => Facilities > 0;
}

// One booking in the report with the sessions it has on one facility in the period
public record ReportBooking(Booking Booking, string RequesterName, string FacilityName, DateOnly BookingDate, int SessionCount);

// Utilization counts only sessions of approved bookings, against sessions that are not closed
public record FacilityUsage(long FacilityId, string FacilityName, int BookingCount, int OccupiedSessions, int BookableSessions)
{
    public int UsagePercent => BookableSessions == 0 ? 0 : (int)Math.Round(OccupiedSessions * 100.0 / BookableSessions, MidpointRounding.AwayFromZero);
}

public record StatusCount(BookingStatus Status, int Count);

public record Report(List<ReportBooking> Details, List<StatusCount> StatusCounts, List<FacilityUsage> FacilityUsage);
