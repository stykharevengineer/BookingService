using System.Security.Claims;
using Booking.Domain;

namespace Booking.Api.Auth;

public readonly record struct CurrentUser(Guid Id, bool IsAdmin)
{
    public const string IdClaim = "sub";
    public const string RoleClaim = "role";

    public static CurrentUser From(ClaimsPrincipal principal) => new(
        Guid.Parse(principal.FindFirstValue(IdClaim)!),
        principal.IsInRole(nameof(UserRole.Admin)));
}
