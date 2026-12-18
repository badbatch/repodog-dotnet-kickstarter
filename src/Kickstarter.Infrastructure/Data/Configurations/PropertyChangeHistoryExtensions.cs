using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kickstarter.Infrastructure.Data.Configurations;

public static class PropertyChangeHistoryExtensions
{
    internal const string AuditedProperty = "ChangeHistory:Audited";

    extension<TProperty>(PropertyBuilder<TProperty> property)
    {
        public PropertyBuilder<TProperty> TrackChangeHistory() => property.HasAnnotation(AuditedProperty, true);
    }
}
