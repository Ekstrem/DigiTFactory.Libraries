using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.DomainServices
{
    /// <summary>
    /// QG-112: в IEventBusProducer попадает событие только статически publishable-результата.
    /// Анализируются прямые и одноуровневые локальные data-flow; HTTP mapping здесь намеренно отсутствует.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class PublishableAggregateResultAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG112";

        private const string ResultNamespace = "DigiTFactory.Libraries.SeedWorks.Result";
        private const string EventsNamespace = "DigiTFactory.Libraries.SeedWorks.Events";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Публикуется только IPublishableAggregateResult",
            "Публикация обходит IPublishableAggregateResult: {0}; используйте 'result is IPublishableAggregateResult<TBC, TModel> publishable' и публикуйте publishable.Event; AggregateResult и AggregateResultException не имеют права на публикацию, cast/reflection/ручной DomainEvent не являются обходом",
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
            var method = context.SemanticModel.GetSymbolInfo(
                invocation,
                context.CancellationToken).Symbol as IMethodSymbol;

            if (method is object && IsEventBusPublish(method)
                && invocation.ArgumentList.Arguments.Count > 0)
            {
                var expression = invocation.ArgumentList.Arguments[0].Expression;
                var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
                if (IsForbiddenPublishedEvent(
                        expression,
                        context.SemanticModel,
                        context.CancellationToken,
                        visited))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        expression.GetLocation(),
                        "обнаружен Event базового AggregateResult, обходной cast или ручной DomainEvent из AggregateResult"));
                }
            }

            if (method is object)
                AnalyzeReflection(context, invocation, method);
        }

        private static bool IsForbiddenPublishedEvent(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            CancellationToken cancellationToken,
            ISet<ISymbol> visited)
        {
            expression = Unwrap(expression);

            if (expression is MemberAccessExpressionSyntax memberAccess
                && IsForbiddenEventAccess(memberAccess, semanticModel, cancellationToken))
            {
                return true;
            }

            if (expression is ObjectCreationExpressionSyntax creation
                && IsDomainEvent(semanticModel.GetTypeInfo(creation, cancellationToken).Type)
                && UsesAggregateResult(creation, semanticModel, cancellationToken))
            {
                return true;
            }

            if (expression is IdentifierNameSyntax identifier
                && semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local
                && visited.Add(local)
                && TryGetLocalInitializer(local, expression.SyntaxTree, cancellationToken, out var initializer))
            {
                return IsForbiddenPublishedEvent(
                    initializer!,
                    semanticModel,
                    cancellationToken,
                    visited);
            }

            return false;
        }

        private static bool IsForbiddenEventAccess(
            MemberAccessExpressionSyntax memberAccess,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            if (memberAccess.Name.Identifier.ValueText != "Event")
                return false;

            if (IsBypassCastReceiver(
                    memberAccess.Expression,
                    semanticModel,
                    cancellationToken,
                    new HashSet<ISymbol>(SymbolEqualityComparer.Default)))
            {
                return true;
            }

            var property = semanticModel.GetSymbolInfo(memberAccess, cancellationToken).Symbol as IPropertySymbol;
            if (property is null || property.Name != "Event")
                return false;

            var declaringTypeIsResult = IsAggregateResult(property.ContainingType)
                || IsPublishable(property.ContainingType);
            if (!declaringTypeIsResult)
                return false;

            var receiverType = semanticModel.GetTypeInfo(
                memberAccess.Expression,
                cancellationToken).Type;
            return IsAggregateResult(receiverType) && !IsPublishable(receiverType);
        }

        private static bool IsBypassCastReceiver(
            ExpressionSyntax receiver,
            SemanticModel semanticModel,
            CancellationToken cancellationToken,
            ISet<ISymbol> visited)
        {
            receiver = UnwrapParentheses(receiver);

            if (receiver is CastExpressionSyntax cast)
                return IsNonPublishableAggregateResult(
                    semanticModel.GetTypeInfo(cast.Expression, cancellationToken).Type);

            if (receiver is BinaryExpressionSyntax binary
                && binary.IsKind(SyntaxKind.AsExpression))
            {
                return IsNonPublishableAggregateResult(
                    semanticModel.GetTypeInfo(binary.Left, cancellationToken).Type);
            }

            if (receiver is IdentifierNameSyntax identifier
                && semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local
                && visited.Add(local)
                && TryGetLocalInitializer(local, receiver.SyntaxTree, cancellationToken, out var initializer))
            {
                return IsBypassCastReceiver(
                    initializer!,
                    semanticModel,
                    cancellationToken,
                    visited);
            }

            return false;
        }

        private static void AnalyzeReflection(
            SyntaxNodeAnalysisContext context,
            InvocationExpressionSyntax invocation,
            IMethodSymbol method)
        {
            if (method.Name != "GetProperty"
                || method.ContainingType.Name != "Type"
                || method.ContainingType.ContainingNamespace.ToDisplayString() != "System"
                || invocation.ArgumentList.Arguments.Count == 0)
            {
                return;
            }

            var nameArgument = invocation.ArgumentList.Arguments[0].Expression;
            var propertyName = context.SemanticModel.GetConstantValue(
                nameArgument,
                context.CancellationToken);
            if (!propertyName.HasValue || propertyName.Value as string != "Event")
                return;

            if (!(invocation.Expression is MemberAccessExpressionSyntax memberAccess))
                return;

            var reflectedType = GetReflectedType(
                memberAccess.Expression,
                context.SemanticModel,
                context.CancellationToken);
            if (!IsNonPublishableAggregateResult(reflectedType))
                return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                invocation.GetLocation(),
                "reflection GetProperty('Event') для непublishable AggregateResult"));
        }

        private static ITypeSymbol? GetReflectedType(
            ExpressionSyntax receiver,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            receiver = UnwrapParentheses(receiver);
            if (receiver is TypeOfExpressionSyntax typeOf)
                return semanticModel.GetTypeInfo(typeOf.Type, cancellationToken).Type;

            if (receiver is InvocationExpressionSyntax getType
                && getType.Expression is MemberAccessExpressionSyntax getTypeAccess
                && getTypeAccess.Name.Identifier.ValueText == "GetType"
                && getType.ArgumentList.Arguments.Count == 0)
            {
                return semanticModel.GetTypeInfo(getTypeAccess.Expression, cancellationToken).Type;
            }

            return null;
        }

        private static bool UsesAggregateResult(
            ObjectCreationExpressionSyntax creation,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
            => creation.ArgumentList is object
               && creation.ArgumentList.DescendantNodes()
                   .OfType<IdentifierNameSyntax>()
                   .Select(identifier => semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol)
                   .Any(symbol => IsAggregateResult(GetValueType(symbol)));

        private static bool TryGetLocalInitializer(
            ILocalSymbol local,
            SyntaxTree syntaxTree,
            CancellationToken cancellationToken,
            out ExpressionSyntax? initializer)
        {
            initializer = null;
            foreach (var reference in local.DeclaringSyntaxReferences)
            {
                if (reference.SyntaxTree != syntaxTree)
                    continue;

                if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax declarator
                    && declarator.Initializer is object)
                {
                    initializer = declarator.Initializer.Value;
                    return true;
                }
            }

            return false;
        }

        private static bool IsEventBusPublish(IMethodSymbol method)
        {
            if (method.Name != "Publish" && method.Name != "PublishAsync")
                return false;

            var containingType = method.ContainingType;
            return IsNamedType(containingType, EventsNamespace, "IEventBusProducer", 0)
                || containingType.AllInterfaces.Any(type =>
                    IsNamedType(type, EventsNamespace, "IEventBusProducer", 0));
        }

        private static bool IsPublishable(ITypeSymbol? type)
        {
            if (IsNamedType(type, ResultNamespace, "IPublishableAggregateResult", 2))
                return true;

            if (type is INamedTypeSymbol named)
                return named.AllInterfaces.Any(typeArgument =>
                    IsNamedType(typeArgument, ResultNamespace, "IPublishableAggregateResult", 2));

            if (type is ITypeParameterSymbol typeParameter)
                return typeParameter.ConstraintTypes.Any(IsPublishable);

            return false;
        }

        private static bool IsNonPublishableAggregateResult(ITypeSymbol? type)
            => IsAggregateResult(type) && !IsPublishable(type);

        private static bool IsAggregateResult(ITypeSymbol? type)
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

        private static bool IsDomainEvent(ITypeSymbol? type)
        {
            for (var current = type as INamedTypeSymbol;
                 current is object;
                 current = current.BaseType)
            {
                if (IsNamedType(current, EventsNamespace, "DomainEvent", 1))
                    return true;
            }

            return false;
        }

        private static ITypeSymbol? GetValueType(ISymbol? symbol)
        {
            switch (symbol)
            {
                case IParameterSymbol parameter:
                    return parameter.Type;
                case ILocalSymbol local:
                    return local.Type;
                case IFieldSymbol field:
                    return field.Type;
                case IPropertySymbol property:
                    return property.Type;
                default:
                    return null;
            }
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

        private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
        {
            expression = UnwrapParentheses(expression);
            while (expression is CastExpressionSyntax cast)
                expression = UnwrapParentheses(cast.Expression);
            return expression;
        }

        private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized)
                expression = parenthesized.Expression;
            return expression;
        }
    }
}
