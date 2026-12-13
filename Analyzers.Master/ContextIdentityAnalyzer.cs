using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Master
{
    /// <summary>QG-619: маркер I{Context} соответствует BC-{Context}/src/{Context}.*.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ContextIdentityAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG619";

        private const string BoundedContextInterface =
            "DigiTFactory.Libraries.SeedWorks.Definition.IBoundedContext";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Маркер контекста соответствует микросервису",
            "Контекст '{0}' не соответствует микросервису '{1}': assembly='{2}', path='{3}'. Ожидался маркер I{1} в BC-{1}.",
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

        private static void AnalyzeNamedType(SymbolAnalysisContext context)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (type.TypeKind != TypeKind.Interface)
                return;

            if (!type.AllInterfaces.Any(i => i.ToDisplayString() == BoundedContextInterface))
                return;

            var location = type.Locations.FirstOrDefault(l => l.IsInSource);
            if (location?.SourceTree is null)
                return;

            var assemblyContext = GetAssemblyContext(context.Compilation.AssemblyName);
            var pathContext = GetPathContext(location.SourceTree.FilePath);
            var expectedContext = assemblyContext ?? pathContext;
            if (expectedContext is null)
                return;

            var contextsDiffer = assemblyContext is not null && pathContext is not null
                && !string.Equals(assemblyContext, pathContext, StringComparison.OrdinalIgnoreCase);
            var expectedName = "I" + expectedContext;
            var nameDiffers = !string.Equals(type.Name, expectedName, StringComparison.Ordinal);

            if (!contextsDiffer && !nameDiffers)
                return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                location,
                type.Name,
                expectedContext,
                assemblyContext ?? "<none>",
                pathContext ?? "<none>"));
        }

        private static string? GetAssemblyContext(string? assemblyName)
        {
            if (string.IsNullOrWhiteSpace(assemblyName))
                return null;
            var dot = assemblyName!.IndexOf('.');
            return dot < 0 ? assemblyName : assemblyName.Substring(0, dot);
        }

        private static string? GetPathContext(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return null;

            var segments = filePath!.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var segment in segments)
            {
                if (segment.Length > 3
                    && segment.StartsWith("BC-", StringComparison.OrdinalIgnoreCase))
                    return segment.Substring(3);
            }

            return null;
        }
    }
}
