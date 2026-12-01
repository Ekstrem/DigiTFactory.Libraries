using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>QG-018: DomainResult задаётся бизнесом, а не типом спецификации.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SpecificationDomainResultAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG018";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Явный бизнес-результат спецификации",
            "Спецификация '{0}' должна явно объявлять DomainResult = Exception или WithWarnings; Success и неявный результат запрещены, а Validator/Assertion определяют стадию проверки, а не тяжесть результата",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext ctx)
        {
            var type = (INamedTypeSymbol)ctx.Symbol;
            if (type.TypeKind != TypeKind.Class || type.IsAbstract || !IsSpecification(type))
                return;

            var property = type.GetMembers().OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.Name == "DomainResult" || p.Name.EndsWith(".DomainResult"));
            var syntax = property?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ctx.CancellationToken)
                as PropertyDeclarationSyntax;
            var expression = GetResultExpression(syntax);
            var result = expression?.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>()
                .Select(m => m.Name.Identifier.ValueText)
                .FirstOrDefault(n => n == "Success" || n == "WithWarnings" || n == "Exception");

            if (result != "Exception" && result != "WithWarnings")
            {
                ctx.ReportDiagnostic(Diagnostic.Create(
                    Rule, type.Locations.FirstOrDefault(), type.Name));
            }
        }

        private static ExpressionSyntax? GetResultExpression(PropertyDeclarationSyntax? property)
        {
            if (property?.ExpressionBody?.Expression is ExpressionSyntax expression)
                return expression;
            var accessor = property?.AccessorList?.Accessors
                .FirstOrDefault(a => a.Kind() == SyntaxKind.GetAccessorDeclaration);
            if (accessor?.ExpressionBody?.Expression is ExpressionSyntax bodyExpression)
                return bodyExpression;
            return accessor?.Body?.Statements.OfType<ReturnStatementSyntax>()
                .Select(r => r.Expression).FirstOrDefault();
        }

        private static bool IsSpecification(INamedTypeSymbol type)
            => type.Implements("IBusinessOperationValidator")
               || type.Implements("IBusinessOperationAssertion")
               || type.Implements("IBusinessOperationSpecification");
    }
}
