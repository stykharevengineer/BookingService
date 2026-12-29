using Booking.Api.Endpoints;
using Booking.Domain;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

public sealed class ResourceService(BookingDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<ResourceResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var resources = await db.Resources.AsNoTracking()
            .Where(resource => resource.IsActive)
            .OrderBy(resource => resource.Name)
            .ToListAsync(cancellationToken);
        return [.. resources.Select(ResourceResponse.From)];
    }

    public async Task<ResourceResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ResourceResponse.From(await FindAsync(id, cancellationToken));

    public async Task<ResourceResponse> CreateAsync(ResourceRequest request, CancellationToken cancellationToken)
    {
        var resource = new Resource(request.Name, request.Description, request.Capacity, request.ToSchedule());
        db.Resources.Add(resource);
        await db.SaveChangesAsync(cancellationToken);
        return ResourceResponse.From(resource);
    }

    public async Task<ResourceResponse> UpdateAsync(Guid id, ResourceRequest request, CancellationToken cancellationToken)
    {
        var resource = await FindAsync(id, cancellationToken);
        resource.Update(request.Name, request.Description, request.Capacity, request.ToSchedule(), request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return ResourceResponse.From(resource);
    }

    public async Task<AvailabilityResponse> GetAvailabilityAsync(Guid id, DateOnly date, CancellationToken cancellationToken)
    {
        // Leaves room for time zone arithmetic at both ends of the calendar.
        if (date.Year is < 2000 or > 2100)
        {
            throw new DomainException(ErrorKind.Validation, "invalid_date", "The date is out of range.");
        }

        var resource = await FindAsync(id, cancellationToken);
        var schedule = resource.Schedule;
        var window = schedule.OpeningWindow(date);

        var periods = await db.Reservations.AsNoTracking()
            .Where(r => r.ResourceId == id
                && r.Status == ReservationStatus.Active
                && r.StartsAt < window.End
                && r.EndsAt > window.Start)
            .Select(r => new { r.StartsAt, r.EndsAt })
            .ToListAsync(cancellationToken);
        var taken = periods.ConvertAll(period => new TimeSlot(period.StartsAt, period.EndsAt));

        var now = clock.GetUtcNow();
        var slots = schedule.SlotsFor(date).Select(slot => new SlotResponse(
            slot.Start,
            slot.End,
            schedule.ToLocal(slot.Start).ToString("HH:mm"),
            resource.IsActive && slot.Start > now && !taken.Exists(slot.Overlaps)));

        return new AvailabilityResponse(resource.Id, date, resource.TimeZoneId, [.. slots]);
    }

    private async Task<Resource> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Resources.SingleOrDefaultAsync(resource => resource.Id == id, cancellationToken)
        ?? throw new DomainException(ErrorKind.NotFound, "resource_not_found", "Resource not found.");
}
