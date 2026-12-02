using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Result
{
    /// <summary>Результат операции, из которого разрешено создать событие для публикации.</summary>
    public interface IPublishableAggregateResult<TBoundedContext, TModel>
        where TBoundedContext : IBoundedContext
        where TModel : IAnemicModel<TBoundedContext>
    {
        /// <summary>Событие успешного или warning-результата.</summary>
        IDomainEvent<TBoundedContext> Event { get; }
    }
}
