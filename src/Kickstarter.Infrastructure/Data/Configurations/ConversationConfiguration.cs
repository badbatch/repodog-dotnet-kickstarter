using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.HasMany(item => item.Notifications).WithOne().HasForeignKey(item => item.ConversationId);
        builder.Property(conversation => conversation.Kind).HasConversion<int>();
        builder.Property(conversation => conversation.Email).HasMaxLength(256);
        builder.Property(conversation => conversation.Subject).HasMaxLength(160);
        builder.Property(conversation => conversation.RequestId).HasMaxLength(Conversation.DiagnosticIdMaxLength);
        builder.Property(conversation => conversation.CorrelationId).HasMaxLength(Conversation.DiagnosticIdMaxLength);
        builder.Property(conversation => conversation.Version).IsConcurrencyToken();
        builder.HasIndex(conversation => new { conversation.Status, conversation.LastMessageAtUtc });
        builder.HasIndex(conversation => new { conversation.CustomerId, conversation.LastMessageAtUtc });
        builder.HasIndex(conversation => new { conversation.LastMessageAtUtc, conversation.Id }).IsDescending();

        builder
            .HasMany(conversation => conversation.Messages)
            .WithOne()
            .HasForeignKey(message => message.ConversationId);
    }
}
