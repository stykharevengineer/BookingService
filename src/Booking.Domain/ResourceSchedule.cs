namespace Booking.Domain;

/// <summary>
/// Opening hours in the resource's own time zone, divided into fixed-length slots.
/// Opening hours are local ("9:00 in Bratislava"), everything that is stored or compared is UTC.
/// </summary>
public sealed record ResourceSchedule
{
    private readonly TimeZoneInfo _timeZone;

    public ResourceSchedule(string timeZoneId, TimeOnly opensAt, TimeOnly closesAt, int slotMinutes)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone))
        {
            throw Invalid($"Unknown time zone '{timeZoneId}'.");
        }

        if (closesAt <= opensAt)
        {
            throw Invalid("Closing time must be later than opening time.");
        }

        if (slotMinutes is < 5 or > 480)
        {
            throw Invalid("Slot length must be between 5 and 480 minutes.");
        }

        if (closesAt - opensAt < TimeSpan.FromMinutes(slotMinutes))
        {
            throw Invalid("Opening hours must fit at least one slot.");
        }

        _timeZone = timeZone;
        TimeZoneId = timeZoneId;
        OpensAt = opensAt;
        ClosesAt = closesAt;
        SlotMinutes = slotMinutes;
    }

    public string TimeZoneId { get; }
    public TimeOnly OpensAt { get; }
    public TimeOnly ClosesAt { get; }
    public int SlotMinutes { get; }

    private TimeSpan SlotLength => TimeSpan.FromMinutes(SlotMinutes);

    public DateOnly LocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocal(instant).DateTime);

    public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, _timeZone);

    /// <summary>The working day as a UTC interval. Its length differs on days when the clocks change.</summary>
    public TimeSlot OpeningWindow(DateOnly date) => new(ToUtc(date, OpensAt), ToUtc(date, ClosesAt));

    public IReadOnlyList<TimeSlot> SlotsFor(DateOnly date)
    {
        var window = OpeningWindow(date);
        var slots = new List<TimeSlot>();
        for (var start = window.Start; start + SlotLength <= window.End; start += SlotLength)
        {
            slots.Add(new TimeSlot(start, start + SlotLength));
        }

        return slots;
    }

    public bool IsWithinOpeningHours(TimeSlot slot)
    {
        var window = OpeningWindow(LocalDate(slot.Start));
        return slot.Start >= window.Start && slot.End <= window.End;
    }

    public bool IsAlignedToGrid(TimeSlot slot)
    {
        var window = OpeningWindow(LocalDate(slot.Start));
        return (slot.Start - window.Start).Ticks % SlotLength.Ticks == 0
            && slot.Duration.Ticks % SlotLength.Ticks == 0;
    }

    private DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);

        // In spring the clocks skip an hour, so this local time may not exist. Move past the gap.
        while (_timeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        return new DateTimeOffset(local, _timeZone.GetUtcOffset(local)).ToUniversalTime();
    }

    private static DomainException Invalid(string message) => new(ErrorKind.Validation, "invalid_schedule", message);
}
