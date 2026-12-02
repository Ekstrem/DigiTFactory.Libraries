using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>
    /// Semantic model of one direct AggregateOperation fluent chain. The same model drives
    /// QG017 validation and the deterministic QG025 operation-to-specifications matrix.
    /// </summary>
    internal static class AggregateOperationAnalysis
    {
        private const string TacticalPatternsNamespace = "DigiTFactory.Libraries.SeedWorks.TacticalPatterns";
        private const string ResultNamespace = "DigiTFactory.Libraries.SeedWorks.Result";
        private const string EventsNamespace = "DigiTFactory.Libraries.SeedWorks.Events";

        internal static bool IsAggregateResult(ITypeSymbol? type)
        {
            for (var current = type as INamedTypeSymbol;
                 current is object;
                 current = current.BaseType)
            {
                if (IsNamedType(current, ResultNamespace, "AggregateResult", 2))
                    return true;
            }

            return false;
        }

        internal static bool IsAggregateBusinessMethod(IMethodSymbol method)
        {
            var type = method.ContainingType;
            if (IsResultDecorator(type))
                return false;
            return type.AllInterfaces.Any(i => i.Name == "IAggregate" || i.Name.EndsWith("Aggregate"));
        }

        internal static bool IsResultDecorator(INamedTypeSymbol type)
        {
            if (type.AllInterfaces.Any(i =>
                    i.Name == "IObservable" && i.TypeArguments.Length == 1
                    && IsAggregateResult(i.TypeArguments[0])))
                return true;

            for (var current = type.BaseType; current is object; current = current.BaseType)
            {
                if (current.Name == "DomainEventNotifier"
                    && current.ContainingNamespace.ToDisplayString() == EventsNamespace)
                    return true;
            }

            return false;
        }

        internal static bool TryAnalyze(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            CancellationToken cancellationToken,
            out AggregateOperationChain? chain)
        {
            chain = null;
            expression = UnwrapParentheses(expression);
            if (!(expression is InvocationExpressionSyntax invocation))
                return false;

            var steps = new List<AggregateOperationStep>();
            if (!TryCollect(invocation, semanticModel, cancellationToken, steps))
                return false;

            chain = new AggregateOperationChain(steps);
            return true;
        }

        internal static IEnumerable<ExpressionSyntax> ReturnedExpressions(MethodDeclarationSyntax method)
        {
            if (method.ExpressionBody is object)
                return new[] { method.ExpressionBody.Expression };

            if (method.Body is null)
                return Enumerable.Empty<ExpressionSyntax>();

            return method.Body.DescendantNodes()
                .OfType<ReturnStatementSyntax>()
                .Where(returnStatement => !IsInsideNestedFunction(returnStatement, method))
                .Where(returnStatement => returnStatement.Expression is object)
                .Select(returnStatement => returnStatement.Expression!);
        }

        internal static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized)
                expression = parenthesized.Expression;
            return expression;
        }

        private static bool TryCollect(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            CancellationToken cancellationToken,
            List<AggregateOperationStep> steps)
        {
            expression = UnwrapParentheses(expression);
            if (!(expression is InvocationExpressionSyntax invocation)
                || !(invocation.Expression is MemberAccessExpressionSyntax memberAccess))
                return false;

            var method = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol as IMethodSymbol;
            if (method is null)
                return false;

            if (IsNamedType(
                    method.ContainingType,
                    TacticalPatternsNamespace,
                    "AggregateOperation",
                    1) && method.Name == "Commit")
            {
                steps.Add(new AggregateOperationStep(
                    AggregateOperationStepKind.Commit,
                    method.Name,
                    null,
                    invocation.GetLocation()));
                return true;
            }

            if (!TryCollect(memberAccess.Expression, semanticModel, cancellationToken, steps))
                return false;

            steps.Add(AggregateOperationStep.Create(method, invocation));
            return true;
        }

        private static bool IsInsideNestedFunction(SyntaxNode node, SyntaxNode method)
        {
            for (var current = node.Parent; current is object && current != method; current = current.Parent)
            {
                if (current is AnonymousFunctionExpressionSyntax || current is LocalFunctionStatementSyntax)
                    return true;
            }

            return false;
        }

        private static bool IsNamedType(
            ITypeSymbol? type,
            string containingNamespace,
            string name,
            int arity)
            => type is INamedTypeSymbol named
               && named.Name == name
               && named.Arity == arity
               && named.ContainingNamespace.ToDisplayString() == containingNamespace;

        internal sealed class AggregateOperationStep
        {
            internal AggregateOperationStep(
                AggregateOperationStepKind kind,
                string name,
                ITypeSymbol? specification,
                Location location)
            {
                Kind = kind;
                Name = name;
                Specification = specification;
                Location = location;
            }

            internal AggregateOperationStepKind Kind { get; }
            internal string Name { get; }
            internal ITypeSymbol? Specification { get; }
            internal Location Location { get; }

            internal static AggregateOperationStep Create(
                IMethodSymbol method,
                InvocationExpressionSyntax invocation)
            {
                var isCommandBuilder = IsNamedType(
                    method.ContainingType,
                    TacticalPatternsNamespace,
                    "CommandValidationBuilder",
                    2);
                var isStateBuilder = IsNamedType(
                    method.ContainingType,
                    TacticalPatternsNamespace,
                    "StateValidationBuilder",
                    2);
                var specification = method.TypeArguments.Length == 1
                    ? method.TypeArguments[0]
                    : null;

                var kind = AggregateOperationStepKind.Unknown;
                if (isCommandBuilder && method.Name == "ValidateCommand")
                    kind = AggregateOperationStepKind.ValidateCommand;
                else if (isCommandBuilder && method.Name == "WithoutCommandValidation")
                    kind = AggregateOperationStepKind.WithoutCommandValidation;
                else if ((isCommandBuilder || isStateBuilder) && method.Name == "ValidateState")
                    kind = AggregateOperationStepKind.ValidateState;
                else if (isStateBuilder && method.Name == "ToAggregateResult")
                    kind = AggregateOperationStepKind.ToAggregateResult;
                else if ((isCommandBuilder || isStateBuilder) && method.Name == "WithoutStateAssertions")
                    kind = AggregateOperationStepKind.WithoutStateAssertions;
                else if (isCommandBuilder && method.Name == "WithoutValidation")
                    kind = AggregateOperationStepKind.WithoutValidation;

                return new AggregateOperationStep(
                    kind,
                    method.Name,
                    specification,
                    invocation.GetLocation());
            }
        }

        internal enum AggregateOperationStepKind
        {
            Commit,
            ValidateCommand,
            WithoutCommandValidation,
            ValidateState,
            ToAggregateResult,
            WithoutStateAssertions,
            WithoutValidation,
            Unknown
        }

        internal sealed class AggregateOperationChain
        {
            private readonly IReadOnlyList<AggregateOperationStep> _steps;

            internal AggregateOperationChain(IReadOnlyList<AggregateOperationStep> steps)
            {
                _steps = steps;
                Validate();
            }

            internal bool IsValid { get; private set; }
            internal string ValidationError { get; private set; } = string.Empty;

            internal IReadOnlyList<AggregateOperationStep> CommandSpecifications
                => _steps.Where(step => step.Kind == AggregateOperationStepKind.ValidateCommand).ToArray();

            internal IReadOnlyList<AggregateOperationStep> StateSpecifications
                => _steps.Where(step => step.Kind == AggregateOperationStepKind.ValidateState).ToArray();

            internal string BuildMatrix(string operation)
            {
                var chain = string.Join(" -> ", _steps.Select(FormatStep));
                var commands = FormatSpecifications(CommandSpecifications);
                var assertions = FormatSpecifications(StateSpecifications);
                return "{ Operation = " + operation
                    + ", Chain = " + chain
                    + ", CommandSpecs = [" + commands + "]"
                    + ", StateSpecs = [" + assertions + "] }";
            }

            private void Validate()
            {
                if (_steps.Count == 0 || _steps[0].Kind != AggregateOperationStepKind.Commit)
                {
                    Fail("не найден semantic-вызов AggregateOperation<TBC>.Commit(old, new)");
                    return;
                }

                if (_steps.Any(step => step.Kind == AggregateOperationStepKind.Unknown))
                {
                    Fail("цепочка содержит метод вне канонического AggregateOperation API");
                    return;
                }

                if (_steps.Any(step => step.Kind == AggregateOperationStepKind.WithoutValidation))
                {
                    if (_steps.Count == 2
                        && _steps[1].Kind == AggregateOperationStepKind.WithoutValidation)
                    {
                        IsValid = true;
                        return;
                    }

                    Fail("WithoutValidation допустим только непосредственно после Commit и должен завершать операцию");
                    return;
                }

                var index = 1;
                var commandStageIsExplicit = false;
                if (index < _steps.Count
                    && _steps[index].Kind == AggregateOperationStepKind.WithoutCommandValidation)
                {
                    commandStageIsExplicit = true;
                    index++;
                }
                else
                {
                    while (index < _steps.Count
                           && _steps[index].Kind == AggregateOperationStepKind.ValidateCommand)
                    {
                        commandStageIsExplicit = true;
                        index++;
                    }
                }

                if (!commandStageIsExplicit)
                {
                    Fail("command-стадия неявно пропущена: нужен ValidateCommand<T>()+ или WithoutCommandValidation()");
                    return;
                }

                if (index < _steps.Count
                    && _steps[index].Kind == AggregateOperationStepKind.WithoutStateAssertions)
                {
                    index++;
                    if (index == _steps.Count)
                    {
                        IsValid = true;
                        return;
                    }

                    Fail("WithoutStateAssertions должен завершать операцию и не может отбрасывать state assertions");
                    return;
                }

                var assertionCount = 0;
                while (index < _steps.Count
                       && _steps[index].Kind == AggregateOperationStepKind.ValidateState)
                {
                    assertionCount++;
                    index++;
                }

                if (assertionCount == 0)
                {
                    Fail("state-стадия неявно пропущена: нужен ValidateState<T>()+ с ToAggregateResult() или WithoutStateAssertions()");
                    return;
                }

                if (index >= _steps.Count
                    || _steps[index].Kind != AggregateOperationStepKind.ToAggregateResult)
                {
                    Fail("после ValidateState<T>()+ обязателен терминатор ToAggregateResult()");
                    return;
                }

                index++;
                if (index != _steps.Count)
                {
                    Fail("ToAggregateResult должен завершать операцию");
                    return;
                }

                IsValid = true;
            }

            private void Fail(string error)
            {
                IsValid = false;
                ValidationError = error;
            }

            private static string FormatStep(AggregateOperationStep step)
            {
                if (step.Specification is object
                    && (step.Kind == AggregateOperationStepKind.ValidateCommand
                        || step.Kind == AggregateOperationStepKind.ValidateState))
                {
                    return step.Name + "<" + step.Specification.ToDisplayString() + ">";
                }

                return step.Name;
            }

            private static string FormatSpecifications(IReadOnlyList<AggregateOperationStep> steps)
                => string.Join(", ", steps.Select(step => step.Specification?.ToDisplayString() ?? "?"));
        }
    }
}
