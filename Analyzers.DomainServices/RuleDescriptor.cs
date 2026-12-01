using System;
using Microsoft.CodeAnalysis;

namespace DigiTFactory.Libraries.Analyzers.DomainServices
{
    /// <summary>Единая ссылка диагностики на норму QG и её пример.</summary>
    internal static class RuleDescriptor
    {
        private const string DocsRoot = "https://github.com/Ekstrem/DigiTFactory.Libraries/blob/master/Docs/qg/";

        public static DiagnosticDescriptor Create(
            string id, string title, string messageFormat, string category,
            DiagnosticSeverity defaultSeverity, bool isEnabledByDefault)
        {
            var link = HelpLink(id);
            return new DiagnosticDescriptor(
                id, title, messageFormat + " | QG: " + link, category, defaultSeverity,
                isEnabledByDefault, helpLinkUri: link);
        }

        internal static string HelpLink(string id)
        {
            var normalized = id.Length > 5 && id.StartsWith("QG", StringComparison.Ordinal)
                ? id.Substring(0, 5)
                : id;
            if (normalized.Length != 5 || !normalized.StartsWith("QG", StringComparison.Ordinal))
                throw new ArgumentException("Expected QGnnn diagnostic id", nameof(id));

            var number = int.Parse(normalized.Substring(2));
            var document = number < 100 ? "01-domain.md"
                : number < 200 ? "02-domainservices.md"
                : number < 300 ? "03-application.md"
                : number < 400 ? "04-storage.md"
                : number < 500 ? "05-api.md"
                : number < 600 ? "06-internalcontracts.md"
                : "07-crosscutting.md";
            return DocsRoot + document + "#qg-" + normalized.Substring(2);
        }
    }
}
