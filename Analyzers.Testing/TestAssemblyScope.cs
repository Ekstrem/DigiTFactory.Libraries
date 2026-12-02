using System;
using System.Linq;

namespace DigiTFactory.Libraries.Analyzers.Testing
{
    /// <summary>QG-706/707 применяются только к service-owned {Context}.IntegrationTests.</summary>
    internal static class TestAssemblyScope
    {
        internal static bool IsServiceLocalIntegrationTests(string assemblyName)
        {
            const string suffix = ".IntegrationTests";
            if (string.IsNullOrEmpty(assemblyName)
                || !assemblyName.EndsWith(suffix, StringComparison.Ordinal))
                return false;

            var context = assemblyName.Substring(0, assemblyName.Length - suffix.Length);
            if (context.Length == 0
                || context.StartsWith("Contract", StringComparison.Ordinal)
                || context.StartsWith("E2E", StringComparison.Ordinal))
                return false;

            // Один сегмент — имя владельца BC. ContractClientJournal/E2E выше не являются таким владельцем.
            return context.All(char.IsLetterOrDigit);
        }
    }
}
