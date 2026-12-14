using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class ConversationMessageConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.Property(message => message.Body).HasMaxLength(4000);
        builder.HasIndex(message => new { message.ConversationId, message.Id });
    }
}
