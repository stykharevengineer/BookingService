using Booking.Domain;

namespace Booking.UnitTests;

public class ReservationTests
{
    // 08:00 in Bratislava.
    private static readonly DateTimeOffset Now = new(2030, 1, 15, 7, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Creates_an_active_reservation()
    {
        var reservation = Book(startHour: 10, minutes: 60);

        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(UserId, reservation.UserId);
    }

    [Theory]
    [InlineData(8, 60, "in_the_past")] // starts exactly now
    [InlineData(7, 60, "in_the_past")]
    [InlineData(18, 60, "outside_opening_hours")]
    [InlineData(17, 120, "outside_opening_hours")] // ends after closing
    [InlineData(10, 45, "not_on_slot_boundary")]
    [InlineData(10, 300, "too_long")]
    public void Rejects_a_period_that_breaks_the_rules(int startHour, int minutes, string expectedCode)
    {
        var error = Assert.Throws<DomainException>(() => { Book(startHour, minutes); });

        Assert.Equal(expectedCode, error.Code);
    }

    [Fact]
    public void Rejects_a_start_between_slots()
    {
        var start = Local(10).AddMinutes(30);

        var error = Assert.Throws<DomainException>(
            () => { Reservation.Create(Room(), UserId, new TimeSlot(start, start.AddHours(1)), Now); });

        Assert.Equal("not_on_slot_boundary", error.Code);
    }

    [Fact]
    public void Rejects_a_date_too_far_ahead()
    {
        var start = Local(10).AddDays(61);

        var error = Assert.Throws<DomainException>(
            () => { Reservation.Create(Room(), UserId, new TimeSlot(start, start.AddHours(1)), Now); });

        Assert.Equal("too_far_ahead", error.Code);
    }

    [Fact]
    public void Rejects_an_inactive_resource()
    {
        var room = Room();
        room.Update(room.Name, room.Description, room.Capacity, room.Schedule, isActive: false);

        var error = Assert.Throws<DomainException>(
            () => { Reservation.Create(room, UserId, new TimeSlot(Local(10), Local(11)), Now); });

        Assert.Equal("resource_inactive", error.Code);
    }

    [Fact]
    public void Customer_can_cancel_until_the_notice_period()
    {
        var reservation = Book(startHour: 10, minutes: 60);

        reservation.Cancel(Local(9), byAdmin: false);

        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.Equal(Local(9), reservation.CancelledAt);
    }

    [Fact]
    public void Only_an_admin_can_cancel_inside_the_notice_period()
    {
        var reservation = Book(startHour: 10, minutes: 60);
        var late = Local(9).AddMinutes(1);

        var error = Assert.Throws<DomainException>(() => { reservation.Cancel(late, byAdmin: false); });
        Assert.Equal("too_late_to_cancel", error.Code);

        reservation.Cancel(late, byAdmin: true);
        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
    }

    [Fact]
    public void Cannot_cancel_twice()
    {
        var reservation = Book(startHour: 10, minutes: 60);
        reservation.Cancel(Now, byAdmin: false);

        var error = Assert.Throws<DomainException>(() => { reservation.Cancel(Now, byAdmin: false); });

        Assert.Equal(ErrorKind.Conflict, error.Kind);
    }

    private static Reservation Book(int startHour, int minutes) => Reservation.Create(
        Room(), UserId, new TimeSlot(Local(startHour), Local(startHour).AddMinutes(minutes)), Now);

    private static DateTimeOffset Local(int hour) => new(2030, 1, 15, hour, 0, 0, TimeSpan.FromHours(1));

    private static Resource Room() =>
        new("Room", null, 4, new ResourceSchedule("Europe/Bratislava", new(7, 0), new(18, 0), 60));
}
