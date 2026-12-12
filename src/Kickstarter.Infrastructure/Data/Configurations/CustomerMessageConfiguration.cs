using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public sealed class CustomerMessageConfiguration : IEntityTypeConfiguration<CustomerMessage>
{
    public void Configure(EntityTypeBuilder<CustomerMessage> builder)
    {
        builder.Property(message => message.Kind).HasConversion<int>();
        builder.Property(message => message.Email).HasMaxLength(254);
        builder.Property(message => message.Subject).HasMaxLength(160);
        builder.Property(message => message.Body).HasMaxLength(4000);
        builder.Property(message => message.RequestId).HasMaxLength(CustomerMessage.DiagnosticIdMaxLength);
        builder.Property(message => message.CorrelationId).HasMaxLength(CustomerMessage.DiagnosticIdMaxLength);
        builder.HasIndex(message => new { message.ReceivedAtUtc, message.Id }).IsDescending();
    }
}
