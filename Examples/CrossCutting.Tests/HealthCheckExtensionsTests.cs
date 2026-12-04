using DigiTFactory.Libraries.CrossCutting.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Xunit;

namespace DigiTFactory.Libraries.CrossCutting.Tests;

public sealed class HealthCheckExtensionsTests
{
    [Fact]
    public async Task AddDependencyHealthCheck_RegistersNamedCheckAndRunsProbe()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var probeCalls = 0;
        services.AddDependencyHealthCheck(
            "catalog",
            _ =>
            {
                probeCalls++;
                return Task.FromResult(true);
            },
            "ready",
            "dependency");
        await using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        var registration = Assert.Single(options.Registrations);
        Assert.Equal("catalog", registration.Name);
        Assert.Equal(
            new[] { "dependency", "ready" },
            registration.Tags.OrderBy(tag => tag));

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        var entry = Assert.Single(report.Entries);
        Assert.Equal("catalog", entry.Key);
        Assert.Equal(HealthStatus.Healthy, entry.Value.Status);
        Assert.Equal(1, probeCalls);
    }

    [Fact]
    public async Task AddDependencyHealthCheck_ProbeThrows_ReturnsUnhealthyWithOriginalException()
    {
        var expectedException = new InvalidOperationException("Catalog unavailable.");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDependencyHealthCheck("catalog", _ => throw expectedException);
        await using var provider = services.BuildServiceProvider();

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        var entry = Assert.Single(report.Entries);
        Assert.Equal(HealthStatus.Unhealthy, report.Status);
        Assert.Equal(HealthStatus.Unhealthy, entry.Value.Status);
        Assert.Same(expectedException, entry.Value.Exception);
    }
}
