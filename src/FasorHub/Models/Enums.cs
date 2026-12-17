namespace FasorHub.Models;

// Each enum is stored in the database as a one character code: the enum's number

public enum Role
{
    Borrower = 1,
    Manager = 2,
}

// The five steps a booking can be in
public enum BookingStatus
{
    PendingVerification = 1,
    Approved = 2,
    Rejected = 3,
    PendingCancellation = 4,
    Cancelled = 5,
}

// Whether a time slot can be booked
public enum SlotStatus
{
    Available = 1,
    Occupied = 2,
    Closed = 3,
}

// Derived status of one calendar day, computed from the sessions on that day
public enum DateStatus
{
    Available,
    Partial,
    Full,
    Closed,
    Past,
    Empty,
}

// The css class, icon, and catalog label each status is drawn with
public static class StatusDisplay
{
    public static string Code(this BookingStatus status) => ((int)status).ToString();

    public static string Code(this SlotStatus status) => ((int)status).ToString();

    public static string Label(this BookingStatus status) => Services.Messages.Get("booking_status." + (int)status);

    public static string Label(this SlotStatus status) => Services.Messages.Get("slot_status." + (int)status);

    public static string Label(this Role role) => Services.Messages.Get("role." + (int)role);

    public static string Css(this BookingStatus status) => status switch
    {
        BookingStatus.PendingVerification => "pending",
        BookingStatus.Approved => "approved",
        BookingStatus.Rejected => "rejected",
        BookingStatus.PendingCancellation => "cancelling",
        _ => "closed",
    };

    public static string Icon(this BookingStatus status) => status switch
    {
        BookingStatus.PendingVerification => "hourglass_top",
        BookingStatus.Approved => "check_circle",
        BookingStatus.Rejected => "cancel",
        BookingStatus.PendingCancellation => "event_busy",
        _ => "block",
    };

    public static string Css(this SlotStatus status) => status switch
    {
        SlotStatus.Available => "approved",
        SlotStatus.Occupied => "rejected",
        _ => "closed",
    };

    public static string Icon(this SlotStatus status) => status switch
    {
        SlotStatus.Available => "check_circle",
        SlotStatus.Occupied => "cancel",
        _ => "block",
    };

    public static string Css(this DateStatus status) => status.ToString().ToLowerInvariant();

    public static string Icon(this DateStatus status) => status switch
    {
        DateStatus.Available => "check_circle",
        DateStatus.Partial => "pending",
        DateStatus.Full => "cancel",
        DateStatus.Closed => "block",
        _ => "",
    };

    public static string Label(this DateStatus status) => status switch
    {
        DateStatus.Available => Services.Messages.Get("ui_calendar_available"),
        DateStatus.Partial => Services.Messages.Get("ui_calendar_partial"),
        DateStatus.Full => Services.Messages.Get("ui_calendar_full"),
        DateStatus.Closed => Services.Messages.Get("ui_calendar_closed"),
        _ => "",
    };

    // A day can be opened on the calendar when it is today or later and has sessions
    public static bool IsSelectable(this DateStatus status) =>
        status is DateStatus.Available or DateStatus.Partial or DateStatus.Full or DateStatus.Closed;
}
