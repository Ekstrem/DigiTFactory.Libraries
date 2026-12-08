using DigiTFactory.Libraries.Analyzers.Api;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class CommandQueryControllerNamingAnalyzerTests
{
    [Fact]
    public async Task CommandController_IsAllowed()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "[Microsoft.AspNetCore.Mvc.ApiController] public class CommandController : Microsoft.AspNetCore.Mvc.ControllerBase { }",
            new CommandQueryControllerNamingAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QueryController_IsAllowed()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "[Microsoft.AspNetCore.Mvc.ApiController] public class QueryController : Microsoft.AspNetCore.Mvc.ControllerBase { }",
            new CommandQueryControllerNamingAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task InternalController_IsAllowed()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "[Microsoft.AspNetCore.Mvc.ApiController] public class InternalJournalController : Microsoft.AspNetCore.Mvc.ControllerBase { }",
            new CommandQueryControllerNamingAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ContextNamedController_IsReported()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "[Microsoft.AspNetCore.Mvc.ApiController] public class JournalController : Microsoft.AspNetCore.Mvc.ControllerBase { }",
            new CommandQueryControllerNamingAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG410", diagnostic.Id);
        Assert.Contains("JournalController", diagnostic.GetMessage());
    }

    [Fact]
    public async Task PrivacyController_IsReported()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "[Microsoft.AspNetCore.Mvc.ApiController] public class PrivacyController : Microsoft.AspNetCore.Mvc.ControllerBase { }",
            new CommandQueryControllerNamingAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG410", diagnostic.Id);
    }

    [Fact]
    public async Task NonControllerClass_IsIgnored()
    {
        var source = @"
[Microsoft.AspNetCore.Mvc.ApiController]
public class CommandController : Microsoft.AspNetCore.Mvc.ControllerBase { }
public class SomeDomainService { }";

        var diagnostics = await AnalyzerTestHost.RunAsync(
            source, new CommandQueryControllerNamingAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ControllerWithoutApiControllerAttribute_IsIgnored()
    {
        var source = @"
public class SomeController : Microsoft.AspNetCore.Mvc.ControllerBase { }";

        var diagnostics = await AnalyzerTestHost.RunAsync(
            source, new CommandQueryControllerNamingAnalyzer());

        Assert.Empty(diagnostics);
    }
}