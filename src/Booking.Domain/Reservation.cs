namespace Booking.Domain;

public enum ReservationStatus
{
    Active,
    Cancelled,
}

public sealed class Reservation
{
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);
    public static readonly TimeSpan MaxAdvance = TimeSpan.FromDays(60);
    public static readonly TimeSpan CancellationNotice = TimeSpan.FromHours(1);

    private Reservation() { } // EF Core

    public Guid Id { get; private set; }
    public Guid ResourceId { get; private set; }
    public Resource Resource { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public ReservationStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>
    /// Checks every rule that needs only this reservation and its resource.
    /// Overlap with other reservations is guarded by the database: only it sees concurrent requests.
    /// </summary>
    public static Reservation Create(Resource resource, Guid userId, TimeSlot slot, DateTimeOffset now)
    {
        if (!resource.IsActive)
        {
            throw Invalid("resource_inactive", "This resource can't be booked right now.");
        }

        if (slot.Start <= now)
        {
            throw Invalid("in_the_past", "The start must be in the future.");
        }

        if (slot.Start - now > MaxAdvance)
        {
            throw Invalid("too_far_ahead", $"Bookings open {MaxAdvance.TotalDays:0} days in advance.");
        }

        if (slot.Duration > MaxDuration)
        {
            throw Invalid("too_long", $"A booking can't be longer than {MaxDuration.TotalHours:0} hours.");
        }

        var schedule = resource.Schedule;
        if (!schedule.IsWithinOpeningHours(slot))
        {
            throw Invalid("outside_opening_hours", $"Opening hours are {resource.OpensAt:HH\\:mm}-{resource.ClosesAt:HH\\:mm} ({resource.TimeZoneId}).");
        }

        if (!schedule.IsAlignedToGrid(slot))
        {
            throw Invalid("not_on_slot_boundary", $"Bookings are made in whole slots of {resource.SlotMinutes} minutes.");
        }

        return new Reservation
        {
            Id = Guid.CreateVersion7(),
            ResourceId = resource.Id,
            Resource = resource,
            UserId = userId,
            StartsAt = slot.Start,
            EndsAt = slot.End,
            Status = ReservationStatus.Active,
            CreatedAt = now,
        };
    }

    public void Cancel(DateTimeOffset now, bool byAdmin)
    {
        if (Status == ReservationStatus.Cancelled)
        {
            throw new DomainException(ErrorKind.Conflict, "already_cancelled", "This booking is already cancelled.");
        }

        if (StartsAt <= now)
        {
            throw Invalid("already_started", "A booking that has started can't be cancelled.");
        }

        if (!byAdmin && StartsAt - now < CancellationNotice)
        {
            throw Invalid("too_late_to_cancel", $"Bookings can be cancelled up to {CancellationNotice.TotalMinutes:0} minutes before the start.");
        }

        Status = ReservationStatus.Cancelled;
        CancelledAt = now;
    }

    private static DomainException Invalid(string code, string message) => new(ErrorKind.Validation, code, message);
}
