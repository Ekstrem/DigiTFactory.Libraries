using DigiTFactory.Libraries.CommandRepository.Postgres.Configuration;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DigiTFactory.Libraries.CommandRepository.Postgres.Tests;

public sealed class EventStoreRebuildServiceTests
{
    [Fact]
    public async Task Rebuild_PostgreSQL_WhenEventsExist_ProjectsInVersionOrder()
    {
        var schema = PostgresTestDatabase.NewSchemaName("rebuild");
        await PostgresTestDatabase.ResetSchemaAsync(schema);

        try
        {
            var id = Guid.NewGuid();
            await using var db = new RebuildEventStoreDbContext(
                PostgresTestDatabase.CreateOptions(),
                new EventStoreOptions { SchemaName = schema });
            await db.Database.EnsureCreatedAsync();

            db.Events.AddRange(
                NewEvent(id, 3),
                NewEvent(id, 1),
                NewEvent(id, 2));
            await db.SaveChangesAsync();

            var projector = new RecordingProjector();
            var rebuild = new EventStoreRebuildService<TestContext>(
                db, projector, NullLogger<EventStoreRebuildService<TestContext>>.Instance);

            await rebuild.RebuildAsync();

            Assert.Equal(new long[] { 1, 2, 3 }, projector.Versions);
        }
        finally
        {
            await PostgresTestDatabase.DropSchemaAsync(schema);
        }
    }

    private static DomainEventEntry NewEvent(Guid id, long version)
        => new()
        {
            Id = id,
            Version = version,
            CorrelationToken = Guid.NewGuid(),
            BoundedContext = "PostgreSQL smoke",
            CommandName = "Rebuild",
            SubjectName = "integration-test",
            ChangedValueObjectsJson = "{}",
            Result = "Success",
            CreatedAt = DateTime.UtcNow
        };

    private sealed class RebuildEventStoreDbContext : EventStoreDbContext
    {
        internal RebuildEventStoreDbContext(
            DbContextOptions<EventStoreDbContext> options,
            EventStoreOptions storeOptions)
            : base(options, storeOptions)
        {
        }
    }

    private sealed class TestContext : IBoundedContext { }

    private sealed class RecordingProjector : IEventProjector
    {
        public List<long> Versions { get; } = new();

        public Task ProjectAsync(DomainEventEntry entry, CancellationToken ct = default)
        {
            Versions.Add(entry.Version);
            return Task.CompletedTask;
        }
    }
}
