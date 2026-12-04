using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DigiTFactory.Libraries.CommandRepository.Postgres.Tests;

public sealed class EventStoreRegistrationTests
{
    [Theory]
    [InlineData(null, "DigiTFactory.Libraries.CommandRepository.Postgres")]
    [InlineData("DigiTFactory.Libraries.CommandRepository.Postgres.Tests", "DigiTFactory.Libraries.CommandRepository.Postgres.Tests")]
    public async Task AddEventStorePostgres_AllowsConsumerMigrationsAssembly(
        string? consumerAssembly,
        string expectedAssembly)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var callbackCalls = 0;
        services.AddEventStorePostgres<TestContext, TestModel>(
            "Host=localhost;Database=postgres;Username=postgres",
            configureNpgsql: npgsql =>
            {
                callbackCalls++;
                if (consumerAssembly is not null)
                    npgsql.MigrationsAssembly(consumerAssembly);
            });
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<EventStoreDbContext>();
        var migrations = ((IInfrastructure<IServiceProvider>)db).Instance
            .GetRequiredService<IMigrationsAssembly>();

        Assert.Equal(expectedAssembly, migrations.Assembly.GetName().Name);
        Assert.Equal(1, callbackCalls);
    }

    private sealed class TestContext : IBoundedContext { }

    private sealed class TestModel : IAnemicModel<TestContext>
    {
        public Guid Id { get; init; }
        public long Version { get; init; }
        public Guid CorrelationToken { get; init; }
        public string CommandName { get; init; } = string.Empty;
        public string SubjectName { get; init; } = string.Empty;
        public IDictionary<string, IValueObject> Invariants { get; init; }
            = new Dictionary<string, IValueObject>();
        public IDictionary<string, IValueObject> GetValueObjects() => Invariants;
    }
}
