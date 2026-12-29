namespace Booking.Domain;

/// <summary>A half-open interval [Start, End) in UTC. Back-to-back slots don't overlap.</summary>
public readonly record struct TimeSlot
{
    public TimeSlot(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            throw new DomainException(ErrorKind.Validation, "invalid_period", "The end must be later than the start.");
        }

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    public DateTimeOffset Start { get; }
    public DateTimeOffset End { get; }
    public TimeSpan Duration => End - Start;

    public bool Overlaps(TimeSlot other) => Start < other.End && other.Start < End;
}
