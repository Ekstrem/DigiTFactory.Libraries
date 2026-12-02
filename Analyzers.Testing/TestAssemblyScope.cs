using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DigiTFactory.Libraries.Analyzers.Testing
{
    /// <summary>QG-706/707 применяются только к service-owned BC-{X}/src/{X}.IntegrationTests.</summary>
    internal static class TestAssemblyScope
    {
        internal static bool IsServiceLocalIntegrationTests(
            string assemblyName, IEnumerable<SyntaxTree> syntaxTrees)
        {
            const string suffix = ".IntegrationTests";
            if (string.IsNullOrEmpty(assemblyName)
                || !assemblyName.EndsWith(suffix, StringComparison.Ordinal))
                return false;

            var context = assemblyName.Substring(0, assemblyName.Length - suffix.Length);
            if (context.Length == 0 || !context.All(char.IsLetterOrDigit))
                return false;

            // ADR-028: тест сервиса живёт в папке его BC. Consumer-pair имеет имя пары,
            // поэтому не совпадает с BC и не должен доказывать чужой API/projection.
            var expected = "/BC-" + context + "/src/" + assemblyName + "/";
            return syntaxTrees.Any(tree =>
            {
                var path = tree.FilePath;
                if (string.IsNullOrEmpty(path))
                    return false;
                var normalized = "/" + path.Replace('\\', '/').TrimStart('/');
                return normalized.IndexOf(expected, StringComparison.Ordinal) >= 0;
            });
        }
    }
}
