using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.CrossCutting
{
    /// <summary>
    /// QG-616: метод не должен принимать ленивый IEnumerable&lt;T&gt;, сразу материализовать его
    /// и затем требовать уже материализованную коллекцию. Это не запрет ToList: правило ограничено
    /// прямым вызовом parameter.ToList(), присваиванием локальной переменной и доказанным использованием
    /// Count/Length/indexer/foreach либо несколькими LINQ-проходами. Изменяемые копии исключены.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class MaterializationBoundaryAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG616";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Материализация принадлежит границе вызова",
            "Метод '{0}' принимает IEnumerable<T> '{1}', вызывает ToList и использует материализованную коллекцию; принимайте IReadOnlyCollection<T>/IReadOnlyList<T>, а ToList выполняйте на границе вызова",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly HashSet<string> MutatingListMethods = new HashSet<string>
        {
            "Add", "AddRange", "Clear", "Insert", "InsertRange", "Remove", "RemoveAll",
            "RemoveAt", "RemoveRange", "Reverse", "Sort"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var method = (MethodDeclarationSyntax)context.Node;
            var compilation = context.SemanticModel.Compilation;
            var enumerableDefinition = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
            var linqEnumerable = compilation.GetTypeByMetadataName("System.Linq.Enumerable");
            if (enumerableDefinition is null || linqEnumerable is null)
            {
                return;
            }

            foreach (var parameter in method.ParameterList.Parameters)
            {
                var parameterSymbol = context.SemanticModel.GetDeclaredSymbol(parameter, context.CancellationToken);
                if (parameterSymbol?.Type is not INamedTypeSymbol parameterType
                    || !SymbolEqualityComparer.Default.Equals(parameterType.OriginalDefinition, enumerableDefinition))
                {
                    continue;
                }

                if (HasMaterializationPattern(method, parameterSymbol, linqEnumerable, context.SemanticModel))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        parameter.Identifier.GetLocation(),
                        method.Identifier.ValueText,
                        parameter.Identifier.ValueText));
                }
            }
        }

        private static bool HasMaterializationPattern(
            MethodDeclarationSyntax method,
            IParameterSymbol parameter,
            INamedTypeSymbol linqEnumerable,
            SemanticModel semanticModel)
        {
            foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (!IsDirectParameterToList(invocation, parameter, linqEnumerable, semanticModel))
                {
                    continue;
                }

                // Намеренно не анализируем поля, возвращаемые списки и alias-цепочки:
                // только var/local = parameter.ToList(), где дальнейшее использование доказуемо.
                if (invocation.Parent is not EqualsValueClauseSyntax equalsValue
                    || equalsValue.Value != invocation
                    || equalsValue.Parent is not VariableDeclaratorSyntax declarator
                    || semanticModel.GetDeclaredSymbol(declarator) is not ILocalSymbol local)
                {
                    continue;
                }

                if (UsesMaterializedCollection(method, local, linqEnumerable, semanticModel))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsDirectParameterToList(
            InvocationExpressionSyntax invocation,
            IParameterSymbol parameter,
            INamedTypeSymbol linqEnumerable,
            SemanticModel semanticModel)
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess
                || memberAccess.Name.Identifier.ValueText != "ToList"
                || UnwrapParentheses(memberAccess.Expression) is not IdentifierNameSyntax receiver
                || !SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(receiver).Symbol, parameter)
                || semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
            {
                return false;
            }

            var definition = method.ReducedFrom ?? method;
            return method.Name == "ToList"
                && SymbolEqualityComparer.Default.Equals(definition.ContainingType, linqEnumerable);
        }

        private static bool UsesMaterializedCollection(
            MethodDeclarationSyntax method,
            ILocalSymbol local,
            INamedTypeSymbol linqEnumerable,
            SemanticModel semanticModel)
        {
            var references = method.DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Where(identifier => identifier.Identifier.ValueText == local.Name)
                .Where(identifier => SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier).Symbol, local))
                .ToArray();

            var enumerationPasses = 0;
            var materializedUse = false;
            foreach (var reference in references)
            {
                // Add/Remove/Sort и другие изменения доказывают намерение создать mutable copy.
                if (IsMutableUse(reference, semanticModel))
                {
                    return false;
                }

                if (IsCountLengthOrIndexer(reference, semanticModel))
                {
                    materializedUse = true;
                }

                if (IsForEachSource(reference))
                {
                    materializedUse = true;
                    enumerationPasses++;
                }

                if (IsLinqEnumeration(reference, linqEnumerable, semanticModel))
                {
                    enumerationPasses++;
                }
            }

            return materializedUse || enumerationPasses > 1;
        }

        private static bool IsCountLengthOrIndexer(IdentifierNameSyntax identifier, SemanticModel semanticModel)
        {
            if (identifier.Parent is ElementAccessExpressionSyntax elementAccess
                && elementAccess.Expression == identifier)
            {
                return true;
            }

            return identifier.Parent is MemberAccessExpressionSyntax memberAccess
                && memberAccess.Expression == identifier
                && (memberAccess.Name.Identifier.ValueText == "Count"
                    || memberAccess.Name.Identifier.ValueText == "Length")
                && semanticModel.GetSymbolInfo(memberAccess).Symbol is IPropertySymbol;
        }

        private static bool IsForEachSource(IdentifierNameSyntax identifier)
        {
            SyntaxNode current = identifier;
            while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
            {
                current = parenthesized;
            }

            return current.Parent is ForEachStatementSyntax forEach && forEach.Expression == current;
        }

        private static bool IsLinqEnumeration(
            IdentifierNameSyntax identifier,
            INamedTypeSymbol linqEnumerable,
            SemanticModel semanticModel)
        {
            InvocationExpressionSyntax? invocation = null;
            if (identifier.Parent is MemberAccessExpressionSyntax memberAccess
                && memberAccess.Expression == identifier)
            {
                invocation = memberAccess.Parent as InvocationExpressionSyntax;
            }
            else if (identifier.Parent is ArgumentSyntax argument
                && argument.Parent is ArgumentListSyntax argumentList
                && argumentList.Arguments.FirstOrDefault() == argument)
            {
                invocation = argumentList.Parent as InvocationExpressionSyntax;
            }

            if (invocation is null
                || semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
            {
                return false;
            }

            var definition = method.ReducedFrom ?? method;
            return SymbolEqualityComparer.Default.Equals(definition.ContainingType, linqEnumerable);
        }

        private static bool IsMutableUse(IdentifierNameSyntax identifier, SemanticModel semanticModel)
        {
            if (identifier.Parent is ArgumentSyntax argument
                && !argument.RefKindKeyword.IsKind(SyntaxKind.None))
            {
                return true;
            }

            if (identifier.Parent is ElementAccessExpressionSyntax elementAccess
                && elementAccess.Expression == identifier)
            {
                if (elementAccess.Parent is AssignmentExpressionSyntax assignment
                    && assignment.Left == elementAccess)
                {
                    return true;
                }

                if (elementAccess.Parent is PrefixUnaryExpressionSyntax
                    || elementAccess.Parent is PostfixUnaryExpressionSyntax)
                {
                    return true;
                }
            }

            if (identifier.Parent is not MemberAccessExpressionSyntax memberAccess
                || memberAccess.Expression != identifier
                || memberAccess.Parent is not InvocationExpressionSyntax invocation
                || semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method
                || !MutatingListMethods.Contains(method.Name))
            {
                return false;
            }

            var containingType = method.ContainingType;
            return containingType?.Name == "List"
                && containingType.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic";
        }

        private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized)
            {
                expression = parenthesized.Expression;
            }

            return expression;
        }
    }
}
