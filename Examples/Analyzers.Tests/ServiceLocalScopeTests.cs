using DigiTFactory.Libraries.Analyzers.Testing;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class ServiceLocalScopeTests
{
    private const string NoSuite = "public sealed class ContractOrE2ETests { }";

    [Theory]
    [InlineData("ContractClientJournal.IntegrationTests", "6-msa/BC-Client/src/Client.ApiTests/ContractClientJournal.IntegrationTests/ContractClientJournal.IntegrationTests.csproj")]
    [InlineData("E2E.IntegrationTests", "6-msa/BC-Client/src/Client.ApiTests/E2E.IntegrationTests/E2E.IntegrationTests.csproj")]
    [InlineData("AnalyticsPrivacy.IntegrationTests", "6-msa/BC-Analytics/src/AnalyticsPrivacy.IntegrationTests/AnalyticsPrivacy.IntegrationTests.csproj")]
    [InlineData("PartnersCatalog.IntegrationTests", "6-msa/BC-Catalog/src/Catalog.ApiTests/PartnersCatalog.IntegrationTests/PartnersCatalog.IntegrationTests.csproj")]
    [InlineData("SomaticDaily.IntegrationTests", "6-msa/BC-DailyMetrics/src/DailyMetrics.ApiTests/SomaticDaily.IntegrationTests/SomaticDaily.IntegrationTests.csproj")]
    [InlineData("PortabilityGateway.IntegrationTests", "6-msa/BC-Portability/src/Portability.ApiTests/PortabilityGateway.IntegrationTests/PortabilityGateway.IntegrationTests.csproj")]
    [InlineData("Client.ApiTests", "6-msa/BC-Client/src/Client.ApiTests/Client.ApiTests.csproj")]
    public async Task ConsumerPairOrE2E_WithoutOwnedProjection_HaveNoQG706OrQG707(
        string assemblyName, string filePath)
    {
        var api = await AnalyzerTestHost.RunAsync(NoSuite, new ApiSuitePresenceAnalyzer(), assemblyName, filePath);
        var projections = await AnalyzerTestHost.RunAsync(NoSuite, new ProjectionCoveragePresenceAnalyzer(), assemblyName, filePath);

        Assert.Empty(api);
        Assert.Empty(projections);
    }

    [Fact]
    public async Task ServiceLocalIntegrationTests_WithoutSuiteAndProjection_ReportsBothRules()
    {
        const string assemblyName = "Journal.IntegrationTests";
        const string filePath = "6-msa/BC-Journal/src/Journal.IntegrationTests/Journal.IntegrationTests.csproj";
        var api = await AnalyzerTestHost.RunAsync(NoSuite, new ApiSuitePresenceAnalyzer(), assemblyName, filePath);
        var projections = await AnalyzerTestHost.RunAsync(NoSuite, new ProjectionCoveragePresenceAnalyzer(), assemblyName, filePath);

        Assert.Equal("QG706", Assert.Single(api).Id);
        Assert.Equal("QG707", Assert.Single(projections).Id);
    }
}
