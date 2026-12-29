using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Booking.Infrastructure;

public static class DatabaseErrors
{
    public const string NoOverlapConstraint = "ex_reservations_no_overlap";

    public static bool IsOverlap(this DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: NoOverlapConstraint,
        };

    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
