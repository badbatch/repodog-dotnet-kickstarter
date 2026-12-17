using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(item => item.Id);

        builder
            .HasDiscriminator<string>("Type")
            .HasValue<ConversationNotification>("Conversation")
            .HasValue<CustomerAccessNotification>("CustomerAccess");

        builder.HasIndex(item => new { item.DeliveryId, item.Attempt }).IsUnique();
        builder.Property(item => item.Template).HasConversion<string>().HasMaxLength(100);
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(item => item.Recipient).HasMaxLength(256);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(item => new { item.Status, item.RequestedAtUtc });
    }
}
