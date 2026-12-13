using DigiTFactory.Libraries.Analyzers.Master;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class ContextIdentityAnalyzerTests
{
    private const string Marker = @"
public interface IJournal : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext { }";

    private const string WrongMarker = @"
public interface IPrivacy : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext { }";

    [Fact]
    public async Task JournalContext_MatchingAssemblyAndPath_IsAllowed()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            Marker,
            new ContextIdentityAnalyzer(),
            "Journal.Domain",
            @"C:\repo\6-msa\BC-Journal\src\Journal.Domain\IJournal.cs");

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task WrongMarkerName_IsReported()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            WrongMarker,
            new ContextIdentityAnalyzer(),
            "Journal.Domain",
            @"C:\repo\6-msa\BC-Journal\src\Journal.Domain\IPrivacy.cs");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG619", diagnostic.Id);
        Assert.Contains("IPrivacy", diagnostic.GetMessage());
        Assert.Contains("Journal", diagnostic.GetMessage());
    }

    [Fact]
    public async Task PathBelongsToAnotherContext_IsReported()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            Marker,
            new ContextIdentityAnalyzer(),
            "Journal.Domain",
            @"C:\repo\6-msa\BC-Catalog\src\Journal.Domain\IJournal.cs");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG619", diagnostic.Id);
        Assert.Contains("Journal", diagnostic.GetMessage());
        Assert.Contains("Catalog", diagnostic.GetMessage());
    }

    [Fact]
    public async Task AssemblyOnly_MatchingName_IsAllowed()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            Marker,
            new ContextIdentityAnalyzer(),
            "Journal.Domain",
            string.Empty);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task NonMarkerInterface_IsIgnored()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            "public interface IUnrelated { }",
            new ContextIdentityAnalyzer(),
            "Journal.Domain",
            @"C:\repo\6-msa\BC-Catalog\src\Journal.Domain\IUnrelated.cs");

        Assert.Empty(diagnostics);
    }
}