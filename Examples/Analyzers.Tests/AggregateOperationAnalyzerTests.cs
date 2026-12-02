using DigiTFactory.Libraries.Analyzers.Domain;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class AggregateOperationAnalyzerTests
{
    private const string Usings = @"
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
";

    private const string Specifications = @"
public sealed class FirstCommandValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""first"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
public sealed class SecondCommandValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""second"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
public sealed class FirstStateAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""first state"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
public sealed class SecondStateAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""second state"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
public sealed class DualSpecification : IBusinessOperationValidator<IProbe, ProbeModel>, IBusinessOperationAssertion<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""dual"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
";

    [Theory]
    [InlineData(".ValidateCommand<FirstCommandValidator>().ValidateState<FirstStateAssertion>().ToAggregateResult()")]
    [InlineData(".WithoutCommandValidation().ValidateState<FirstStateAssertion>().ToAggregateResult()")]
    [InlineData(".ValidateCommand<FirstCommandValidator>().WithoutStateAssertions()")]
    [InlineData(".WithoutValidation()")]
    public async Task QG017_WhenCanonicalChain_HasNoDiagnostic(string chain)
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(chain),
            new AggregateOperationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData(".ValidateState<FirstStateAssertion>().ToAggregateResult()", "command-стадия")]
    [InlineData(".WithoutStateAssertions()", "command-стадия")]
    [InlineData(".WithoutCommandValidation().ToAggregateResult()", "state-стадия")]
    [InlineData(".ValidateCommand<FirstCommandValidator>().WithoutValidation()", "WithoutValidation")]
    public async Task QG017_WhenStageGrammarIsInvalid_ReportsSpecificError(string chain, string reason)
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(chain),
            new AggregateOperationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG017", diagnostic.Id);
        Assert.Contains(reason, diagnostic.GetMessage());
        Assert.Contains("01-domain.md#qg-017", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG017_WhenInputAwareValidatorIsInstance_HasNoDiagnostic()
    {
        var source = Usings + Specifications + @"
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> Handle();
}
public sealed class ProbeAggregate : IProbeAggregate
{
    private static readonly ProbeModel Old = new ProbeModel();
    private static readonly ProbeModel Next = new ProbeModel();
    public AggregateResult<IProbe, ProbeModel> Handle()
        => AggregateOperation<IProbe>.Commit(Old, Next)
            .ValidateCommand(new FirstCommandValidator())
            .WithoutStateAssertions();
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateOperationAnalyzer());
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG017_WhenTerminalIsHiddenBehindHelper_ReportsDiagnostic()
    {
        var source = Usings + Specifications + @"
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> Handle();
}
public sealed class ProbeAggregate : IProbeAggregate
{
    private static readonly ProbeModel Old = new ProbeModel();
    private static readonly ProbeModel Next = new ProbeModel();
    private AggregateResult<IProbe, ProbeModel> Finish(StateValidationBuilder<IProbe, ProbeModel> operation) => null;
    public AggregateResult<IProbe, ProbeModel> Handle()
        => Finish(AggregateOperation<IProbe>.Commit(Old, Next)
            .ValidateCommand<FirstCommandValidator>()
            .ValidateState<FirstStateAssertion>());
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateOperationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG017", diagnostic.Id);
        Assert.Contains("helper", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG017_WhenCommitIsMissing_ReportsDiagnostic()
    {
        var source = Usings + @"
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> Handle(BusinessOperationData<IProbe, ProbeModel> data);
}
public sealed class ProbeAggregate : IProbeAggregate
{
    public AggregateResult<IProbe, ProbeModel> Handle(BusinessOperationData<IProbe, ProbeModel> data)
        => new AggregateResultSuccess<IProbe, ProbeModel>(data);
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateOperationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG017", diagnostic.Id);
        Assert.Contains("Commit", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG017_WhenSameNamedBuilderIsNotSeedWorks_ReportsDiagnostic()
    {
        var source = Usings + @"
namespace Fake
{
    public static class AggregateOperation<TBC>
    {
        public static FakeBuilder Commit<TModel>(TModel oldModel, TModel newModel) => new FakeBuilder();
    }
}
public sealed class FakeBuilder
{
    public AggregateResult<IProbe, ProbeModel> WithoutValidation() => null;
}
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> Handle();
}
public sealed class ProbeAggregate : IProbeAggregate
{
    private static readonly ProbeModel Old = new ProbeModel();
    private static readonly ProbeModel Next = new ProbeModel();
    public AggregateResult<IProbe, ProbeModel> Handle()
        => Fake.AggregateOperation<IProbe>.Commit(Old, Next).WithoutValidation();
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateOperationAnalyzer());

        Assert.Single(diagnostics);
    }

    [Theory]
    [InlineData(".ValidateCommand<FirstCommandValidator>().ValidateState<FirstStateAssertion>().ToAggregateResult()")]
    [InlineData(".WithoutCommandValidation().ValidateState<FirstStateAssertion>().ToAggregateResult()")]
    [InlineData(".ValidateCommand<FirstCommandValidator>().WithoutStateAssertions()")]
    [InlineData(".WithoutValidation()")]
    public async Task QG023_WhenCanonicalBuilderCreatesResult_HasNoDiagnostic(string chain)
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(chain),
            new AggregateResultCreationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("AggregateResultSuccess")]
    [InlineData("AggregateResultException")]
    [InlineData("AggregateResultWithWarnings")]
    public async Task QG023_WhenLegacyFactoryUsesDirectConstructor_ReportsDiagnostic(string resultType)
    {
        var source = Usings + @"
public static class LegacyResultFactory
{
    public static AggregateResult<IProbe, ProbeModel> Create(BusinessOperationData<IProbe, ProbeModel> data)
        => new " + resultType + @"<IProbe, ProbeModel>(data);
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG023", diagnostic.Id);
        Assert.Contains(resultType, diagnostic.GetMessage());
        Assert.Contains("01-domain.md#qg-023", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG023_WhenDomainDeclaresResultSubclass_ReportsDiagnostic()
    {
        var source = Usings + @"
public sealed class CustomAggregateResult : AggregateResult<IProbe, ProbeModel>
{
    public CustomAggregateResult(BusinessOperationData<IProbe, ProbeModel> data) : base(data) { }
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG023", diagnostic.Id);
        Assert.Contains("CustomAggregateResult", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG023_WhenHelperReturnsExistingResultWithoutBuilder_ReportsDiagnostic()
    {
        var source = Usings + @"
public static class ResultHelper
{
    public static AggregateResult<IProbe, ProbeModel> FromExisting(AggregateResult<IProbe, ProbeModel> result)
        => result;
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG023", diagnostic.Id);
        Assert.Contains("FromExisting", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG023_WhenSameNamedClassIsNotSeedWorksResult_HasNoDiagnostic()
    {
        var source = @"
namespace Legacy
{
    public sealed class AggregateResultSuccess<TBC, TModel>
    {
        public AggregateResultSuccess(object data) { }
    }
}
public static class UnrelatedFactory
{
    public static Legacy.AggregateResultSuccess<IProbe, ProbeModel> Create(object data)
        => new Legacy.AggregateResultSuccess<IProbe, ProbeModel>(data);
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG025_WhenCommandSpecificationIsRepeated_ReportsMatrix()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(".ValidateCommand<FirstCommandValidator>().ValidateCommand<FirstCommandValidator>().WithoutStateAssertions()"),
            new AggregateOperationSpecificationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG025", diagnostic.Id);
        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("command", diagnostic.GetMessage());
        Assert.Contains("CommandSpecs = [FirstCommandValidator, FirstCommandValidator]", diagnostic.GetMessage());
        Assert.Contains("Operation = ProbeAggregate.Handle", diagnostic.GetMessage());
        Assert.Contains("WithoutStateAssertions", diagnostic.GetMessage());
        Assert.Contains("01-domain.md#qg-025", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG025_WhenStateSpecificationIsRepeated_ReportsMatrix()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(".WithoutCommandValidation().ValidateState<FirstStateAssertion>().ValidateState<FirstStateAssertion>().ToAggregateResult()"),
            new AggregateOperationSpecificationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG025", diagnostic.Id);
        Assert.Contains("state", diagnostic.GetMessage());
        Assert.Contains("StateSpecs = [FirstStateAssertion, FirstStateAssertion]", diagnostic.GetMessage());
        Assert.Contains("WithoutCommandValidation", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG025_MatrixIncludesWithoutValidation_WhenAnotherViolationIsPresent()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(".ValidateCommand<FirstCommandValidator>().ValidateCommand<FirstCommandValidator>().WithoutValidation()"),
            new AggregateOperationSpecificationAnalyzer());

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("WithoutValidation", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG025_WhenSpecificationsAreDistinct_HasNoDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(".ValidateCommand<FirstCommandValidator>().ValidateCommand<SecondCommandValidator>().ValidateState<FirstStateAssertion>().ValidateState<SecondStateAssertion>().ToAggregateResult()"),
            new AggregateOperationSpecificationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG025_WhenSameSpecificationIsInDifferentStages_HasNoDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(".ValidateCommand<DualSpecification>().ValidateState<DualSpecification>().ToAggregateResult()"),
            new AggregateOperationSpecificationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData(".WithoutCommandValidation().WithoutStateAssertions()")]
    [InlineData(".WithoutCommandValidation().ValidateState<FirstStateAssertion>().ToAggregateResult()")]
    [InlineData(".ValidateCommand<FirstCommandValidator>().WithoutStateAssertions()")]
    [InlineData(".WithoutValidation()")]
    public async Task QG025_WhenExplicitWithoutStages_HasNoDiagnostic(string chain)
    {
        var diagnostics = await AnalyzerTestHost.RunAsync(
            OperationSource(chain),
            new AggregateOperationSpecificationAnalyzer());

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG025_WhenSpecificationLooksUnused_DoesNotSpeculateWarning()
    {
        var source = Usings + @"
public sealed class PotentiallyUnusedValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""unused"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";

        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateOperationSpecificationAnalyzer());

        Assert.Empty(diagnostics);
    }

    private static string OperationSource(string chain)
        => Usings + Specifications + @"
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> Handle();
}
public sealed class ProbeAggregate : IProbeAggregate
{
    private static readonly ProbeModel Old = new ProbeModel();
    private static readonly ProbeModel Next = new ProbeModel();
    public AggregateResult<IProbe, ProbeModel> Handle()
        => AggregateOperation<IProbe>.Commit(Old, Next)" + chain + @";
}";
}
