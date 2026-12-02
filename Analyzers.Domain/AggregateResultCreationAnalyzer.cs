using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>QG-023: в Domain результат создаётся только каноническим AggregateOperation.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AggregateResultCreationAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG023";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "AggregateResult создаётся только через AggregateOperation",
            "QG023 запрещает в Domain прямое создание/наследование AggregateResult и helper-фабрики в обход AggregateOperation: {0}; используйте канонический builder с явными стадиями и терминатором; legacy-код не является исключением",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
            context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression);
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext context)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (type.TypeKind != TypeKind.Class
                || !AggregateOperationAnalysis.IsAggregateResult(type.BaseType))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                type.Locations.FirstOrDefault(),
                "собственный наследник '" + type.Name + "'"));
        }

        private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext context)
        {
            var creation = (ObjectCreationExpressionSyntax)context.Node;
            var type = context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type;
            if (!AggregateOperationAnalysis.IsAggregateResult(type))
                return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                creation.GetLocation(),
                "прямой new '" + type!.ToDisplayString() + "'"));
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var methodSyntax = (MethodDeclarationSyntax)context.Node;
            var method = context.SemanticModel.GetDeclaredSymbol(methodSyntax, context.CancellationToken);
            if (method is null || !AggregateOperationAnalysis.IsAggregateResult(method.ReturnType)
                || AggregateOperationAnalysis.IsResultDecorator(method.ContainingType))
                return;

            foreach (var expression in AggregateOperationAnalysis.ReturnedExpressions(methodSyntax))
            {
                var expressionType = context.SemanticModel.GetTypeInfo(
                    expression,
                    context.CancellationToken).Type;
                if (!AggregateOperationAnalysis.IsAggregateResult(expressionType))
                    continue;

                if (AggregateOperationAnalysis.TryAnalyze(
                        expression,
                        context.SemanticModel,
                        context.CancellationToken,
                        out var chain))
                {
                    // Ошибки порядка стадий — ответственность QG017, а не фабричного QG023.
                    continue;
                }

                // new уже получил собственную, более точную диагностику выше.
                if (AggregateOperationAnalysis.UnwrapParentheses(expression)
                    is ObjectCreationExpressionSyntax)
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    expression.GetLocation(),
                    "helper '" + method.Name + "' возвращает результат без корневого Commit"));
            }
        }
    }
}
