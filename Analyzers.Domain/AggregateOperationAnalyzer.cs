using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>QG-017: результат агрегата строится непосредственной канонической цепочкой AggregateOperation.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AggregateOperationAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG017";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Канонические стадии AggregateOperation",
            "Метод '{0}' должен возвращать непосредственную цепочку AggregateOperation<TBC>.Commit(old, new): {1}; command: ValidateCommand<T>()+ или WithoutCommandValidation(); state: ValidateState<T>()+ + ToAggregateResult() либо WithoutStateAssertions(); без правил — только Commit(...).WithoutValidation(); helper не скрывает обязательные стадии/терминатор",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var methodSyntax = (MethodDeclarationSyntax)context.Node;
            var method = context.SemanticModel.GetDeclaredSymbol(methodSyntax, context.CancellationToken);
            if (method is null || !AggregateOperationAnalysis.IsAggregateResult(method.ReturnType)
                || !AggregateOperationAnalysis.IsAggregateBusinessMethod(method))
                return;

            foreach (var expression in AggregateOperationAnalysis.ReturnedExpressions(methodSyntax))
            {
                // Если выражение всё ещё имеет builder-тип, return уже не компилируется.
                // Не дублируем CS0029/CS0266: ниже проверяются только реальные результат-выражения.
                var expressionType = context.SemanticModel.GetTypeInfo(
                    expression,
                    context.CancellationToken).Type;
                if (!AggregateOperationAnalysis.IsAggregateResult(expressionType))
                    continue;

                if (AggregateOperationAnalysis.TryAnalyze(
                        expression,
                        context.SemanticModel,
                        context.CancellationToken,
                        out var chain)
                    && chain!.IsValid)
                {
                    continue;
                }

                var error = chain?.ValidationError
                    ?? "не найден корневой Commit; helper, legacy-фабрика или другой обход builder запрещены";
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    expression.GetLocation(),
                    method.Name,
                    error));
            }
        }
    }
}
