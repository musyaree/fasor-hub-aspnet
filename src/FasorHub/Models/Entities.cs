namespace FasorHub.Models;

// A person who can sign in
public class User
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public Role Role { get; set; } = Role.Borrower;
    public string? Identity { get; set; }
    public string? Phone { get; set; }

    public List<Booking> Bookings { get; set; } = [];
}

// A kind of facility such as Futsal that the manager can add and rename
public class FacilityType
{
    public long Id { get; set; }
    public string Name { get; set; } = "";

    public List<Facility> Facilities { get; set; } = [];
}

// A sports facility that can be booked
public class Facility
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long TypeId { get; set; }
    public FacilityType Type { get; set; } = null!;
    public string? Description { get; set; }

    public List<TimeSlot> TimeSlots { get; set; } = [];
}

// One two hour session of one facility on one date
public class TimeSlot
{
    public long Id { get; set; }
    public long FacilityId { get; set; }
    public Facility Facility { get; set; } = null!;
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public SlotStatus Status { get; set; } = SlotStatus.Available;

    public List<Booking> Bookings { get; set; } = [];

    // A slot can be booked only when it is available and its date has not passed
    public bool IsAvailable(DateOnly today) => Status == SlotStatus.Available && Date >= today;

    public string Range => $"{StartTime:HH\\:mm}-{EndTime:HH\\:mm}";
}

// A request for one to four sessions of one facility on one date
public class Booking
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public User User { get; set; } = null!;
    public string OrganizationUnit { get; set; } = "";
    public int ParticipantCount { get; set; }
    public string Contact { get; set; } = "";
    public string Purpose { get; set; } = "";
    public BookingStatus Status { get; set; } = BookingStatus.PendingVerification;
    public string? RejectionReason { get; set; }
    public string? CancellationReason { get; set; }
    public BookingStatus? PreviousStatus { get; set; }
    public DateTime? CancellationRequestedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<TimeSlot> TimeSlots { get; set; } = [];
}
