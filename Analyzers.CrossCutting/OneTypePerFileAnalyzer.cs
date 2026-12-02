using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DigiTFactory.Libraries.Analyzers.CrossCutting
{
    /// <summary>
    /// QG-615: один публичный/internal top-level named type на файл, имя файла совпадает с именем типа.
    /// Вложенные и file-local типы не учитываются. Для partial-типов проверка имени файла отключена,
    /// чтобы не ломать разбиение на designer/companion-файлы; запрет нескольких типов остаётся в силе.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class OneTypePerFileAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "QG615";

        private static readonly DiagnosticDescriptor Rule = RuleDescriptor.Create(
            DiagnosticId,
            "Один top-level тип на файл",
            "Top-level тип '{0}' должен быть размещён в '{1}'; в файле '{2}' допускается только один top-level тип",
            "DigiTFactory",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxTreeAction(AnalyzeTree);
        }

        private static void AnalyzeTree(SyntaxTreeAnalysisContext context)
        {
            var declarations = context.Tree.GetRoot(context.CancellationToken)
                .DescendantNodes()
                .OfType<BaseTypeDeclarationSyntax>()
                .Where(IsTopLevel)
                .Where(declaration => !HasModifier(declaration, SyntaxKind.FileKeyword))
                .OrderBy(declaration => declaration.SpanStart)
                .ToArray();
            if (declarations.Length == 0)
            {
                return;
            }

            // Несколько partial-деклараций одного логического типа в одном файле — не несколько типов.
            // Namespace и arity входят в ключ, чтобы одноимённые разные типы не были объединены.
            var logicalTypes = declarations
                .GroupBy(TypeIdentity, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(declaration => declaration.SpanStart)
                .ToArray();

            var actualFileName = Path.GetFileName(context.Tree.FilePath);
            var hasFileName = !string.IsNullOrEmpty(actualFileName);
            var displayFileName = hasFileName ? actualFileName : "<не задан>";

            // Если файл назван по одному из типов, оставляем этот тип. Иначе детерминированно
            // оставляем первый в порядке исходника; он получает диагностику неверного имени файла.
            var keeper = logicalTypes.FirstOrDefault(declaration =>
                hasFileName && string.Equals(ExpectedFileName(declaration), actualFileName, StringComparison.Ordinal))
                ?? logicalTypes[0];

            foreach (var declaration in logicalTypes)
            {
                var isKeeper = ReferenceEquals(declaration, keeper);
                var fileNameMismatch = hasFileName
                    && !IsPartial(declaration)
                    && !string.Equals(ExpectedFileName(declaration), actualFileName, StringComparison.Ordinal);
                if (!isKeeper || fileNameMismatch)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        declaration.Identifier.GetLocation(),
                        declaration.Identifier.ValueText,
                        ExpectedFileName(declaration),
                        displayFileName));
                }
            }
        }

        private static bool IsTopLevel(BaseTypeDeclarationSyntax declaration)
            => !declaration.Ancestors().OfType<BaseTypeDeclarationSyntax>().Any();

        private static string TypeIdentity(BaseTypeDeclarationSyntax declaration)
        {
            var namespaces = declaration.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Reverse()
                .Select(item => item.Name.ToString());
            var arity = declaration is TypeDeclarationSyntax type
                ? type.TypeParameterList?.Parameters.Count ?? 0
                : 0;
            return string.Join(".", namespaces) + "|" + declaration.Identifier.ValueText + "`" + arity;
        }

        private static string ExpectedFileName(BaseTypeDeclarationSyntax declaration)
            => declaration.Identifier.ValueText + ".cs";

        private static bool IsPartial(BaseTypeDeclarationSyntax declaration)
            => HasModifier(declaration, SyntaxKind.PartialKeyword);

        private static bool HasModifier(BaseTypeDeclarationSyntax declaration, SyntaxKind kind)
        {
            if (declaration is TypeDeclarationSyntax type)
            {
                return type.Modifiers.Any(kind);
            }

            return declaration is EnumDeclarationSyntax enumDeclaration
                && enumDeclaration.Modifiers.Any(kind);
        }
    }
}
