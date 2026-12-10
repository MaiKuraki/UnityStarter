using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Keeps host-specific absolute paths out of published build evidence. Result
    /// manifests and evidence logs leave the machine that produced them, so paths
    /// are rewritten to project-relative form before they are serialized.
    /// </summary>
    internal static class BuildEvidenceRedactionPolicy
    {
        internal const string ProjectPlaceholder = "<project>";
        internal const string ExternalPrefix = "<external>/";
        internal const string AbsolutePlaceholder = "<absolute>";

        private const int ExternalDigestLength = 16;
        private const int MaximumTextReplacements = 64;

        // Best-effort tokenizer: stops at whitespace and the delimiters that
        // separate paths in exception text. Over-redaction is preferred to a leak.
        private static readonly Regex AbsolutePathToken = new Regex(
            @"(?:[A-Za-z]:[\\/]|\\\\[^\\/\s]+[\\/])[^\s""',;)]*",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Returns a portable evidence path. Absolute paths inside the project
        /// become project-relative; paths outside it become an opaque digest so
        /// evidence never carries a host layout it cannot describe portably.
        /// </summary>
        internal static string ToEvidencePath(string projectRoot, string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return path;
            }

            if (!Path.IsPathRooted(path))
            {
                return path.Replace('\\', '/');
            }

            string root = NormalizeRoot(projectRoot);
            if (root.Length == 0)
            {
                return ExternalPrefix + ComputePathDigest(path);
            }

            string full = Path.GetFullPath(path);
            if (string.Equals(full, root, PathComparison))
            {
                return ".";
            }

            string prefix = root.EndsWith(
                Path.DirectorySeparatorChar.ToString(),
                StringComparison.Ordinal)
                ? root
                : root + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, PathComparison))
            {
                return full.Substring(prefix.Length).Replace('\\', '/');
            }

            return ExternalPrefix + ComputePathDigest(full);
        }

        /// <summary>
        /// Rewrites absolute paths inside free-form diagnostic text. Used for
        /// failure text, step messages, provider errors and evidence log lines.
        /// </summary>
        internal static string RedactText(string projectRoot, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            string result = text;
            string root = NormalizeRoot(projectRoot);
            if (root.Length > 0)
            {
                result = ReplaceRoot(result, root);
                result = ReplaceRoot(
                    result,
                    root.Replace(Path.DirectorySeparatorChar, '/'));
            }

            return AbsolutePathToken.Replace(result, AbsolutePlaceholder);
        }

        internal static string[] RedactTexts(string projectRoot, string[] values)
        {
            if (values == null || values.Length == 0)
            {
                return values;
            }

            var redacted = new string[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                redacted[index] = RedactText(projectRoot, values[index]);
            }

            return redacted;
        }

        internal static void RedactManifest(
            BuildResultManifestFormat.Document document,
            string projectRoot)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            document.buildRoot = ToEvidencePath(projectRoot, document.buildRoot);
            document.outputPath = ToEvidencePath(projectRoot, document.outputPath);
            document.outputDirectory =
                ToEvidencePath(projectRoot, document.outputDirectory);
            document.versionInfoAssetPath =
                ToEvidencePath(projectRoot, document.versionInfoAssetPath);
            document.failure = RedactText(projectRoot, document.failure);
            document.nonFatalFailures =
                RedactTexts(projectRoot, document.nonFatalFailures);
            RedactStepEntries(document.steps, projectRoot);

            if (document.baseline != null)
            {
                for (int index = 0; index < document.baseline.Length; index++)
                {
                    BuildResultManifestFormat.BaselineEntry entry =
                        document.baseline[index];
                    if (entry != null)
                    {
                        entry.reason = RedactText(projectRoot, entry.reason);
                    }
                }
            }

            if (document.recipeInvocations != null)
            {
                for (int index = 0; index < document.recipeInvocations.Length; index++)
                {
                    BuildResultManifestFormat.RecipeInvocationEntry entry =
                        document.recipeInvocations[index];
                    if (entry != null)
                    {
                        entry.validationError =
                            RedactText(projectRoot, entry.validationError);
                    }
                }
            }

            if (document.integrations != null)
            {
                for (int index = 0; index < document.integrations.Length; index++)
                {
                    BuildResultManifestFormat.IntegrationCompatibilityEntry entry =
                        document.integrations[index];
                    if (entry != null)
                    {
                        entry.reason = RedactText(projectRoot, entry.reason);
                    }
                }
            }

            RedactContentEntries(document.content, projectRoot);
        }

        internal static void RedactStepEntries(
            BuildResultManifestFormat.StepEntry[] entries,
            string projectRoot)
        {
            if (entries == null)
            {
                return;
            }

            for (int index = 0; index < entries.Length; index++)
            {
                BuildResultManifestFormat.StepEntry entry = entries[index];
                if (entry != null)
                {
                    entry.message = RedactText(projectRoot, entry.message);
                }
            }
        }

        internal static void RedactContentEntries(
            BuildResultManifestFormat.ContentEntry[] entries,
            string projectRoot)
        {
            if (entries == null)
            {
                return;
            }

            for (int index = 0; index < entries.Length; index++)
            {
                BuildResultManifestFormat.ContentEntry entry = entries[index];
                if (entry == null)
                {
                    continue;
                }

                entry.errorInfo = RedactText(projectRoot, entry.errorInfo);
                entry.errorStack = RedactText(projectRoot, entry.errorStack);
                entry.warnings = RedactTexts(projectRoot, entry.warnings);
                entry.outputPackageDirectory =
                    ToEvidencePath(projectRoot, entry.outputPackageDirectory);
                entry.bundledPackageDirectory =
                    ToEvidencePath(projectRoot, entry.bundledPackageDirectory);
                entry.reportPath = ToEvidencePath(projectRoot, entry.reportPath);
                if (entry.artifacts != null)
                {
                    var artifacts = new string[entry.artifacts.Length];
                    for (int artifactIndex = 0;
                         artifactIndex < entry.artifacts.Length;
                         artifactIndex++)
                    {
                        artifacts[artifactIndex] = ToEvidencePath(
                            projectRoot,
                            entry.artifacts[artifactIndex]);
                    }

                    entry.artifacts = artifacts;
                }
            }
        }

        private static string ReplaceRoot(string text, string root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return text;
            }

            int index = text.IndexOf(root, StringComparison.OrdinalIgnoreCase);
            for (int replacement = 0;
                 index >= 0 && replacement < MaximumTextReplacements;
                 replacement++)
            {
                text = text.Substring(0, index)
                       + ProjectPlaceholder
                       + text.Substring(index + root.Length);
                index = text.IndexOf(
                    root,
                    index + ProjectPlaceholder.Length,
                    StringComparison.OrdinalIgnoreCase);
            }

            return text;
        }

        private static string NormalizeRoot(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                return string.Empty;
            }

            string fullPath = Path.GetFullPath(projectRoot);
            string volumeRoot = Path.GetPathRoot(fullPath) ?? string.Empty;
            return fullPath.Length > volumeRoot.Length
                ? fullPath.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
                : fullPath;
        }

        private static string ComputePathDigest(string path)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(
                    Encoding.UTF8.GetBytes(Path.GetFullPath(path)));
                const string alphabet = "0123456789abcdef";
                var characters = new char[ExternalDigestLength];
                for (int index = 0; index < ExternalDigestLength / 2; index++)
                {
                    characters[index * 2] = alphabet[hash[index] >> 4];
                    characters[index * 2 + 1] = alphabet[hash[index] & 0x0F];
                }

                return new string(characters);
            }
        }

        private static StringComparison PathComparison =>
            Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
    }
}
