using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace DigiTFactory.Libraries.ReadRepository.Postgres.Tests;

public sealed class PostgresReadRepositoryTests
{
    [Fact]
    public async Task PostgreSQL_UpsertReadAndVersionedReplay_ArePersistentAndIdempotent()
    {
        var schema = $"read_{Guid.NewGuid():N}";
        await ResetSchemaAsync(schema);

        try
        {
            var id = Guid.NewGuid();

            await using (var db = NewContext(schema))
            {
                await db.Database.EnsureCreatedAsync();
            }

            await using (var db = NewContext(schema))
            {
                var store = NewStore(db);
                await store.UpsertAsync(Model(id, 1, "initial"));
            }

            // Repeating an ordinary detached upsert updates the same primary key,
            // rather than inserting a second row.
            await using (var db = NewContext(schema))
            {
                var store = NewStore(db);
                await store.UpsertAsync(Model(id, 1, "initial"));
            }

            await using (var db = NewContext(schema))
            {
                var repository = NewRepository(db);
                var model = await repository.GetByIdAsync(id);
                Assert.NotNull(model);
                Assert.Equal(1, model.Version);
                Assert.Equal("initial", model.DisplayName);
                Assert.Equal(1, await repository.CountAsync());
            }

            await using (var db = NewContext(schema))
            {
                var store = NewStore(db);
                Assert.True(await store.UpsertIfNewerAsync(Model(id, 2, "version-two")));
            }

            await using (var db = NewContext(schema))
            {
                var model = await NewRepository(db).GetByIdAsync(id);
                Assert.Equal(2, model.Version);
                Assert.Equal("version-two", model.DisplayName);
            }

            // Replayed and stale events must not overwrite the newer projection.
            await using (var db = NewContext(schema))
            {
                var store = NewStore(db);
                Assert.False(await store.UpsertIfNewerAsync(Model(id, 2, "duplicate")));
                Assert.False(await store.UpsertIfNewerAsync(Model(id, 1, "stale")));
            }

            await using (var db = NewContext(schema))
            {
                var repository = NewRepository(db);
                var model = await repository.GetByIdAsync(id);
                Assert.Equal(2, model.Version);
                Assert.Equal("version-two", model.DisplayName);
                Assert.Equal(1, await repository.CountAsync());
            }
        }
        finally
        {
            await DropSchemaAsync(schema);
        }
    }

    private static TestReadModel Model(Guid id, long version, string displayName)
        => new() { Id = id, Version = version, DisplayName = displayName };

    private static PostgresReadModelStore<TestContext, TestReadModel> NewStore(DbContext db)
        => new(db);

    private static PostgresReadRepository<TestContext, TestReadModel> NewRepository(DbContext db)
        => new(db);

    private static TestReadDbContext NewContext(string schema)
        => new(
            new DbContextOptionsBuilder<TestReadDbContext>()
                .UseNpgsql(ConnectionString)
                .Options,
            schema);

    private static string ConnectionString
        => Environment.GetEnvironmentVariable("DTF_TEST_POSTGRES")
            ?? throw new InvalidOperationException(
                "DTF_TEST_POSTGRES must contain a PostgreSQL connection string. " +
                "These integration tests require a real database and never skip.");

    private static async Task ResetSchemaAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE; CREATE SCHEMA \"{schema}\";";
        await command.ExecuteNonQueryAsync();
    }

    private static async Task DropSchemaAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE;";
        await command.ExecuteNonQueryAsync();
    }

    public sealed class TestContext : IBoundedContext { }

    public sealed class TestReadModel : IVersionedReadModel<TestContext>
    {
        public Guid Id { get; set; }
        public long Version { get; set; }
        public string DisplayName { get; set; } = string.Empty;
    }

    private sealed class TestReadDbContext : DbContext
    {
        private readonly string _schema;

        internal TestReadDbContext(DbContextOptions<TestReadDbContext> options, string schema)
            : base(options)
        {
            _schema = schema;
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema(_schema);
            modelBuilder.Entity<TestReadModel>(entity =>
            {
                entity.ToTable("TestReadModels");
                entity.HasKey(model => model.Id);
                entity.Property(model => model.DisplayName).HasMaxLength(256).IsRequired();
            });
        }
    }
}
