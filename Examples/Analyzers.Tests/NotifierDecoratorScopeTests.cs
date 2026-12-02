using DigiTFactory.Libraries.Analyzers.Domain;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class NotifierDecoratorScopeTests
{
    private const string NotifierPassThrough = @"
using System;
using DigiTFactory.Libraries.SeedWorks.Result;
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> SetPin();
}
public sealed class Notifier : IProbeAggregate, IObservable<AggregateResult<IProbe, ProbeModel>>
{
    private readonly IProbeAggregate _inner = null;
    public AggregateResult<IProbe, ProbeModel> SetPin() => Observe(_inner.SetPin());
    private AggregateResult<IProbe, ProbeModel> Observe(AggregateResult<IProbe, ProbeModel> result) => result;
    public IDisposable Subscribe(IObserver<AggregateResult<IProbe, ProbeModel>> observer) => null;
}";

    [Fact]
    public async Task NotifierPassThrough_IsNotAnAggregateOperationCreation()
    {
        var pipeline = await AnalyzerTestHost.RunAsync(NotifierPassThrough, new AggregateOperationAnalyzer());
        var creation = await AnalyzerTestHost.RunAsync(NotifierPassThrough, new AggregateResultCreationAnalyzer());

        Assert.Empty(pipeline);
        Assert.Empty(creation);
    }

    [Fact]
    public async Task Decorator_WhenItDirectlyCreatesResult_StillReportsQG023()
    {
        var source = @"
using System;
using DigiTFactory.Libraries.SeedWorks.Result;
public sealed class Notifier : IObservable<AggregateResult<IProbe, ProbeModel>>
{
    public AggregateResult<IProbe, ProbeModel> Create()
        => new AggregateResultSuccess<IProbe, ProbeModel>(null);
    public IDisposable Subscribe(IObserver<AggregateResult<IProbe, ProbeModel>> observer) => null;
}";
        var diagnostics = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());
        Assert.Equal("QG023", Assert.Single(diagnostics).Id);
    }

    [Fact]
    public async Task RealAggregate_WithLegacyResult_StillReportsQG017AndQG023()
    {
        var source = @"
using DigiTFactory.Libraries.SeedWorks.Result;
public interface IProbeAggregate
{
    AggregateResult<IProbe, ProbeModel> SetPin();
}
public sealed class Aggregate : IProbeAggregate
{
    public AggregateResult<IProbe, ProbeModel> SetPin()
        => new AggregateResultSuccess<IProbe, ProbeModel>(null);
}";
        var pipeline = await AnalyzerTestHost.RunAsync(source, new AggregateOperationAnalyzer());
        var creation = await AnalyzerTestHost.RunAsync(source, new AggregateResultCreationAnalyzer());

        Assert.Equal("QG017", Assert.Single(pipeline).Id);
        Assert.Equal("QG023", Assert.Single(creation).Id);
    }
}
