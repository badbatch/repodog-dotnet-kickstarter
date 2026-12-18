using System.Security.Claims;
using System.Text.Json;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Kickstarter.Infrastructure.Data.Configurations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Kickstarter.Infrastructure.Data;

public sealed class EntityChangeHistoryInterceptor(TimeProvider clock, IHttpContextAccessor httpContextAccessor)
    : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        StageHistory(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        StageHistory(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void StageHistory(DbContext? db)
    {
        if (db is null)
        {
            return;
        }

        // A failed SaveChanges leaves added entries tracked. Recompute them before a caller retries.
        foreach (
            var pending in db
                .ChangeTracker.Entries<EntityChangeHistory>()
                .Where(entry => entry.State == EntityState.Added)
                .ToArray()
        )
        {
            pending.State = EntityState.Detached;
        }

        var changeSetId = Guid.NewGuid();
        var occurredAt = clock.GetUtcNow();
        var principal = httpContextAccessor.HttpContext?.User;

        Guid? actorId =
            principal?.Identity?.IsAuthenticated == true
            && Guid.TryParse(
                principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub"),
                out var id
            )
                ? id
                : null;

        var history = db
            .ChangeTracker.Entries<IHasChangeHistory>()
            .SelectMany(entry => GetHistory(entry, changeSetId, occurredAt, actorId))
            .ToArray();

        db.AddRange(history);
    }

    private static IEnumerable<EntityChangeHistory> GetHistory(
        EntityEntry entry,
        Guid changeSetId,
        DateTimeOffset occurredAt,
        Guid? actorId
    )
    {
        var operation = entry.State switch
        {
            EntityState.Added => EntityChangeOperation.Insert,
            EntityState.Modified => EntityChangeOperation.Update,
            EntityState.Deleted => EntityChangeOperation.Delete,
            _ => (EntityChangeOperation?)null,
        };

        if (operation is null)
        {
            yield break;
        }

        string? entityKey = null;

        foreach (var property in entry.Properties)
        {
            if (property.Metadata.FindAnnotation(PropertyChangeHistoryExtensions.AuditedProperty)?.Value is not true)
            {
                continue;
            }

            if (
                operation == EntityChangeOperation.Update
                && (
                    !property.IsModified
                    || property.Metadata.GetValueComparer().Equals(property.OriginalValue, property.CurrentValue)
                )
            )
            {
                continue;
            }

            entityKey ??= GetStableEntityKeyOrThrow(entry, operation.Value);

            yield return new EntityChangeHistory
            {
                ChangeSetId = changeSetId,
                EntityType = entry.Metadata.Name,
                EntityKey = entityKey,
                Operation = operation.Value,
                FieldName = property.Metadata.Name,
                OldValue =
                    operation == EntityChangeOperation.Insert ? null : JsonSerializer.Serialize(property.OriginalValue),
                NewValue =
                    operation == EntityChangeOperation.Delete ? null : JsonSerializer.Serialize(property.CurrentValue),
                ActorId = actorId,
                OccurredAtUtc = occurredAt,
            };
        }
    }

    private static string GetStableEntityKeyOrThrow(EntityEntry entry, EntityChangeOperation operation)
    {
        var key =
            entry.Metadata.FindPrimaryKey()
            ?? throw new InvalidOperationException($"Change history requires a primary key on {entry.Metadata.Name}.");

        var values = new Dictionary<string, object?>();

        foreach (var keyProperty in key.Properties)
        {
            var property = entry.Property(keyProperty.Name);

            if (property.IsTemporary)
            {
                throw new InvalidOperationException(
                    $"Change history requires the key for {entry.Metadata.Name} to be assigned before saving."
                );
            }

            values.Add(
                keyProperty.Name,
                operation == EntityChangeOperation.Insert ? property.CurrentValue : property.OriginalValue
            );
        }

        return JsonSerializer.Serialize(values);
    }
}
