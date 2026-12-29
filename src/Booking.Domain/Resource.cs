namespace Booking.Domain;

/// <summary>Something that can be booked: a meeting room, a tennis court, a doctor's office.</summary>
public sealed class Resource
{
    private Resource() { } // EF Core

    public Resource(string name, string? description, int capacity, ResourceSchedule schedule)
    {
        Id = Guid.CreateVersion7();
        IsActive = true;
        Update(name, description, capacity, schedule, isActive: true);
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public int Capacity { get; private set; }
    public string TimeZoneId { get; private set; } = null!;
    public TimeOnly OpensAt { get; private set; }
    public TimeOnly ClosesAt { get; private set; }
    public int SlotMinutes { get; private set; }
    public bool IsActive { get; private set; }

    public ResourceSchedule Schedule => new(TimeZoneId, OpensAt, ClosesAt, SlotMinutes);

    public void Update(string name, string? description, int capacity, ResourceSchedule schedule, bool isActive)
    {
        if (capacity < 1)
        {
            throw new DomainException(ErrorKind.Validation, "invalid_capacity", "Capacity must be at least 1.");
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Capacity = capacity;
        TimeZoneId = schedule.TimeZoneId;
        OpensAt = schedule.OpensAt;
        ClosesAt = schedule.ClosesAt;
        SlotMinutes = schedule.SlotMinutes;
        IsActive = isActive;
    }
}
