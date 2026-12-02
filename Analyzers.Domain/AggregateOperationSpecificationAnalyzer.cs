using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>
    /// QG-025: дубли generic-спецификаций в одной стадии прямой fluent-операции.
    /// Unused-анализ намеренно не выполняется: без межпроцедурного и межсборочного reachability
    /// нельзя доказать, что public Domain-спецификация действительно не используется.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AggregateOperationSpecificationAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG025";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Спецификация не повторяется в одной стадии операции",
            "Операция '{0}': спецификация '{1}' повторена в стадии '{2}'; детерминированная матрица operation→specs: {3}; явные WithoutCommandValidation/WithoutStateAssertions/WithoutValidation входят в матрицу и не являются нарушением",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            if (!IsOutermostInvocation(invocation))
                return;

            if (!AggregateOperationAnalysis.TryAnalyze(
                    invocation,
                    context.SemanticModel,
                    context.CancellationToken,
                    out var chain))
            {
                return;
            }

            var operation = context.ContainingSymbol?.ToDisplayString(
                SymbolDisplayFormat.CSharpErrorMessageFormat) ?? "<unknown>";
            AnalyzeStage(context, chain!, operation, "command", chain!.CommandSpecifications);
            AnalyzeStage(context, chain, operation, "state", chain.StateSpecifications);
        }

        private static void AnalyzeStage(
            SyntaxNodeAnalysisContext context,
            AggregateOperationAnalysis.AggregateOperationChain chain,
            string operation,
            string stage,
            IReadOnlyList<AggregateOperationAnalysis.AggregateOperationStep> specifications)
        {
            var reported = new List<ITypeSymbol>();
            for (var index = 0; index < specifications.Count; index++)
            {
                var specification = specifications[index].Specification;
                if (specification is null
                    || reported.Any(previous => SymbolEqualityComparer.Default.Equals(previous, specification)))
                {
                    continue;
                }

                var isDuplicate = specifications
                    .Take(index)
                    .Any(previous => SymbolEqualityComparer.Default.Equals(previous.Specification, specification));
                if (!isDuplicate)
                    continue;

                reported.Add(specification);
                var matrix = chain.BuildMatrix(operation);
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    specifications[index].Location,
                    operation,
                    specification.ToDisplayString(),
                    stage,
                    matrix));
            }
        }

        private static bool IsOutermostInvocation(InvocationExpressionSyntax invocation)
        {
            ExpressionSyntax current = invocation;
            while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
                current = parenthesized;

            return !(current.Parent is MemberAccessExpressionSyntax memberAccess)
                || memberAccess.Expression != current
                || !(memberAccess.Parent is InvocationExpressionSyntax);
        }
    }
}
