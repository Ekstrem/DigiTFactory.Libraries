using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Domain
{
    /// <summary>QG-024: спецификация чистая, stateless и конструируется через new().</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class PureSpecificationAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG024";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Чистая доменная спецификация",
            "Спецификация '{0}' нарушает границу доменного слоя: {1}; спецификация должна быть stateless, иметь публичный беспараметрический конструктор и зависеть только от доменной модели, SeedWorks и чистых BCL-типов",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly string[] ForbiddenNamespacePrefixes =
        {
            "Autofac", "Confluent", "Dapper", "Grpc", "MediatR", "Microsoft.AspNetCore",
            "Microsoft.CodeAnalysis", "Microsoft.EntityFrameworkCore", "Microsoft.Extensions",
            "MongoDB", "Npgsql", "Polly", "ScyllaDB", "StackExchange", "System.Data",
            "System.IO", "System.Net"
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
        }

        private static void AnalyzeClass(SyntaxNodeAnalysisContext ctx)
        {
            var declaration = (ClassDeclarationSyntax)ctx.Node;
            var type = ctx.SemanticModel.GetDeclaredSymbol(declaration, ctx.CancellationToken);
            if (type == null || type.IsAbstract || !IsSpecification(type))
                return;

            var violations = new SortedSet<string>(StringComparer.Ordinal);
            if (type.Constructors.Any(c => !c.IsStatic && !c.IsImplicitlyDeclared && c.Parameters.Length > 0))
                violations.Add("параметризованный конструктор");
            foreach (var field in type.GetMembers().OfType<IFieldSymbol>()
                         .Where(f => !f.IsImplicitlyDeclared && !f.IsConst))
                violations.Add("состояние в поле '" + field.Name + "'");
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>()
                         .Where(p => p.SetMethod != null))
                violations.Add("изменяемое свойство '" + property.Name + "'");

            foreach (var identifier in declaration.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                var symbol = ctx.SemanticModel.GetSymbolInfo(identifier, ctx.CancellationToken).Symbol;
                var ns = symbol?.ContainingNamespace?.ToDisplayString() ?? string.Empty;
                if (!IsForbiddenNamespace(ns))
                    continue;
                violations.Add("зависимость от '" + ns + "'");
            }

            if (violations.Count > 0)
                ctx.ReportDiagnostic(Diagnostic.Create(
                    Rule, declaration.Identifier.GetLocation(), type.Name, string.Join("; ", violations)));
        }

        private static bool IsSpecification(INamedTypeSymbol type)
            => type.Implements("IBusinessOperationValidator")
               || type.Implements("IBusinessOperationAssertion")
               || type.Implements("IBusinessOperationSpecification");

        private static bool IsForbiddenNamespace(string ns)
            => ForbiddenNamespacePrefixes.Any(prefix =>
                   ns.Equals(prefix, StringComparison.Ordinal)
                   || ns.StartsWith(prefix + ".", StringComparison.Ordinal))
               || ns.Contains(".Application") || ns.Contains(".Infrastructure")
               || ns.Contains(".Storage") || ns.Contains(".DomainServices")
               || ns.Contains(".Api");
    }
}
