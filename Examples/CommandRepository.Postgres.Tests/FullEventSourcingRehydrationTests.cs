using System.Text.Json;
using DigiTFactory.Libraries.CommandRepository.Postgres.Configuration;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace DigiTFactory.Libraries.CommandRepository.Postgres.Tests;

public sealed class FullEventSourcingRehydrationTests
{
    [Fact]
    public async Task FullEs_PostgreSQL_SavesReplaysReadsHistoryAndRejectsDuplicateVersion()
    {
        var schema = PostgresTestDatabase.NewSchemaName("full_es");
        await PostgresTestDatabase.ResetSchemaAsync(schema);

        try
        {
            var id = Guid.NewGuid();
            var firstToken = Guid.NewGuid();
            var secondToken = Guid.NewGuid();

            await using var db = NewContext(schema);
            await db.Database.EnsureCreatedAsync();
            var repository = NewRepository(db);

            await repository.SaveEventAsync(NewEvent(id, 1, firstToken, balanceDelta: 10));
            await repository.SaveEventAsync(NewEvent(id, 2, secondToken, balanceDelta: 5));

            var replay = await repository.GetById(id, default);
            var historical = await repository.GetByIdAndVersion(id, 1, default);
            var byCorrelation = await repository.GetByCorrelationToken(secondToken, default);

            Assert.Equal(new long[] { 1, 2 }, replay.Select(m => m.Version));
            Assert.Equal(new[] { 10, 15 }, replay.Select(m => m.Balance));
            Assert.Equal(15, replay[^1].Balance);
            Assert.Equal(1, historical.Version);
            Assert.Equal(10, historical.Balance);
            Assert.Equal(2, byCorrelation.Version);
            Assert.Equal(15, byCorrelation.Balance);
            Assert.Equal(2, await repository.GetEventCountAsync(id));

            // A fresh context is essential: otherwise EF rejects an already tracked key
            // before Npgsql sends the INSERT, and the PostgreSQL constraint is not tested.
            await using var duplicateDb = NewContext(schema);
            var duplicateRepository = NewRepository(duplicateDb);
            var duplicate = NewEvent(id, 2, Guid.NewGuid(), balanceDelta: 100);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => duplicateRepository.SaveEventAsync(duplicate));
            var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException.SqlState);

            await using var verificationDb = NewContext(schema);
            Assert.Equal(2, await verificationDb.Events.CountAsync(e => e.Id == id));
            Assert.Null(await verificationDb.Events.SingleOrDefaultAsync(
                e => e.CorrelationToken == duplicate.CorrelationToken));
        }
        finally
        {
            await PostgresTestDatabase.DropSchemaAsync(schema);
        }
    }

    private static FullEsEventStoreDbContext NewContext(string schema)
        => new(
            PostgresTestDatabase.CreateOptions(),
            new EventStoreOptions { SchemaName = schema });

    private static FullEventSourcingRepository<TestContext, TestModel> NewRepository(
        EventStoreDbContext db)
        => new(
            db,
            NullLogger<FullEventSourcingRepository<TestContext, TestModel>>.Instance,
            new TestRehydrator());

    private static DomainEventEntry NewEvent(
        Guid id,
        long version,
        Guid correlationToken,
        int balanceDelta)
        => new()
        {
            Id = id,
            Version = version,
            CorrelationToken = correlationToken,
            BoundedContext = "PostgreSQL smoke",
            CommandName = "AddBalance",
            SubjectName = "integration-test",
            ChangedValueObjectsJson = JsonSerializer.Serialize(new { BalanceDelta = balanceDelta }),
            Result = "Success",
            CreatedAt = DateTime.UtcNow
        };

    private sealed class FullEsEventStoreDbContext : EventStoreDbContext
    {
        internal FullEsEventStoreDbContext(
            DbContextOptions<EventStoreDbContext> options,
            EventStoreOptions storeOptions)
            : base(options, storeOptions)
        {
        }
    }

    private sealed class TestContext : IBoundedContext { }

    // A real domain-side rehydrator: each persisted JSON event is applied to the
    // preceding state, so historical and latest reads cannot be simple row mappings.
    private sealed class TestRehydrator : IEventStreamRehydrator<TestContext, TestModel>
    {
        public IReadOnlyList<TestModel> Rehydrate(IReadOnlyList<DomainEventEntry> events)
        {
            var states = new List<TestModel>();
            var balance = 0;

            foreach (var entry in events.OrderBy(e => e.Version))
            {
                using var json = JsonDocument.Parse(entry.ChangedValueObjectsJson);
                balance += json.RootElement.GetProperty("BalanceDelta").GetInt32();
                states.Add(new TestModel
                {
                    Id = entry.Id,
                    Version = entry.Version,
                    CorrelationToken = entry.CorrelationToken,
                    CommandName = entry.CommandName,
                    SubjectName = entry.SubjectName,
                    Balance = balance,
                    Invariants = new Dictionary<string, IValueObject>
                    {
                        ["Balance"] = new BalanceValueObject(balance)
                    }
                });
            }

            return states;
        }
    }

    private sealed record BalanceValueObject(int Value) : IValueObject;

    private sealed class TestModel : IAnemicModel<TestContext>
    {
        public Guid Id { get; init; }
        public long Version { get; init; }
        public Guid CorrelationToken { get; init; }
        public string CommandName { get; init; } = string.Empty;
        public string SubjectName { get; init; } = string.Empty;
        public int Balance { get; init; }
        public IDictionary<string, IValueObject> Invariants { get; init; } =
            new Dictionary<string, IValueObject>();
        public IDictionary<string, IValueObject> GetValueObjects() => Invariants;
    }
}
