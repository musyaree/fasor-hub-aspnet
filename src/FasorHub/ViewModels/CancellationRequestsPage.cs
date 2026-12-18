namespace FasorHub.ViewModels;

// What the cancellation requests page shows: the queue and the selected request
public class CancellationRequestsPage
{
    public List<BookingView> Queue { get; init; } = [];
    public BookingView? Selected { get; init; }
    public List<Models.Facility> Facilities { get; init; } = [];

    // The facility the queue is limited to, or null for all
    public long? FacilityFilter { get; init; }

    // A filter that matches nothing while other requests are waiting
    public bool FilterEmpty { get; init; }
}
