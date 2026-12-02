using System;
using System.Linq;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Result
{
    public static class Extension
    {
        public static AggregateResult<TBoundedContext, TModel> ValidateCommand<TBoundedContext, TModel>(
            this BusinessOperationData<TBoundedContext, TModel> businessOperationData,
            params IBusinessOperationSpecification<TBoundedContext, TModel>[] specifications)
            where TModel : IAnemicModel<TBoundedContext>
            where TBoundedContext : IBoundedContext
        {
            if (specifications == null || specifications.Length == 0)
                throw new ArgumentException(
                    "ValidateCommand without specifications is obsolete; use AggregateOperation with explicit WithoutValidation (QG-017/QG-018)",
                    nameof(specifications));

            var validators = specifications
                .OfType<IBusinessOperationValidator<TBoundedContext, TModel>>().ToArray();
            var assertions = specifications
                .OfType<IBusinessOperationAssertion<TBoundedContext, TModel>>().ToArray();
            if (validators.Length + assertions.Length != specifications.Length)
                throw new ArgumentException(
                    "Every specification must be a command validator or a state assertion",
                    nameof(specifications));

            return AggregateResultFactory.Create(businessOperationData, validators, assertions);
        }
    }
}
