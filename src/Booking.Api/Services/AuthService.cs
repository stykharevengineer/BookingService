using Booking.Api.Auth;
using Booking.Api.Endpoints;
using Booking.Domain;
using Booking.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

public sealed class AuthService(
    BookingDbContext db, IPasswordHasher<User> hasher, TokenIssuer tokens, TimeProvider clock)
{
    public async Task<TokenResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        // The role is never taken from the request: public sign-up creates customers only.
        var user = new User(request.Email, request.DisplayName, UserRole.Customer, clock.GetUtcNow());
        user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            throw new DomainException(ErrorKind.Conflict, "email_taken", "An account with this email already exists.");
        }

        return ToResponse(user);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            // Spend the same time as for a real account, so that response time doesn't reveal which emails exist.
            hasher.HashPassword(null!, request.Password);
            throw InvalidCredentials();
        }

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            throw InvalidCredentials();
        }

        return ToResponse(user);
    }

    private TokenResponse ToResponse(User user)
    {
        var (token, expiresAt) = tokens.Issue(user);
        return new TokenResponse(token, expiresAt, user.DisplayName, user.Role.ToString());
    }

    private static DomainException InvalidCredentials() =>
        new(ErrorKind.Unauthorized, "invalid_credentials", "Wrong email or password.");
}
