using Booking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Booking.Infrastructure.Configurations;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations", table =>
            table.HasCheckConstraint("ck_reservations_period", "ends_at > starts_at"));
        builder.Property(reservation => reservation.Id).ValueGeneratedNever();

        // The exclusion constraint filters on the text 'Active': see the PreventDoubleBooking migration.
        builder.Property(reservation => reservation.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(reservation => reservation.Resource).WithMany()
            .HasForeignKey(reservation => reservation.ResourceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(reservation => reservation.User).WithMany()
            .HasForeignKey(reservation => reservation.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(reservation => new { reservation.UserId, reservation.StartsAt });
        builder.HasIndex(reservation => new { reservation.ResourceId, reservation.StartsAt });
    }
}
