using System;
using System.Collections.Generic;
using System.Linq;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Result
{
    /// <summary>
    /// Результат выполнения бизнес-операции в агрегате.
    /// </summary>
    public abstract class AggregateResult<TBoundedContext, TModel>
        where TModel : IAnemicModel<TBoundedContext>
        where TBoundedContext : IBoundedContext
    {
        private readonly BusinessOperationData<TBoundedContext, TModel> _businessOperationData;
        private readonly IBoundedContextDescription _boundedContext;

        protected AggregateResult(BusinessOperationData<TBoundedContext, TModel> businessOperationData)
        {
            _businessOperationData = businessOperationData;
            _boundedContext = BoundedContext<TBoundedContext>.GetInfo();
        }

        /// <summary>
        /// Событие предметной области.
        /// </summary>
        public IDomainEvent<TBoundedContext> Event 
        {
            get
            {
                if (Result == DomainOperationResultEnum.Exception)
                    throw new InvalidOperationException(
                        "An Exception result has no publishable event (QG-021/QG-112)");
                return new DomainEvent<TBoundedContext>(
                _businessOperationData.Aggregate.Id,
                _businessOperationData.Aggregate.Version,
                CommandToAggregate.Commit(
                    _businessOperationData.Model.CorrelationToken,
                    _businessOperationData.Model.CommandName,
                    _businessOperationData.Model.SubjectName,
                    _businessOperationData.Model.Version),
                ChangeValueObjects,
                _boundedContext,
                Result,
                Reason?.FirstOrDefault() ?? string.Empty);
            }
        }

        /// <summary>
        /// Данные бизнес операции.
        /// </summary>
        public BusinessOperationData<TBoundedContext, TModel> BusinessOperationData => _businessOperationData;

        /// <summary>
        /// Изменившиеся объект значения.
        /// </summary>
        public virtual IDictionary<string, IValueObject> ChangeValueObjects => _businessOperationData.GetValueObjects();
        
        /// <summary>
        /// Результат выполнения операции.
        /// </summary>
        public abstract DomainOperationResultEnum Result {get;}
        
        /// <summary>
        /// Причина в случае неуспеха выполнения операции.
        /// </summary>
        public abstract IEnumerable<string> Reason { get; }
    }
}
