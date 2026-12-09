using System;
using System.Collections.Generic;
using System.Linq;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Owns the cheat symbol for a build. The pipeline decides whether a build
    /// requests it and normalizes the PlayerSettings symbol set accordingly; the
    /// project owns the code that the symbol guards.
    /// </summary>
    internal static class CheatBuildDefineUtility
    {
        public const string DefineSymbol = "ENABLE_CHEAT";

        private const int MaximumDefineCharacters = 2048;
        private static readonly char[] DefineSeparators = { ';' };

        public static bool ShouldRequestCheat(
            CheatBuildMode mode,
            bool isDevelopmentBuild,
            bool? overrideValue)
        {
            if (overrideValue.HasValue)
            {
                return overrideValue.Value;
            }

            switch (mode)
            {
                case CheatBuildMode.Disabled:
                    return false;
                case CheatBuildMode.DevelopmentBuilds:
                    return isDevelopmentBuild;
                case CheatBuildMode.Enabled:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Returns the canonical symbol set for a build. The cheat symbol is the
        /// only symbol this pipeline owns; every other symbol is preserved.
        /// </summary>
        internal static string Normalize(string defines, bool cheatEnabled)
        {
            IEnumerable<string> symbols = SplitDefines(defines)
                .Where(value => !string.Equals(value, DefineSymbol, StringComparison.Ordinal));
            if (cheatEnabled)
            {
                symbols = symbols.Concat(new[] { DefineSymbol });
            }

            string normalized = string.Join(
                ";",
                symbols
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal));
            if (normalized.Length > MaximumDefineCharacters)
            {
                throw new InvalidOperationException(
                    $"Scripting define symbol set exceeds {MaximumDefineCharacters} characters.");
            }

            return normalized;
        }

        private static IEnumerable<string> SplitDefines(string defines)
        {
            return (defines ?? string.Empty)
                .Split(DefineSeparators, StringSplitOptions.RemoveEmptyEntries)
                .Select(value => value.Trim())
                .Where(value => value.Length > 0);
        }
    }
}
