using DigiTFactory.Libraries.Analyzers.Testing;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class ApiSuitePresenceAnalyzerTests
{
    private const string GenericFactory = @"
namespace Microsoft.AspNetCore.Mvc.Testing
{
    public class WebApplicationFactory<TEntryPoint> { }
}
public sealed class Program { }
";

    [Fact]
    public async Task GenericWebApplicationFactory_WhenUnqualified_HasNoDiagnostic()
    {
        var source = "using Microsoft.AspNetCore.Mvc.Testing;" + GenericFactory + @"
public sealed class ApiSuite : WebApplicationFactory<Program> { }
";

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task GenericWebApplicationFactory_WhenQualified_HasNoDiagnostic()
    {
        var source = GenericFactory + @"
public sealed class ApiSuite : global::Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> { }
";

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task WebApplicationFactory_WhenIdentifierName_HasNoDiagnostic()
    {
        var source = @"
public class WebApplicationFactory { }
public sealed class ApiSuite : WebApplicationFactory { }
";

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task IntegrationTests_WhenApiSuiteIsAbsent_ReportsQG706()
    {
        var source = @"
public sealed class ApiTests
{
    public void HappyPath() { }
}
";

        var diagnostics = await RunAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG706", diagnostic.Id);
        Assert.Contains("Probe.IntegrationTests", diagnostic.GetMessage());
    }

    private static Task<System.Collections.Immutable.ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>> RunAsync(string source)
        => AnalyzerTestHost.RunAsync(source, new ApiSuitePresenceAnalyzer(), "Probe.IntegrationTests",
            "6-msa/BC-Probe/src/Probe.IntegrationTests/Probe.IntegrationTests.csproj");
}
