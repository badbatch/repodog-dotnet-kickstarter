using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(user => user.AccessStatus).TrackChangeHistory();
        builder.Property(user => user.FirstName).TrackChangeHistory();
        builder.Property(user => user.LastName).TrackChangeHistory();
        builder.Property(user => user.AccessVersion).IsConcurrencyToken();
        builder.HasIndex(user => user.AccessStatus);
    }
}
