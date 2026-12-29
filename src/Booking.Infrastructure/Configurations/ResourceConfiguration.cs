using Booking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Booking.Infrastructure.Configurations;

internal sealed class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.ToTable("resources");
        builder.Property(resource => resource.Id).ValueGeneratedNever();
        builder.Property(resource => resource.Name).HasMaxLength(100);
        builder.Property(resource => resource.Description).HasMaxLength(500);
        builder.Property(resource => resource.TimeZoneId).HasMaxLength(64);
        builder.Ignore(resource => resource.Schedule);
    }
}
