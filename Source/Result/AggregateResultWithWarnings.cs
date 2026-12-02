using System;
using System.Collections.Generic;
using System.Linq;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Operations;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Result
{
    /// <summary>
    /// Результат выполнения операции.
    /// Операция выполнена, но есть предупреждения.
    /// </summary>
    public class AggregateResultWithWarnings<TBoundedContext, TModel> :
        AggregateResult<TBoundedContext, TModel>,
        IPublishableAggregateResult<TBoundedContext, TModel>
        where TModel : IAnemicModel<TBoundedContext>
        where TBoundedContext : IBoundedContext
    {
        private readonly BusinessOperationValidator<TBoundedContext, TModel> _assertions = null!;
        private readonly IReadOnlyList<string> _reasons = null!;

        public AggregateResultWithWarnings(
            BusinessOperationData<TBoundedContext, TModel> businessOperationData,
            params IBusinessOperationSpecification<TBoundedContext, TModel>[] specifications)
            : base(businessOperationData)
        {
            if (specifications == null || specifications.Length == 0)
                throw new ArgumentException(
                    "AggregateResultWithWarnings requires at least one failed specification with a reason (QG-018)",
                    nameof(specifications));
            _assertions = new BusinessOperationValidator<TBoundedContext, TModel>(businessOperationData, specifications);
        }

        internal AggregateResultWithWarnings(
            BusinessOperationData<TBoundedContext, TModel> businessOperationData,
            IReadOnlyList<string> reasons)
            : base(businessOperationData)
        {
            _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));
        }

        public sealed override DomainOperationResultEnum Result
            => _assertions == null
                ? DomainOperationResultEnum.WithWarnings
                : _assertions.Result
                    ? DomainOperationResultEnum.Success
                    : DomainOperationResultEnum.WithWarnings;

        public sealed override IEnumerable<string> Reason
            => _reasons ?? _assertions!
                .GetFailedValidatorsReasons()
                .Where(f => f.Value == DomainOperationResultEnum.WithWarnings)
                .Select(m => m.Key);
    }
}
