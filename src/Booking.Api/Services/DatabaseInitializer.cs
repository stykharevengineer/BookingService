using Booking.Domain;
using Booking.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

/// <summary>Applies migrations and creates the first admin (and demo resources) from the "Seed" settings.</summary>
public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await db.Database.MigrateAsync();

        var seed = app.Configuration.GetSection("Seed");
        if (seed["AdminEmail"] is { Length: > 0 } email && seed["AdminPassword"] is { Length: > 0 } password)
        {
            var admin = new User(email, "Administrator", UserRole.Admin, clock.GetUtcNow());
            if (!await db.Users.AnyAsync(user => user.Email == admin.Email))
            {
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
                admin.SetPasswordHash(hasher.HashPassword(admin, password));
                db.Users.Add(admin);
            }
        }

        if (seed.GetValue<bool>("DemoData") && !await db.Resources.AnyAsync())
        {
            const string zone = "Europe/Bratislava";
            db.Resources.AddRange(
                new Resource("Danube Room", "Meeting room with a projector", 12, new(zone, new(8, 0), new(18, 0), 60)),
                new Resource("Tennis Court 1", "Indoor hard court", 4, new(zone, new(8, 0), new(20, 0), 60)),
                new Resource("Focus Booth", "Soundproof booth for calls", 1, new(zone, new(8, 0), new(18, 0), 60)),
                new Resource("Photo Studio", "Daylight studio with a cyclorama", 8, new(zone, new(10, 0), new(20, 0), 120)));
        }

        await db.SaveChangesAsync();
    }
}
