using DigiTFactory.Libraries.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class ServiceLocalScopeTests
{
    private const string NoSuite = "public sealed class ContractOrE2ETests { }";

    [Theory]
    [InlineData("ContractClientJournal.IntegrationTests")]
    [InlineData("E2E.IntegrationTests")]
    [InlineData("Client.ApiTests")]
    public async Task ContractE2EOrConsumerApiTests_WithoutOwnedProjection_HaveNoQG706OrQG707(string assemblyName)
    {
        var api = await AnalyzerTestHost.RunAsync(NoSuite, new ApiSuitePresenceAnalyzer(), assemblyName);
        var projections = await AnalyzerTestHost.RunAsync(NoSuite, new ProjectionCoveragePresenceAnalyzer(), assemblyName);

        Assert.Empty(api);
        Assert.Empty(projections);
    }

    [Fact]
    public async Task ServiceLocalIntegrationTests_WithoutSuiteAndProjection_ReportsBothRules()
    {
        const string assemblyName = "Journal.IntegrationTests";
        var api = await AnalyzerTestHost.RunAsync(NoSuite, new ApiSuitePresenceAnalyzer(), assemblyName);
        var projections = await AnalyzerTestHost.RunAsync(NoSuite, new ProjectionCoveragePresenceAnalyzer(), assemblyName);

        Assert.Equal("QG706", Assert.Single(api).Id);
        Assert.Equal("QG707", Assert.Single(projections).Id);
    }
}
