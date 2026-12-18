using System.Security.Claims;
using System.Text.Json;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Kickstarter.Infrastructure.Data;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class EntityChangeHistoryIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : BaseTest(fixture, output)
{
    [Fact]
    public async Task GivenSaveChangesAsync_WhenMultipleFieldsChange_ThenRecordOnlyAllowlistedFieldsInOneChangeSet()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var userId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var entityKey = JsonSerializer.Serialize(new { Id = userId });

        await SetupDbContextAsync(async db =>
        {
            db.Users.Add(
                new ApplicationUser
                {
                    Id = userId,
                    FirstName = "Casey",
                    LastName = "Bell",
                }
            );

            await db.SaveChangesAsync(ct);
        });

        // Act
        await WithServicesAsync(async services =>
        {
            var accessor = services.GetRequiredService<IHttpContextAccessor>();
            var previousContext = accessor.HttpContext;

            accessor.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId.ToString())], "Test")
                ),
            };

            try
            {
                var db = services.GetRequiredService<ApplicationDbContext>();
                var user = await db.Users.SingleAsync(user => user.Id == userId, ct);
                user.FirstName = "Taylor";
                user.LastName = null;
                user.PasswordHash = "excluded from history";
                await db.SaveChangesAsync(ct);
                await db.SaveChangesAsync(ct);
            }
            finally
            {
                accessor.HttpContext = previousContext;
            }
        });

        // Assert
        await InspectDbContextAsync(async db =>
        {
            var changes = await db
                .EntityChangeHistory.Where(row =>
                    row.EntityKey == entityKey && row.Operation == EntityChangeOperation.Update
                )
                .ToListAsync(ct);

            changes.Count.ShouldBe(2);
            changes.Select(row => row.ChangeSetId).Distinct().ShouldHaveSingleItem();
            changes.ShouldAllBe(row => row.ActorId == actorId && row.OccurredAtUtc == Clock.GetUtcNow());

            var firstName = changes.Single(row => row.FieldName == nameof(ApplicationUser.FirstName));
            firstName.OldValue.ShouldBe(JsonSerializer.Serialize("Casey"));
            firstName.NewValue.ShouldBe(JsonSerializer.Serialize("Taylor"));

            var lastName = changes.Single(row => row.FieldName == nameof(ApplicationUser.LastName));
            lastName.OldValue.ShouldBe(JsonSerializer.Serialize("Bell"));
            lastName.NewValue.ShouldBe("null");
        });
    }

    [Fact]
    public async Task GivenSaveChanges_WhenAnEntityIsInsertedAndDeleted_ThenRecordOneSidedHistoryInSeparateChangeSets()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Casey" };
        var entityKey = JsonSerializer.Serialize(new { user.Id });

        // Act
        await SetupDbContextAsync(db =>
        {
            db.Users.Add(user);
            db.SaveChanges();
            db.Users.Remove(user);
            db.SaveChanges();
            return Task.CompletedTask;
        });

        // Assert
        await InspectDbContextAsync(async db =>
        {
            var changes = await db
                .EntityChangeHistory.Where(row =>
                    row.EntityKey == entityKey && row.FieldName == nameof(ApplicationUser.FirstName)
                )
                .ToListAsync(ct);

            changes.Count.ShouldBe(2);
            var insert = changes.Single(row => row.Operation == EntityChangeOperation.Insert);
            var delete = changes.Single(row => row.Operation == EntityChangeOperation.Delete);
            insert.ChangeSetId.ShouldNotBe(delete.ChangeSetId);
            insert.OldValue.ShouldBeNull();
            insert.NewValue.ShouldBe(JsonSerializer.Serialize("Casey"));
            delete.OldValue.ShouldBe(insert.NewValue);
            delete.NewValue.ShouldBeNull();
        });
    }

    [Fact]
    public async Task GivenSaveChangesAsync_WhenAFailedSaveIsRetried_ThenRecordOnlyTheSuccessfulAttempt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var user = new ApplicationUser { Id = Guid.NewGuid(), NormalizedUserName = "HISTORY-RETRY" };
        var entityKey = JsonSerializer.Serialize(new { user.Id });

        await SetupDbContextAsync(async db =>
        {
            db.Users.Add(new ApplicationUser { Id = Guid.NewGuid(), NormalizedUserName = user.NormalizedUserName });
            await db.SaveChangesAsync(ct);
        });

        // Act
        await SetupDbContextAsync(async db =>
        {
            db.Users.Add(user);
            await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));

            user.NormalizedUserName = "HISTORY-RETRY-UNIQUE";
            user.FirstName = "After retry";
            await db.SaveChangesAsync(ct);
        });

        // Assert
        await InspectDbContextAsync(async db =>
        {
            var changes = await db
                .EntityChangeHistory.Where(row =>
                    row.EntityKey == entityKey && row.FieldName == nameof(ApplicationUser.FirstName)
                )
                .ToListAsync(ct);

            changes.ShouldHaveSingleItem().NewValue.ShouldBe(JsonSerializer.Serialize("After retry"));
        });
    }

    [Fact]
    public async Task GivenSaveChangesAsync_WhenTheTransactionRollsBack_ThenPersistNeitherTheEntityNorItsHistory()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Casey" };
        var entityKey = JsonSerializer.Serialize(new { user.Id });

        // Act
        await SetupDbContextAsync(async db =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            await transaction.RollbackAsync(ct);
        });

        // Assert
        await InspectDbContextAsync(async db =>
        {
            (await db.Users.AnyAsync(item => item.Id == user.Id, ct)).ShouldBeFalse();
            (await db.EntityChangeHistory.AnyAsync(row => row.EntityKey == entityKey, ct)).ShouldBeFalse();
        });
    }
}
