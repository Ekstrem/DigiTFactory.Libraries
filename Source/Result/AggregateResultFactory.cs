using System;
using System.Collections.Generic;
using System.Linq;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Result
{
    /// <summary>Единое вычисление результата: стадия проверки не определяет бизнес-результат.</summary>
    internal static class AggregateResultFactory
    {
        public static AggregateResult<TBoundedContext, TModel> Create<TBoundedContext, TModel>(
            BusinessOperationData<TBoundedContext, TModel> data,
            IEnumerable<IBusinessOperationValidator<TBoundedContext, TModel>> validators,
            IEnumerable<IBusinessOperationAssertion<TBoundedContext, TModel>> assertions)
            where TBoundedContext : IBoundedContext
            where TModel : IAnemicModel<TBoundedContext>
        {
            var failures = new List<IBusinessOperationSpecification<TBoundedContext, TModel>>();
            var blockingCommand = false;

            foreach (var validator in validators)
            {
                if (validator.IsSatisfiedBy(data))
                    continue;
                EnsureBusinessResult(validator);
                failures.Add(validator);
                blockingCommand |= validator.DomainResult == DomainOperationResultEnum.Exception;
            }

            if (!blockingCommand)
            {
                foreach (var assertion in assertions)
                {
                    if (assertion.IsSatisfiedBy(data))
                        continue;
                    EnsureBusinessResult(assertion);
                    failures.Add(assertion);
                }
            }

            var exceptions = failures.Where(f => f.DomainResult == DomainOperationResultEnum.Exception).ToArray();
            if (exceptions.Length > 0)
                return new AggregateResultException<TBoundedContext, TModel>(
                    data, exceptions.Select(f => f.Reason).ToArray());
            if (failures.Count > 0)
                return new AggregateResultWithWarnings<TBoundedContext, TModel>(
                    data, failures.Select(f => f.Reason).ToArray());
            return new AggregateResultSuccess<TBoundedContext, TModel>(data);
        }

        private static void EnsureBusinessResult<TBoundedContext, TModel>(
            IBusinessOperationSpecification<TBoundedContext, TModel> specification)
            where TBoundedContext : IBoundedContext
            where TModel : IAnemicModel<TBoundedContext>
        {
            if (specification.DomainResult == DomainOperationResultEnum.Success)
                throw new InvalidOperationException(
                    $"Failed specification {specification.GetType().Name} declares Success; use Exception or WithWarnings (QG-018)");
        }
    }
}
