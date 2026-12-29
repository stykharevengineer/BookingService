using System.ComponentModel.DataAnnotations;
using Booking.Domain;

namespace Booking.Api.Endpoints;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [Required, MaxLength(100)] string DisplayName);

public sealed record LoginRequest(
    [Required, MaxLength(254)] string Email,
    [Required, MaxLength(128)] string Password);

public sealed record TokenResponse(string AccessToken, DateTimeOffset ExpiresAt, string DisplayName, string Role);

public sealed record ResourceRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(500)] string? Description,
    [Range(1, 10_000)] int Capacity,
    [Required, MaxLength(64)] string TimeZoneId,
    TimeOnly OpensAt,
    TimeOnly ClosesAt,
    int SlotMinutes,
    bool IsActive = true)
{
    public ResourceSchedule ToSchedule() => new(TimeZoneId, OpensAt, ClosesAt, SlotMinutes);
}

public sealed record ResourceResponse(
    Guid Id, string Name, string? Description, int Capacity, string TimeZoneId,
    TimeOnly OpensAt, TimeOnly ClosesAt, int SlotMinutes, bool IsActive)
{
    public static ResourceResponse From(Resource resource) => new(
        resource.Id, resource.Name, resource.Description, resource.Capacity, resource.TimeZoneId,
        resource.OpensAt, resource.ClosesAt, resource.SlotMinutes, resource.IsActive);
}

public sealed record SlotResponse(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string LocalStart, bool IsAvailable);

public sealed record AvailabilityResponse(
    Guid ResourceId, DateOnly Date, string TimeZoneId, IReadOnlyList<SlotResponse> Slots);

public sealed record ReservationRequest(Guid ResourceId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public sealed record ReservationResponse(
    Guid Id, Guid ResourceId, string ResourceName, string TimeZoneId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, DateTimeOffset CreatedAt)
{
    public static ReservationResponse From(Reservation reservation) => new(
        reservation.Id, reservation.ResourceId, reservation.Resource.Name, reservation.Resource.TimeZoneId,
        reservation.StartsAt, reservation.EndsAt, reservation.Status.ToString(), reservation.CreatedAt);
}

public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
