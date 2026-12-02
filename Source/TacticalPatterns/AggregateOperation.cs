using System;
using System.Collections.Generic;
using System.Linq;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;

namespace DigiTFactory.Libraries.SeedWorks.TacticalPatterns
{
    /// <summary>Типизированная точка построения результата бизнес-операции.</summary>
    public static class AggregateOperation<TBoundedContext>
        where TBoundedContext : IBoundedContext
    {
        /// <summary>Начинает переход от исходной модели агрегата к новому кандидату.</summary>
        public static CommandValidationBuilder<TBoundedContext, TModel> Commit<TModel>(
            TModel aggregate, TModel model)
            where TModel : IAnemicModel<TBoundedContext>
        {
            if (aggregate is null) throw new ArgumentNullException(nameof(aggregate));
            if (model is null) throw new ArgumentNullException(nameof(model));
            var data = BusinessOperationData<TBoundedContext, TModel>
                .Commit<TBoundedContext, TModel>(aggregate, model);
            return new CommandValidationBuilder<TBoundedContext, TModel>(data);
        }
    }

    /// <summary>Стадия проверки возможности выполнения команды.</summary>
    public sealed class CommandValidationBuilder<TBoundedContext, TModel>
        where TBoundedContext : IBoundedContext
        where TModel : IAnemicModel<TBoundedContext>
    {
        private readonly BusinessOperationData<TBoundedContext, TModel> _data;
        private readonly IReadOnlyList<IBusinessOperationValidator<TBoundedContext, TModel>> _validators;

        internal CommandValidationBuilder(BusinessOperationData<TBoundedContext, TModel> data)
            : this(data, Array.Empty<IBusinessOperationValidator<TBoundedContext, TModel>>()) { }

        private CommandValidationBuilder(
            BusinessOperationData<TBoundedContext, TModel> data,
            IReadOnlyList<IBusinessOperationValidator<TBoundedContext, TModel>> validators)
        {
            _data = data;
            _validators = validators;
        }

        /// <summary>Добавляет чистый stateless validator; вычисление выполняет ToAggregateResult.</summary>
        public CommandValidationBuilder<TBoundedContext, TModel> ValidateCommand<TValidator>()
            where TValidator : IBusinessOperationValidator<TBoundedContext, TModel>, new()
            => new CommandValidationBuilder<TBoundedContext, TModel>(
                _data, _validators.Concat(new IBusinessOperationValidator<TBoundedContext, TModel>[] { new TValidator() }).ToArray());

        /// <summary>Добавляет input-aware validator с неизменяемым IValueObject-входом команды.</summary>
        public CommandValidationBuilder<TBoundedContext, TModel> ValidateCommand<TValidator>(TValidator validator)
            where TValidator : IBusinessOperationValidator<TBoundedContext, TModel>
        {
            if (validator is null) throw new ArgumentNullException(nameof(validator));
            return new CommandValidationBuilder<TBoundedContext, TModel>(
                _data, _validators.Concat(new IBusinessOperationValidator<TBoundedContext, TModel>[] { validator }).ToArray());
        }

        /// <summary>Явно отмечает отсутствие command validators и открывает state-стадию.</summary>
        public StateValidationBuilder<TBoundedContext, TModel> WithoutCommandValidation()
        {
            if (_validators.Count != 0)
                throw new InvalidOperationException("Validators are already registered; WithoutCommandValidation is only valid before them");
            return new StateValidationBuilder<TBoundedContext, TModel>(_data, _validators, Array.Empty<IBusinessOperationAssertion<TBoundedContext, TModel>>());
        }

        /// <summary>Завершает command-стадию и добавляет утверждение о результате.</summary>
        public StateValidationBuilder<TBoundedContext, TModel> ValidateState<TAssertion>()
            where TAssertion : IBusinessOperationAssertion<TBoundedContext, TModel>, new()
        {
            if (_validators.Count == 0)
                throw new InvalidOperationException("Register a command validator or call WithoutCommandValidation first");
            return new StateValidationBuilder<TBoundedContext, TModel>(
                _data, _validators, new IBusinessOperationAssertion<TBoundedContext, TModel>[] { new TAssertion() });
        }

        /// <summary>Завершает операцию без отдельных утверждений о новом состоянии.</summary>
        public AggregateResult<TBoundedContext, TModel> WithoutStateAssertions()
        {
            if (_validators.Count == 0)
                throw new InvalidOperationException("Use WithoutCommandValidation first, or WithoutValidation when no rules exist");
            return AggregateResultFactory.Create(
                _data, _validators, Array.Empty<IBusinessOperationAssertion<TBoundedContext, TModel>>());
        }

        /// <summary>Явный Success операции, для которой не существует правил.</summary>
        public AggregateResult<TBoundedContext, TModel> WithoutValidation()
        {
            if (_validators.Count != 0)
                throw new InvalidOperationException("WithoutValidation cannot discard registered validators");
            return new AggregateResultSuccess<TBoundedContext, TModel>(_data);
        }
    }

    /// <summary>Стадия проверки результата и перехода состояния.</summary>
    public sealed class StateValidationBuilder<TBoundedContext, TModel>
        where TBoundedContext : IBoundedContext
        where TModel : IAnemicModel<TBoundedContext>
    {
        private readonly BusinessOperationData<TBoundedContext, TModel> _data;
        private readonly IReadOnlyList<IBusinessOperationValidator<TBoundedContext, TModel>> _validators;
        private readonly IReadOnlyList<IBusinessOperationAssertion<TBoundedContext, TModel>> _assertions;

        internal StateValidationBuilder(
            BusinessOperationData<TBoundedContext, TModel> data,
            IReadOnlyList<IBusinessOperationValidator<TBoundedContext, TModel>> validators,
            IReadOnlyList<IBusinessOperationAssertion<TBoundedContext, TModel>> assertions)
        {
            _data = data;
            _validators = validators;
            _assertions = assertions;
        }

        /// <summary>Добавляет чистое stateless-утверждение о результате.</summary>
        public StateValidationBuilder<TBoundedContext, TModel> ValidateState<TAssertion>()
            where TAssertion : IBusinessOperationAssertion<TBoundedContext, TModel>, new()
            => new StateValidationBuilder<TBoundedContext, TModel>(
                _data, _validators,
                _assertions.Concat(new IBusinessOperationAssertion<TBoundedContext, TModel>[] { new TAssertion() }).ToArray());

        /// <summary>Однократно вычисляет спецификации и создаёт доменный результат.</summary>
        public AggregateResult<TBoundedContext, TModel> ToAggregateResult()
        {
            if (_assertions.Count == 0)
                throw new InvalidOperationException("No state assertions are registered; use WithoutStateAssertions explicitly");
            return AggregateResultFactory.Create(_data, _validators, _assertions);
        }

        /// <summary>Завершает операцию после явного WithoutCommandValidation без state assertions.</summary>
        public AggregateResult<TBoundedContext, TModel> WithoutStateAssertions()
        {
            if (_assertions.Count != 0)
                throw new InvalidOperationException("WithoutStateAssertions cannot discard registered assertions");
            return AggregateResultFactory.Create(_data, _validators, _assertions);
        }
    }
}
