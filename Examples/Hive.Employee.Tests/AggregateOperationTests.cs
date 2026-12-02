using System;
using System.Collections.Generic;
using DigiTFactory.Libraries.SeedWorks.Characteristics;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Xunit;

namespace DigiTFactory.Libraries.Employee.Tests
{
    public sealed class AggregateOperationTests
    {
        private static int _stateCalls;
        private static int _commandCalls;

        [Fact]
        public void AggregateOperation_WhenCommandWarningAndStateValid_ShouldReturnPublishableWarnings()
        {
            var (old, next) = Pair();
            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand<CommandWarningValidator>()
                .ValidateState<ValidStateAssertion>()
                .ToAggregateResult();

            Assert.Equal(DomainOperationResultEnum.WithWarnings, result.Result);
            Assert.Contains("command warning", result.Reason);
            Assert.IsAssignableFrom<IPublishableAggregateResult<IEmployee, Employee>>(result);
        }

        [Fact]
        public void AggregateOperation_WhenCommandBlocked_ShouldSkipStateAndForbidEvent()
        {
            var (old, next) = Pair();
            _stateCalls = 0;
            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand<BlockingCommandValidator>()
                .ValidateState<CountingStateAssertion>()
                .ToAggregateResult();

            Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
            Assert.Equal(0, _stateCalls);
            Assert.Contains("command blocked", result.Reason);
            Assert.False(result is IPublishableAggregateResult<IEmployee, Employee>);
            Assert.Throws<InvalidOperationException>(() => result.Event);
        }

        [Fact]
        public void AggregateOperation_WhenStateHasException_ShouldDominateCommandWarning()
        {
            var (old, next) = Pair();
            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand<CommandWarningValidator>()
                .ValidateState<BlockingStateAssertion>()
                .ToAggregateResult();

            Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
            Assert.Contains("state invalid", result.Reason);
        }

        [Fact]
        public void AggregateOperation_WhenWithoutCommandValidation_ShouldAllowStateAssertion()
        {
            var (old, next) = Pair();
            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .WithoutCommandValidation()
                .ValidateState<ValidStateAssertion>()
                .ToAggregateResult();

            Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        }

        [Fact]
        public void AggregateOperation_WhenWithoutStateAssertions_ShouldCompleteAfterCommandValidation()
        {
            var (old, next) = Pair();
            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand<CanExecuteValidator>()
                .WithoutStateAssertions();

            Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        }

        [Fact]
        public void AggregateOperation_WhenWithoutValidation_ShouldReturnExplicitPublishableSuccess()
        {
            var (old, next) = Pair();
            var result = AggregateOperation<IEmployee>.Commit(old, next).WithoutValidation();

            Assert.Equal(DomainOperationResultEnum.Success, result.Result);
            Assert.IsAssignableFrom<IPublishableAggregateResult<IEmployee, Employee>>(result);
        }

        [Fact]
        public void LegacyValidateCommand_WhenValidatorDeclaresException_ShouldReturnExceptionWithReason()
        {
            var (old, next) = Pair();
            var data = BusinessOperationData<IEmployee, Employee>.Commit<IEmployee, Employee>(old, next);

            var result = data.ValidateCommand(new BlockingCommandValidator());

            Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
            Assert.Contains("command blocked", result.Reason);
        }

        [Fact]
        public void AggregateOperation_WhenBuilt_ShouldEvaluateEachSpecificationOnce()
        {
            var (old, next) = Pair();
            _commandCalls = 0;
            _stateCalls = 0;

            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand<CountingCommandValidator>()
                .ValidateState<CountingStateAssertion>()
                .ToAggregateResult();

            Assert.Equal(DomainOperationResultEnum.Success, result.Result);
            Assert.Equal(1, _commandCalls);
            Assert.Equal(1, _stateCalls);
        }

        [Fact]
        public void LegacyResultConstruction_WhenSpecificationsAreEmpty_ShouldThrow()
        {
            var (old, next) = Pair();
            var data = BusinessOperationData<IEmployee, Employee>.Commit<IEmployee, Employee>(old, next);

            Assert.Throws<ArgumentException>(() => data.ValidateCommand());
            Assert.Throws<ArgumentException>(() => new AggregateResultException<IEmployee, Employee>(data));
            Assert.Throws<ArgumentException>(() => new AggregateResultWithWarnings<IEmployee, Employee>(data));
        }

        [Fact]
        public void AggregateBusinessOperation_WhenModelValidationFails_ShouldReturnExceptionWithReason()
        {
            var (old, _) = Pair();
            var operation = new ValidatedOperation();

            var result = operation.Handle(old, NewCommand(), EmptyScope());

            Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
            Assert.Contains(result.Reason, reason => reason.Contains("AlwaysFailsModelValidator", StringComparison.Ordinal));
        }

        [Fact]
        public void AggregateOperation_WhenValidatorHasImmutableInput_ShouldNotEventInput()
        {
            var (old, next) = Pair();
            var candidate = CurrentPinCandidate.CreateInstance("0000");

            var result = AggregateOperation<IEmployee>.Commit(old, next)
                .ValidateCommand(new CurrentPinMatchesValidator(candidate))
                .WithoutStateAssertions();

            Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
            Assert.Contains("Current PIN is invalid", result.Reason);
            Assert.DoesNotContain(result.ChangeValueObjects.Values, value => value is CurrentPinCandidate);
            Assert.Throws<InvalidOperationException>(() => result.Event);
        }

        private static (Employee Old, Employee Next) Pair()
        {
            var key = ComplexKey.CreateWithUsingCorrelationToken(NewCommand());
            return (Employee.CreateTest(key), Employee.CreateTest(key));
        }

        private static CommandToAggregate NewCommand()
            => CommandToAggregate.Commit(Guid.NewGuid(), "Test", "Test", 1);

        private static EmployeeScope EmptyScope()
            => new EmployeeScope(
                new List<IAggregateBusinessOperation<IEmployee>>(),
                new List<IBusinessEntityValidator<IEmployee>>());

        private sealed class ValidatedOperation : AggregateBusinessOperation<ValidatedOperation, IEmployee>
        {
            public ValidatedOperation() : base(new AlwaysFailsModelValidator()) { }
        }

        private sealed class AlwaysFailsModelValidator : IBusinessOperationValidator<IEmployee>
        {
            public string Name => "AlwaysFailsModelValidator";
            public bool ValidateModel(IAnemicModel<IEmployee> anemicModel) => false;
        }

        private sealed class CanExecuteValidator : IBusinessOperationValidator<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data) => true;
            public string Reason => "not applicable";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }

        private sealed class CommandWarningValidator : IBusinessOperationValidator<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data) => false;
            public string Reason => "command warning";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.WithWarnings;
        }

        private sealed class BlockingCommandValidator : IBusinessOperationValidator<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data) => false;
            public string Reason => "command blocked";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }

        private sealed class ValidStateAssertion : IBusinessOperationAssertion<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data) => true;
            public string Reason => "not applicable";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }

        private sealed class BlockingStateAssertion : IBusinessOperationAssertion<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data) => false;
            public string Reason => "state invalid";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }

        private sealed class CountingStateAssertion : IBusinessOperationAssertion<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data)
            {
                _stateCalls++;
                return true;
            }
            public string Reason => "not applicable";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }

        private sealed class CountingCommandValidator : IBusinessOperationValidator<IEmployee, Employee>
        {
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data)
            {
                _commandCalls++;
                return true;
            }
            public string Reason => "not applicable";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }
        private sealed class CurrentPinCandidate : IValueObject
        {
            private CurrentPinCandidate(string value) => Value = value;
            public string Value { get; }
            public static CurrentPinCandidate CreateInstance(string value) => new CurrentPinCandidate(value);
        }

        private sealed class CurrentPinMatchesValidator : IBusinessOperationValidator<IEmployee, Employee>
        {
            private readonly CurrentPinCandidate _candidate;
            public CurrentPinMatchesValidator(CurrentPinCandidate candidate) => _candidate = candidate;
            public bool IsSatisfiedBy(BusinessOperationData<IEmployee, Employee> data)
                => data.Aggregate != null && _candidate.Value == "1234";
            public string Reason => "Current PIN is invalid";
            public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
        }
    }
}
