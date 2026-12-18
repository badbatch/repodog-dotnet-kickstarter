using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class EntityChangeHistoryConfiguration : IEntityTypeConfiguration<EntityChangeHistory>
{
    public void Configure(EntityTypeBuilder<EntityChangeHistory> builder)
    {
        builder.ToTable("EntityChangeHistory");
        builder.HasKey(history => history.Id);
        builder.Property(history => history.EntityType).HasMaxLength(200);
        builder.Property(history => history.EntityKey).HasMaxLength(240);
        builder.Property(history => history.FieldName).HasMaxLength(128);

        builder.HasIndex(history => new
        {
            history.EntityType,
            history.EntityKey,
            history.OccurredAtUtc,
        });

        builder.HasIndex(history => history.ChangeSetId);
    }
}
