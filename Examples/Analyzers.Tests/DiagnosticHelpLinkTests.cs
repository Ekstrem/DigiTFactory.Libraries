using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class DiagnosticHelpLinkTests
{
    [Fact]
    public void EveryAnalyzerDiagnostic_ContainsCanonicalQGHelpLink()
    {
        var assemblies = new[]
        {
            typeof(Domain.AggregateFactoryAnalyzer).Assembly,
            typeof(DomainServices.BusAdapterAnalyzer).Assembly,
            typeof(Application.CommandHandlerProviderAnalyzer).Assembly,
            typeof(Storage.ProjectionUpsertAnalyzer).Assembly,
            typeof(CrossCutting.NoAbstractAggregateAnalyzer).Assembly,
            typeof(Resilience.NoSyncOverAsyncAnalyzer).Assembly,
            typeof(Testing.AggregateCoveragePresenceAnalyzer).Assembly
        };
        var analyzers = assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(type))
            .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type)!)
            .ToArray();
        var descriptors = analyzers.SelectMany(analyzer => analyzer.SupportedDiagnostics).ToArray();

        // 51 прежняя диагностика + QG017 + QG023 + QG025 + QG112 + QG615 + QG616.
        Assert.Equal(57, descriptors.Length);
        foreach (var descriptor in descriptors)
        {
            var expected = ExpectedLink(descriptor.Id);
            Assert.Equal(expected, descriptor.HelpLinkUri);
            Assert.Contains(expected, descriptor.MessageFormat.ToString());
        }
    }

    private static string ExpectedLink(string id)
    {
        var normalized = id.Length > 5 ? id.Substring(0, 5) : id;
        var number = int.Parse(normalized.Substring(2));
        var document = number < 100 ? "01-domain.md"
            : number < 200 ? "02-domainservices.md"
            : number < 300 ? "03-application.md"
            : number < 400 ? "04-storage.md"
            : number < 500 ? "05-api.md"
            : number < 600 ? "06-internalcontracts.md"
            : "07-crosscutting.md";
        return "https://github.com/Ekstrem/DigiTFactory.Libraries/blob/master/Docs/qg/"
            + document + "#qg-" + normalized.Substring(2);
    }
}
