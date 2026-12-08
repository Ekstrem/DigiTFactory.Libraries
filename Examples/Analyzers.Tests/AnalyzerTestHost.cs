using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

internal static class AnalyzerTestHost
{
    public const string Stubs = @"
namespace DigiTFactory.Libraries.SeedWorks.Definition
{
    public interface IBoundedContext { }
}
namespace DigiTFactory.Libraries.SeedWorks.Events
{
    public interface IDomainEvent<TBC> where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext { }
    public class DomainEvent<TBC> : IDomainEvent<TBC> where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
    {
        public DomainEvent(params object[] args) { }
    }
    public interface IEventBusProducer
    {
        void Publish<TBC>(IDomainEvent<TBC> domainEvent) where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext;
        System.Threading.Tasks.Task PublishAsync<TBC>(IDomainEvent<TBC> domainEvent) where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext;
    }
}
namespace DigiTFactory.Libraries.SeedWorks.TacticalPatterns
{
    public interface IValueObject { }
    public interface IAnemicModel<TBC> where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext { }
    public static class AggregateOperation<TBC> where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
    {
        public static CommandValidationBuilder<TBC, TModel> Commit<TModel>(TModel aggregate, TModel model)
            where TModel : IAnemicModel<TBC>
            => new CommandValidationBuilder<TBC, TModel>(new DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel>());
    }
    public sealed class CommandValidationBuilder<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : IAnemicModel<TBC>
    {
        private readonly DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> _data;
        public CommandValidationBuilder(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data) => _data = data;
        public CommandValidationBuilder<TBC, TModel> ValidateCommand<TValidator>()
            where TValidator : DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationValidator<TBC, TModel>, new() => this;
        public CommandValidationBuilder<TBC, TModel> ValidateCommand<TValidator>(TValidator validator)
            where TValidator : DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationValidator<TBC, TModel> => this;
        public StateValidationBuilder<TBC, TModel> WithoutCommandValidation() => new StateValidationBuilder<TBC, TModel>(_data);
        public StateValidationBuilder<TBC, TModel> ValidateState<TAssertion>()
            where TAssertion : DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationAssertion<TBC, TModel>, new()
            => new StateValidationBuilder<TBC, TModel>(_data);
        public DigiTFactory.Libraries.SeedWorks.Result.AggregateResult<TBC, TModel> WithoutStateAssertions()
            => new DigiTFactory.Libraries.SeedWorks.Result.AggregateResultSuccess<TBC, TModel>(_data);
        public DigiTFactory.Libraries.SeedWorks.Result.AggregateResult<TBC, TModel> WithoutValidation()
            => new DigiTFactory.Libraries.SeedWorks.Result.AggregateResultSuccess<TBC, TModel>(_data);
    }
    public sealed class StateValidationBuilder<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : IAnemicModel<TBC>
    {
        private readonly DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> _data;
        public StateValidationBuilder(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data) => _data = data;
        public StateValidationBuilder<TBC, TModel> ValidateState<TAssertion>()
            where TAssertion : DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationAssertion<TBC, TModel>, new() => this;
        public DigiTFactory.Libraries.SeedWorks.Result.AggregateResult<TBC, TModel> ToAggregateResult()
            => new DigiTFactory.Libraries.SeedWorks.Result.AggregateResultSuccess<TBC, TModel>(_data);
        public DigiTFactory.Libraries.SeedWorks.Result.AggregateResult<TBC, TModel> WithoutStateAssertions()
            => new DigiTFactory.Libraries.SeedWorks.Result.AggregateResultSuccess<TBC, TModel>(_data);
    }
}
namespace DigiTFactory.Libraries.SeedWorks.Result
{
    public enum DomainOperationResultEnum { Success, WithWarnings, Exception }
    public interface IPublishableAggregateResult<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<TBC>
    {
        DigiTFactory.Libraries.SeedWorks.Events.IDomainEvent<TBC> Event { get; }
    }
    public abstract class AggregateResult<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<TBC>
    {
        protected AggregateResult(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data) { }
        public virtual DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> BusinessOperationData => null;
        public virtual DigiTFactory.Libraries.SeedWorks.Events.IDomainEvent<TBC> Event => null;
        public virtual DomainOperationResultEnum Result => DomainOperationResultEnum.Success;
        public virtual System.Collections.Generic.IEnumerable<string> Reason => new string[0];
    }
    public sealed class AggregateResultSuccess<TBC, TModel> : AggregateResult<TBC, TModel>, IPublishableAggregateResult<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<TBC>
    {
        public AggregateResultSuccess(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data) : base(data) { }
    }
    public class AggregateResultException<TBC, TModel> : AggregateResult<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<TBC>
    {
        public AggregateResultException(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data,
            params DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationSpecification<TBC, TModel>[] specifications) : base(data) { }
    }
    public class AggregateResultWithWarnings<TBC, TModel> : AggregateResult<TBC, TModel>, IPublishableAggregateResult<TBC, TModel>
        where TBC : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext
        where TModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<TBC>
    {
        public AggregateResultWithWarnings(DigiTFactory.Libraries.SeedWorks.Invariants.BusinessOperationData<TBC, TModel> data,
            params DigiTFactory.Libraries.SeedWorks.Invariants.IBusinessOperationSpecification<TBC, TModel>[] specifications) : base(data) { }
    }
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
public interface IProbe : DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext { }
public sealed class ProbeModel : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModel<IProbe> { }
";

    private static readonly Lazy<MetadataReference> StubReference = new(CreateStubReference);

    public static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        string assemblyName = "Probe.Domain",
        string filePath = "")
    {
        var references = TrustedPlatformReferences().Append(StubReference.Value);
        if (analyzer is DigiTFactory.Libraries.Analyzers.Api.CommandQueryControllerNamingAnalyzer)
        {
            // Консольный test host не включает ASP.NET Core shared framework в TPA;
            // для QG-410 нужны реальные ControllerBase/ApiControllerAttribute.
            var mvcCore = typeof(object).Assembly.Location
                .Replace("Microsoft.NETCore.App", "Microsoft.AspNetCore.App")
                .Replace("System.Private.CoreLib.dll", "Microsoft.AspNetCore.Mvc.Core.dll");
            references = references.Append(MetadataReference.CreateFromFile(mvcCore));
        }
        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { CSharpSyntaxTree.ParseText(source, path: filePath) },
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

    private static IEnumerable<MetadataReference> TrustedPlatformReferences()
        => ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));

    private static MetadataReference CreateStubReference()
    {
        var compilation = CSharpCompilation.Create(
            "DigiTFactory.Libraries.SeedWorks.AnalyzerStubs",
            new[] { CSharpSyntaxTree.ParseText(Stubs) },
            TrustedPlatformReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        Assert.True(emit.Success, "Stub compilation errors: " + string.Join(" | ",
            emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return MetadataReference.CreateFromImage(image.ToArray());
    }
}
