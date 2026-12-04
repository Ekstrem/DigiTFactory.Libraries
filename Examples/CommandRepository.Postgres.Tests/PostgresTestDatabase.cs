using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DigiTFactory.Libraries.CommandRepository.Postgres.Tests;

internal static class PostgresTestDatabase
{
    internal static string ConnectionString
        => Environment.GetEnvironmentVariable("DTF_TEST_POSTGRES")
            ?? throw new InvalidOperationException(
                "DTF_TEST_POSTGRES must contain a PostgreSQL connection string. " +
                "These integration tests require a real database and never skip.");

    internal static string NewSchemaName(string prefix)
        => $"{prefix}_{Guid.NewGuid():N}";

    internal static DbContextOptions<EventStoreDbContext> CreateOptions()
        => new DbContextOptionsBuilder<EventStoreDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

    internal static async Task ResetSchemaAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE; CREATE SCHEMA \"{schema}\";";
        await command.ExecuteNonQueryAsync();
    }

    internal static async Task DropSchemaAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE;";
        await command.ExecuteNonQueryAsync();
    }
}
