using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace DigiTFactory.Libraries.SeedWorks.Invariants
{
    /// <summary>Неуспешная ValidateModel — всегда Exception с именем валидатора.</summary>
    internal sealed class FailedModelValidationSpecification<TBoundedContext> :
        IBusinessOperationSpecification<TBoundedContext, IAnemicModel<TBoundedContext>>
        where TBoundedContext : IBoundedContext
    {
        private readonly string _validatorName;

        public FailedModelValidationSpecification(string validatorName)
        {
            _validatorName = string.IsNullOrWhiteSpace(validatorName) ? "unknown" : validatorName;
        }

        public bool IsSatisfiedBy(BusinessOperationData<TBoundedContext, IAnemicModel<TBoundedContext>> obj) => false;

        public string Reason => "Model validation failed by " + _validatorName;

        public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    }
}
