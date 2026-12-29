using Booking.Domain;

namespace Booking.UnitTests;

public class TimeSlotTests
{
    private static readonly DateTimeOffset Noon = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 60, true)] // the same period
    [InlineData(30, 90, true)] // overlaps the end
    [InlineData(-30, 30, true)] // overlaps the start
    [InlineData(15, 45, true)] // inside
    [InlineData(60, 120, false)] // starts exactly at the end
    [InlineData(-60, 0, false)] // ends exactly at the start
    public void Overlaps_treats_the_end_as_exclusive(int startMinutes, int endMinutes, bool expected)
    {
        var slot = new TimeSlot(Noon, Noon.AddHours(1));
        var other = new TimeSlot(Noon.AddMinutes(startMinutes), Noon.AddMinutes(endMinutes));

        Assert.Equal(expected, slot.Overlaps(other));
        Assert.Equal(expected, other.Overlaps(slot));
    }

    [Fact]
    public void End_must_be_after_start()
    {
        var error = Assert.Throws<DomainException>(() => { _ = new TimeSlot(Noon, Noon); });

        Assert.Equal("invalid_period", error.Code);
    }
}
