using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.Api
{
    /// <summary>QG-410: REST-контроллеры — CommandController и QueryController.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class CommandQueryControllerNamingAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG410";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Контроллер должен быть CommandController или QueryController",
            "Контроллер '{0}' не соответствует QG-410: REST-контроллеры именуются CommandController (POST/PUT/DELETE) или QueryController (GET); исключение — Internal*Controller",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly string[] AllowedNames = { "CommandController", "QueryController" };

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
            if (type.TypeKind != TypeKind.Class)
                return;

            if (!IsApiController(type))
                return;

            var name = type.Name;
            if (AllowedNames.Contains(name) || name.StartsWith("Internal"))
                return;

            // FP: root-level SDK controllers like FallbackController, minimal API, etc.
            if (name == "Program" || name.EndsWith("Application") || name.EndsWith("Extensions"))
                return;

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                type.Locations.FirstOrDefault(),
                name));
        }

        private static bool IsApiController(INamedTypeSymbol type)
        {
            foreach (var attr in type.GetAttributes())
            {
                var attrClass = attr.AttributeClass;
                if (attrClass is null) continue;

                var fullName = attrClass.ToDisplayString();
                if (fullName == "Microsoft.AspNetCore.Mvc.ApiControllerAttribute")
                    return true;

                // [ApiController] inherits from ControllerAttribute which has this name too
                while (attrClass.BaseType is object)
                {
                    if (attrClass.BaseType.ToDisplayString() == "Microsoft.AspNetCore.Mvc.ApiControllerAttribute")
                        return true;
                    attrClass = attrClass.BaseType;
                }
            }

            // Fallback: ControllerBase subclass with [Route] attribute
            if (!InheritsFromController(type))
                return false;

            foreach (var attr in type.GetAttributes())
            {
                var name = attr.AttributeClass?.Name;
                if (name == "RouteAttribute" || name == "HttpPostAttribute"
                    || name == "HttpGetAttribute" || name == "HttpPutAttribute"
                    || name == "HttpDeleteAttribute" || name == "HttpPatchAttribute")
                    return true;
            }

            return false;
        }

        private static bool InheritsFromController(INamedTypeSymbol type)
        {
            for (var current = type.BaseType; current is object; current = current.BaseType)
            {
                var name = current.ToDisplayString();
                if (name == "Microsoft.AspNetCore.Mvc.ControllerBase"
                    || name == "Microsoft.AspNetCore.Mvc.Controller"
                    || name == "Microsoft.AspNetCore.Mvc.ControllerBase")
                    return true;
            }
            return false;
        }
    }
}