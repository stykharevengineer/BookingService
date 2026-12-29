using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Booking.Api.Auth;
using Booking.Api.Services;
using Booking.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Booking.Api.Endpoints;

public static class ApiEndpoints
{
    public static void MapBookingApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        MapAuth(api.MapGroup("/auth").WithTags("Auth"));
        MapResources(api.MapGroup("/resources").WithTags("Resources"));
        MapBookings(api.MapGroup("/bookings").WithTags("Bookings"));
    }

    private static void MapAuth(RouteGroupBuilder group)
    {
        group.RequireRateLimiting(AuthExtensions.AuthRateLimit);

        group.MapPost("/register", async (RegisterRequest request, AuthService service, CancellationToken ct) =>
            TypedResults.Ok(await service.RegisterAsync(request, ct)));

        group.MapPost("/login", async (LoginRequest request, AuthService service, CancellationToken ct) =>
            TypedResults.Ok(await service.LoginAsync(request, ct)));
    }

    private static void MapResources(RouteGroupBuilder group)
    {
        group.MapGet("/", async (ResourceService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id:guid}", async (Guid id, ResourceService service, CancellationToken ct) =>
            TypedResults.Ok(await service.GetAsync(id, ct)));

        group.MapGet("/{id:guid}/availability", async (Guid id, DateOnly date, ResourceService service, CancellationToken ct) =>
            TypedResults.Ok(await service.GetAvailabilityAsync(id, date, ct)));

        group.MapPost("/", async (ResourceRequest request, ResourceService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(request, ct);
            return TypedResults.Created($"/api/resources/{created.Id}", created);
        }).RequireAuthorization(AuthExtensions.AdminPolicy);

        group.MapPut("/{id:guid}", async (Guid id, ResourceRequest request, ResourceService service, CancellationToken ct) =>
            TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .RequireAuthorization(AuthExtensions.AdminPolicy);
    }

    private static void MapBookings(RouteGroupBuilder group)
    {
        group.RequireAuthorization();

        group.MapPost("/", async Task<Created<ReservationResponse>> (
            ReservationRequest request, ClaimsPrincipal user, ReservationService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(request, CurrentUser.From(user), ct);
            return TypedResults.Created($"/api/bookings/{created.Id}", created);
        });

        group.MapGet("/", async (
            ClaimsPrincipal user, ReservationService service, CancellationToken ct, ReservationStatus? status = null,
            [Range(1, 10_000)] int page = 1, [Range(1, 100)] int pageSize = 20) =>
            TypedResults.Ok(await service.ListAsync(CurrentUser.From(user).Id, null, status, page, pageSize, ct)));

        group.MapGet("/all", async (
            ReservationService service, CancellationToken ct, Guid? resourceId = null, ReservationStatus? status = null,
            [Range(1, 10_000)] int page = 1, [Range(1, 100)] int pageSize = 20) =>
            TypedResults.Ok(await service.ListAsync(null, resourceId, status, page, pageSize, ct)))
            .RequireAuthorization(AuthExtensions.AdminPolicy);

        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, ReservationService service, CancellationToken ct) =>
            TypedResults.Ok(await service.GetAsync(id, CurrentUser.From(user), ct)));

        group.MapPost("/{id:guid}/cancel", async (Guid id, ClaimsPrincipal user, ReservationService service, CancellationToken ct) =>
            TypedResults.Ok(await service.CancelAsync(id, CurrentUser.From(user), ct)));
    }
}
