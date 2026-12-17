using FasorHub.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FasorHub.Data;

// Maps the entities onto the tables in Resources/schema.sql, which stays the single definition of the schema
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<FacilityType> FacilityTypes => Set<FacilityType>();
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Booking> Bookings => Set<Booking>();

    // Enums are stored as their number written as one character, such as '1'
    private static ValueConverter<T, string> CodeOf<T>() where T : struct, Enum =>
        new(v => Convert.ToInt32(v).ToString(), v => (T)Enum.ToObject(typeof(T), int.Parse(v)));

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(u => u.Id).HasColumnName("id");
            e.Property(u => u.Name).HasColumnName("name").HasMaxLength(50);
            e.Property(u => u.Email).HasColumnName("email").HasMaxLength(50);
            e.Property(u => u.Password).HasColumnName("password").HasMaxLength(100);
            e.Property(u => u.Role).HasColumnName("role").HasConversion(CodeOf<Role>()).HasColumnType("char(1)");
            e.Property(u => u.Identity).HasColumnName("identity").HasMaxLength(30);
            e.Property(u => u.Phone).HasColumnName("phone").HasMaxLength(20);
            e.HasIndex(u => u.Email).IsUnique();
        });

        model.Entity<FacilityType>(e =>
        {
            e.ToTable("facility_types");
            e.Property(t => t.Id).HasColumnName("id");
            e.Property(t => t.Name).HasColumnName("name").HasMaxLength(30);
            e.HasIndex(t => t.Name).IsUnique();
        });

        model.Entity<Facility>(e =>
        {
            e.ToTable("facilities");
            e.Property(f => f.Id).HasColumnName("id");
            e.Property(f => f.Name).HasColumnName("name").HasMaxLength(50);
            e.Property(f => f.TypeId).HasColumnName("type_id");
            e.Property(f => f.Description).HasColumnName("description").HasMaxLength(200);
            e.HasOne(f => f.Type).WithMany(t => t.Facilities).HasForeignKey(f => f.TypeId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<TimeSlot>(e =>
        {
            e.ToTable("time_slots");
            e.Property(s => s.Id).HasColumnName("id");
            e.Property(s => s.FacilityId).HasColumnName("facility_id");
            e.Property(s => s.Date).HasColumnName("date");
            e.Property(s => s.StartTime).HasColumnName("start_time");
            e.Property(s => s.EndTime).HasColumnName("end_time");
            e.Property(s => s.Status).HasColumnName("status").HasConversion(CodeOf<SlotStatus>()).HasColumnType("char(1)");
            e.Ignore(s => s.Range);
            e.HasIndex(s => new { s.FacilityId, s.Date, s.StartTime }).IsUnique();
            e.HasOne(s => s.Facility).WithMany(f => f.TimeSlots).HasForeignKey(s => s.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Booking>(e =>
        {
            e.ToTable("bookings");
            e.Property(b => b.Id).HasColumnName("id");
            e.Property(b => b.UserId).HasColumnName("user_id");
            e.Property(b => b.OrganizationUnit).HasColumnName("organization_unit").HasMaxLength(50);
            e.Property(b => b.ParticipantCount).HasColumnName("participant_count");
            e.Property(b => b.Contact).HasColumnName("contact").HasMaxLength(20);
            e.Property(b => b.Purpose).HasColumnName("purpose").HasMaxLength(200);
            e.Property(b => b.Status).HasColumnName("status").HasConversion(CodeOf<BookingStatus>()).HasColumnType("char(1)");
            e.Property(b => b.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(255);
            e.Property(b => b.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(255);
            e.Property(b => b.PreviousStatus).HasColumnName("previous_status").HasConversion(CodeOf<BookingStatus>()).HasColumnType("char(1)");
            e.Property(b => b.CancellationRequestedAt).HasColumnName("cancellation_requested_at");
            e.Property(b => b.CreatedAt).HasColumnName("created_at");
            e.HasOne(b => b.User).WithMany(u => u.Bookings).HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);

            // The join table holds one row for each session a booking asks for
            e.HasMany(b => b.TimeSlots).WithMany(s => s.Bookings).UsingEntity<Dictionary<string, object>>(
                "booking_time_slot",
                slot => slot.HasOne<TimeSlot>().WithMany().HasForeignKey("time_slot_id").OnDelete(DeleteBehavior.Restrict),
                booking => booking.HasOne<Booking>().WithMany().HasForeignKey("booking_id").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("booking_time_slot");
                    join.HasKey("booking_id", "time_slot_id");
                });
        });
    }
}
