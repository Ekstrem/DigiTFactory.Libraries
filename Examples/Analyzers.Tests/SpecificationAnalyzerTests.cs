using DigiTFactory.Libraries.Analyzers.Domain;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class SpecificationAnalyzerTests
{
    private const string Usings = @"
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
";

    [Fact]
    public async Task PureSpecification_WhenExceptionAndWithoutDependencies_HasNoDiagnostic()
    {
        var source = Usings + @"
public sealed class SessionActiveAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""Session is not active"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        Assert.Empty(diagnostics);
        diagnostics = await AnalyzerTestHost.RunAsync(source, new SpecificationDomainResultAnalyzer());
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Validator_WhenWarnings_IsValidBusinessResult()
    {
        var source = Usings + @"
public sealed class SessionWarningValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => false;
    public string Reason => ""Session warning"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.WithWarnings;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new SpecificationDomainResultAnalyzer());
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Specification_WhenDomainResultSuccess_ReportsQG018WithHelpLink()
    {
        var source = Usings + @"
public sealed class InvalidResultValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => false;
    public string Reason => ""Invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Success;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new SpecificationDomainResultAnalyzer());
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG018", diagnostic.Id);
        Assert.Contains("01-domain.md#qg-018", diagnostic.GetMessage());
    }

    [Fact]
    public async Task Specification_WhenEntityFrameworkInjected_ReportsQG024()
    {
        var source = Usings + @"
namespace Microsoft.EntityFrameworkCore { public sealed class DbContext { } }
public sealed class InfrastructureAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    private readonly Microsoft.EntityFrameworkCore.DbContext _db;
    public InfrastructureAssertion(Microsoft.EntityFrameworkCore.DbContext db) => _db = db;
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""Invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG024", diagnostic.Id);
        Assert.Contains("EntityFrameworkCore", diagnostic.GetMessage());
        Assert.Contains("01-domain.md#qg-024", diagnostic.GetMessage());
    }

    [Fact]
    public async Task Specification_WhenFileSystemUsed_ReportsQG024()
    {
        var source = Usings + @"
public sealed class FileAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data)
        => System.IO.File.ReadAllText(""rules.txt"").Length > 0;
    public string Reason => ""Invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG024", diagnostic.Id);
        Assert.Contains("System.IO", diagnostic.GetMessage());
    }

    [Fact]
    public async Task Specification_WhenConstructorHasParameters_ReportsQG024()
    {
        var source = Usings + @"
public sealed class ConfiguredValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    public ConfiguredValidator(int limit) { }
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""Invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG024", diagnostic.Id);
        Assert.Contains("конструктор", diagnostic.GetMessage());
    }

    [Fact]
    public async Task InputAwareValidator_WhenConstructorUsesValueObject_HasNoDiagnostic()
    {
        var source = Usings + @"
public sealed class CurrentPinCandidate : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IValueObject
{
    public CurrentPinCandidate(string raw) { }
}
public sealed class CurrentPinMatchesValidator : IBusinessOperationValidator<IProbe, ProbeModel>
{
    private readonly CurrentPinCandidate _candidate;
    public CurrentPinMatchesValidator(CurrentPinCandidate candidate) => _candidate = candidate;
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""Current PIN is invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task InputAwareAssertion_WhenConstructorUsesValueObject_ReportsQG024()
    {
        var source = Usings + @"
public sealed class Candidate : DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IValueObject { }
public sealed class InputAwareAssertion : IBusinessOperationAssertion<IProbe, ProbeModel>
{
    private readonly Candidate _candidate;
    public InputAwareAssertion(Candidate candidate) => _candidate = candidate;
    public bool IsSatisfiedBy(BusinessOperationData<IProbe, ProbeModel> data) => true;
    public string Reason => ""Invalid"";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new PureSpecificationAnalyzer());
        Assert.Equal("QG024", Assert.Single(diagnostics).Id);
    }
}
