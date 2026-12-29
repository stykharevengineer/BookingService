namespace Booking.Domain;

public enum UserRole
{
    Customer,
    Admin,
}

public sealed class User
{
    private User() { } // EF Core

    public User(string email, string displayName, UserRole role, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        Email = NormalizeEmail(email);
        DisplayName = displayName.Trim();
        Role = role;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void SetPasswordHash(string hash) => PasswordHash = hash;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
