namespace FasorHub.ViewModels;

// What the verification page shows: the queue, the selected booking, and the reject dialog
public class VerificationPage
{
    public List<BookingView> Queue { get; init; } = [];
    public BookingView? Selected { get; init; }
    public List<Models.Facility> Facilities { get; init; } = [];

    // The facility the queue is limited to, or null for all
    public long? FacilityFilter { get; init; }

    // A filter that matches nothing while other bookings are waiting
    public bool FilterEmpty { get; init; }

    public bool RejectOpen { get; init; }
    public string? ReasonError { get; init; }
    public string? Reason { get; init; }
}
