using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Booking.Infrastructure;

public static class InfrastructureExtensions
{
    public static IServiceCollection AddBookingDatabase(this IServiceCollection services, string connectionString) =>
        services.AddDbContext<BookingDbContext>(options => options.UseNpgsql(
            connectionString,
            // Also retries deadlocks (40P01), which concurrent inserts can cause on an exclusion constraint.
            npgsql => npgsql.EnableRetryOnFailure()));
}
