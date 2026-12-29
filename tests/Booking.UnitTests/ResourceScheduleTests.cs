using Booking.Domain;

namespace Booking.UnitTests;

public class ResourceScheduleTests
{
    private const string Bratislava = "Europe/Bratislava";

    [Fact]
    public void Splits_opening_hours_into_slots_in_utc()
    {
        var schedule = new ResourceSchedule(Bratislava, new(9, 0), new(12, 0), 60);

        var slots = schedule.SlotsFor(new DateOnly(2030, 1, 15));

        Assert.Equal(3, slots.Count);
        Assert.Equal(new DateTimeOffset(2030, 1, 15, 8, 0, 0, TimeSpan.Zero), slots[0].Start); // UTC+1 in winter
    }

    [Fact]
    public void Leaves_out_a_slot_that_does_not_fit()
    {
        var schedule = new ResourceSchedule(Bratislava, new(9, 0), new(11, 30), 60);

        Assert.Equal(2, schedule.SlotsFor(new DateOnly(2030, 1, 15)).Count);
    }

    // On 31 March 2030 the clocks go from 02:00 to 03:00, on 27 October 2030 from 03:00 back to 02:00.
    [Theory]
    [InlineData(3, 31, 5)]
    [InlineData(10, 27, 7)]
    [InlineData(6, 15, 6)]
    public void Counts_real_hours_when_the_clocks_change(int month, int day, int expectedSlots)
    {
        var schedule = new ResourceSchedule(Bratislava, new(0, 0), new(6, 0), 60);

        Assert.Equal(expectedSlots, schedule.SlotsFor(new DateOnly(2030, month, day)).Count);
    }

    [Fact]
    public void Opening_time_skipped_by_the_clocks_moves_past_the_gap()
    {
        var schedule = new ResourceSchedule(Bratislava, new(2, 30), new(6, 0), 60);

        var window = schedule.OpeningWindow(new DateOnly(2030, 3, 31));

        Assert.Equal(new TimeOnly(3, 0), TimeOnly.FromDateTime(schedule.ToLocal(window.Start).DateTime));
    }

    [Theory]
    [InlineData("Nowhere/City", 9, 18, 60)]
    [InlineData(Bratislava, 18, 9, 60)]
    [InlineData(Bratislava, 9, 18, 0)]
    [InlineData(Bratislava, 9, 10, 120)]
    public void Rejects_an_invalid_schedule(string timeZone, int opens, int closes, int slotMinutes)
    {
        var error = Assert.Throws<DomainException>(
            () => { _ = new ResourceSchedule(timeZone, new(opens, 0), new(closes, 0), slotMinutes); });

        Assert.Equal("invalid_schedule", error.Code);
    }
}
