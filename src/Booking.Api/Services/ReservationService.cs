using Booking.Api.Auth;
using Booking.Api.Endpoints;
using Booking.Domain;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

public sealed class ReservationService(
    BookingDbContext db, TimeProvider clock, ILogger<ReservationService> logger)
{
    public async Task<ReservationResponse> CreateAsync(
        ReservationRequest request, CurrentUser user, CancellationToken cancellationToken)
    {
        var resource = await db.Resources.SingleOrDefaultAsync(r => r.Id == request.ResourceId, cancellationToken)
            ?? throw new DomainException(ErrorKind.NotFound, "resource_not_found", "Resource not found.");

        var slot = new TimeSlot(request.StartsAt, request.EndsAt);
        var reservation = Reservation.Create(resource, user.Id, slot, clock.GetUtcNow());

        // A cheap early answer for the common case. It is NOT the protection against double booking:
        // two requests can both pass this check. The exclusion constraint decides which one wins.
        var isTaken = await db.Reservations.AnyAsync(
            r => r.ResourceId == resource.Id
                && r.Status == ReservationStatus.Active
                && r.StartsAt < slot.End
                && r.EndsAt > slot.Start,
            cancellationToken);
        if (isTaken)
        {
            throw SlotTaken();
        }

        db.Reservations.Add(reservation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsOverlap())
        {
            logger.LogInformation("Lost a race for resource {ResourceId} at {StartsAt}", resource.Id, slot.Start);
            throw SlotTaken();
        }

        return ReservationResponse.From(reservation);
    }

    public async Task<PageResponse<ReservationResponse>> ListAsync(
        Guid? userId, Guid? resourceId, ReservationStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Reservations.AsNoTracking();
        if (userId is not null)
        {
            query = query.Where(r => r.UserId == userId);
        }

        if (resourceId is not null)
        {
            query = query.Where(r => r.ResourceId == resourceId);
        }

        if (status is not null)
        {
            query = query.Where(r => r.Status == status);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(r => r.Resource)
            .OrderByDescending(r => r.StartsAt).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PageResponse<ReservationResponse>([.. items.Select(ReservationResponse.From)], page, pageSize, total);
    }

    public async Task<ReservationResponse> GetAsync(Guid id, CurrentUser user, CancellationToken cancellationToken) =>
        ReservationResponse.From(await FindAsync(id, user, cancellationToken));

    public async Task<ReservationResponse> CancelAsync(Guid id, CurrentUser user, CancellationToken cancellationToken)
    {
        var reservation = await FindAsync(id, user, cancellationToken);
        reservation.Cancel(clock.GetUtcNow(), user.IsAdmin);
        await db.SaveChangesAsync(cancellationToken);
        return ReservationResponse.From(reservation);
    }

    /// <summary>Someone else's booking gives 404, not 403, so that ids can't be probed.</summary>
    private async Task<Reservation> FindAsync(Guid id, CurrentUser user, CancellationToken cancellationToken) =>
        await db.Reservations.Include(r => r.Resource)
            .SingleOrDefaultAsync(r => r.Id == id && (user.IsAdmin || r.UserId == user.Id), cancellationToken)
        ?? throw new DomainException(ErrorKind.NotFound, "booking_not_found", "Booking not found.");

    private static DomainException SlotTaken() =>
        new(ErrorKind.Conflict, "slot_taken", "This time is already booked.");
}
