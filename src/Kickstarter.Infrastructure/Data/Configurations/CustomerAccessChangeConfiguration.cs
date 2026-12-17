using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class CustomerAccessChangeConfiguration : IEntityTypeConfiguration<CustomerAccessChange>
{
    public void Configure(EntityTypeBuilder<CustomerAccessChange> builder)
    {
        builder.HasKey(change => change.Sequence);
        builder.HasIndex(change => change.Id).IsUnique();
        builder.HasIndex(change => new { change.CustomerId, change.Sequence });
        builder.Property(change => change.Reason).HasMaxLength(1000);

        builder
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(change => change.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
