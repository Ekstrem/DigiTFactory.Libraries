using DigiTFactory.Libraries.Analyzers.DomainServices;
using Xunit;

namespace DigiTFactory.Libraries.Analyzers.Tests;

public sealed class PublishableAggregateResultAnalyzerTests
{
    private const string Usings = @"
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
";

    [Theory]
    [InlineData("IPublishableAggregateResult<IProbe, ProbeModel>")]
    [InlineData("AggregateResultSuccess<IProbe, ProbeModel>")]
    [InlineData("AggregateResultWithWarnings<IProbe, ProbeModel>")]
    public async Task QG112_WhenStaticTypeIsPublishable_HasNoDiagnostic(string resultType)
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, " + resultType + @" result)
        => bus.Publish(result.Event);");

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenBaseResultIsMatchedToPublishable_HasNoDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {
        if (result is IPublishableAggregateResult<IProbe, ProbeModel> publishable)
            bus.Publish(publishable.Event);
    }");

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("AggregateResult<IProbe, ProbeModel>")]
    [InlineData("AggregateResultException<IProbe, ProbeModel>")]
    public async Task QG112_WhenNonPublishableResultEventIsPublished_ReportsDiagnostic(string resultType)
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, " + resultType + @" result)
        => bus.Publish(result.Event);");

        var diagnostics = await RunAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG112", diagnostic.Id);
        Assert.Contains("02-domainservices.md#qg-112", diagnostic.GetMessage());
    }

    [Fact]
    public async Task QG112_WhenBaseResultEventFlowsThroughLocal_ReportsDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {
        IDomainEvent<IProbe> domainEvent = result.Event;
        bus.Publish(domainEvent);
    }");

        var diagnostics = await RunAsync(source);

        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenPublishAsyncUsesBaseResultEvent_ReportsDiagnostic()
    {
        var source = PublisherSource(@"
    public System.Threading.Tasks.Task Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
        => bus.PublishAsync(result.Event);");

        var diagnostics = await RunAsync(source);

        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenExplicitCastBypassesPublishableContract_ReportsDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
        => bus.Publish(((IPublishableAggregateResult<IProbe, ProbeModel>)result).Event);");

        var diagnostics = await RunAsync(source);

        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenCastFlowsThroughLocal_ReportsDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {
        var publishable = (IPublishableAggregateResult<IProbe, ProbeModel>)result;
        bus.Publish(publishable.Event);
    }");

        var diagnostics = await RunAsync(source);

        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenAsCastIsUsedInsteadOfPattern_ReportsDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {
        var publishable = result as IPublishableAggregateResult<IProbe, ProbeModel>;
        bus.Publish(publishable.Event);
    }");

        var diagnostics = await RunAsync(source);

        Assert.Single(diagnostics);
    }

    [Theory]
    [InlineData("typeof(AggregateResult<IProbe, ProbeModel>).GetProperty(\"Event\")")]
    [InlineData("result.GetType().GetProperty(\"Event\")")]
    public async Task QG112_WhenReflectionReadsBaseResultEvent_ReportsDiagnostic(string propertyExpression)
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {
        var property = " + propertyExpression + @";
        bus.Publish((IDomainEvent<IProbe>)property.GetValue(result));
    }");

        var diagnostics = await RunAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG112", diagnostic.Id);
        Assert.Contains("reflection", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QG112_WhenManualDomainEventUsesAggregateResult_ReportsDiagnostic(bool throughLocal)
    {
        var publication = throughLocal
            ? @"
        var domainEvent = new DomainEvent<IProbe>(result.BusinessOperationData);
        bus.Publish(domainEvent);"
            : @"
        bus.Publish(new DomainEvent<IProbe>(result.BusinessOperationData));";
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus, AggregateResult<IProbe, ProbeModel> result)
    {" + publication + @"
    }");

        var diagnostics = await RunAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("QG112", diagnostic.Id);
    }

    [Fact]
    public async Task QG112_WhenManualDomainEventIsUnrelatedToAggregateResult_HasNoDiagnostic()
    {
        var source = PublisherSource(@"
    public void Publish(IEventBusProducer bus)
        => bus.Publish(new DomainEvent<IProbe>(""unrelated""));");

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task QG112_WhenPublishMethodDoesNotBelongToEventBusProducer_HasNoDiagnostic()
    {
        var source = Usings + @"
public sealed class LookalikeBus
{
    public void Publish<TBC>(IDomainEvent<TBC> domainEvent) where TBC : IBoundedContext { }
}
public sealed class ProbePublisher
{
    public void Publish(LookalikeBus bus, AggregateResult<IProbe, ProbeModel> result)
        => bus.Publish(result.Event);
}";

        var diagnostics = await RunAsync(source);

        Assert.Empty(diagnostics);
    }

    private static Task<System.Collections.Immutable.ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>> RunAsync(string source)
        => AnalyzerTestHost.RunAsync(source, new PublishableAggregateResultAnalyzer(), "Probe.DomainServices");

    private static string PublisherSource(string member)
        => Usings + @"
public sealed class ProbePublisher
{" + member + @"
}";
}
