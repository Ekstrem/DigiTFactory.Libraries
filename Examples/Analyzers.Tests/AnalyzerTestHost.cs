using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

internal static class AnalyzerTestHost
{
    public const string Stubs = @"
namespace DigiTFactory.Libraries.SeedWorks.Result
{
    public enum DomainOperationResultEnum { Success, WithWarnings, Exception }
}
namespace DigiTFactory.Libraries.SeedWorks.Invariants
{
    public sealed class BusinessOperationData<TBC, TModel> { }
    public interface IBusinessOperationSpecification<TBC, TModel>
    {
        bool IsSatisfiedBy(BusinessOperationData<TBC, TModel> data);
        string Reason { get; }
        DigiTFactory.Libraries.SeedWorks.Result.DomainOperationResultEnum DomainResult { get; }
    }
    public interface IBusinessOperationValidator<TBC, TModel> : IBusinessOperationSpecification<TBC, TModel> { }
    public interface IBusinessOperationAssertion<TBC, TModel> : IBusinessOperationSpecification<TBC, TModel> { }
}
public interface IProbe { }
public sealed class ProbeModel { }
";

    public static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        string assemblyName = "Probe.Domain")
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { CSharpSyntaxTree.ParseText(Stubs), CSharpSyntaxTree.ParseText(source) },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString()).ToArray();
        Assert.True(errors.Length == 0, "Probe compilation errors: " + string.Join(" | ", errors));

        var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create(analyzer))
            .GetAnalyzerDiagnosticsAsync();
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
        return diagnostics;
    }
}
