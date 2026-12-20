using System;
using System.IO;
using System.Text;

namespace CycloneGames.Analyzers
{
    internal static class CycloneGamesPackageIdentity
    {
        internal const string PackageNamePrefix = "com.cyclone-games.";
        private const string PackageManifestFileName = "package.json";
        private const long MAX_PACKAGE_MANIFEST_BYTES = 64 * 1024;
        private const int MAX_JSON_DEPTH = 32;
        private const int MAX_CACHE_ENTRIES = 256;

        private static readonly StringComparer PathComparer =
            Path.DirectorySeparatorChar == '\\'
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;
        private static readonly object CacheGate = new object();
        private static readonly System.Collections.Generic.Dictionary<string, bool> PackageRootCache =
            new System.Collections.Generic.Dictionary<string, bool>(PathComparer);
        private static readonly System.Collections.Generic.Queue<string> PackageRootCacheOrder =
            new System.Collections.Generic.Queue<string>();

        internal static bool IsGovernedPackageName(string? packageName)
        {
            return !string.IsNullOrEmpty(packageName) &&
                   packageName!.Length > PackageNamePrefix.Length &&
                   packageName.StartsWith(PackageNamePrefix, StringComparison.Ordinal);
        }

        internal static bool HasPackageManifest(string packageRoot)
        {
            try
            {
                string manifestPath = Path.Combine(packageRoot, PackageManifestFileName);
                var manifest = new FileInfo(manifestPath);
                return manifest.Exists &&
                       (manifest.Attributes & (FileAttributes.Directory |
                                               FileAttributes.ReparsePoint |
                                               FileAttributes.Device)) == 0;
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is System.Security.SecurityException ||
                exception is NotSupportedException ||
                exception is ArgumentException)
            {
                return false;
            }
        }

        internal static bool IsGovernedPackageRoot(string packageRoot)
        {
            if (string.IsNullOrEmpty(packageRoot))
            {
                return false;
            }

            string normalized = NormalizePath(packageRoot);
            lock (CacheGate)
            {
                if (PackageRootCache.TryGetValue(normalized, out bool cached))
                {
                    return cached;
                }
            }

            bool governed = ReadGovernedPackageRoot(normalized);
            lock (CacheGate)
            {
                if (PackageRootCache.TryGetValue(normalized, out bool cached))
                {
                    return cached;
                }

                while (PackageRootCache.Count >= MAX_CACHE_ENTRIES)
                {
                    string expired = PackageRootCacheOrder.Dequeue();
                    PackageRootCache.Remove(expired);
                }

                PackageRootCache[normalized] = governed;
                PackageRootCacheOrder.Enqueue(normalized);
                return governed;
            }
        }

        private static bool ReadGovernedPackageRoot(string packageRoot)
        {
            try
            {
                string manifestPath = Path.Combine(packageRoot, PackageManifestFileName);
                var manifest = new FileInfo(manifestPath);
                if (!manifest.Exists ||
                    (manifest.Attributes & (FileAttributes.Directory |
                                            FileAttributes.ReparsePoint |
                                            FileAttributes.Device)) != 0 ||
                    manifest.Length <= 0 ||
                    manifest.Length > MAX_PACKAGE_MANIFEST_BYTES)
                {
                    return false;
                }

                string text = File.ReadAllText(manifest.FullName, Encoding.UTF8);
                return IsGovernedPackageName(ReadTopLevelString(text, "name"));
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is System.Security.SecurityException ||
                exception is NotSupportedException ||
                exception is ArgumentException)
            {
                return false;
            }
        }

        private static string NormalizePath(string path)
        {
            string normalized = path.Replace('\\', '/');
            while (normalized.Length > 1 && normalized[normalized.Length - 1] == '/')
            {
                normalized = normalized.Substring(0, normalized.Length - 1);
            }

            return normalized;
        }

        // Bounded top-level scan; avoids a JSON dependency in the Unity analyzer build.
        private static string? ReadTopLevelString(string text, string propertyName)
        {
            int index = 0;
            SkipWhitespace(text, ref index);
            if (index >= text.Length || text[index] != '{')
            {
                return null;
            }

            index++;
            while (index < text.Length)
            {
                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] == '}')
                {
                    return null;
                }

                if (text[index] != '"')
                {
                    return null;
                }

                string? key = ReadJsonString(text, ref index);
                if (key == null)
                {
                    return null;
                }

                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != ':')
                {
                    return null;
                }

                index++;
                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    return null;
                }

                if (string.Equals(key, propertyName, StringComparison.Ordinal))
                {
                    return text[index] == '"' ? ReadJsonString(text, ref index) : null;
                }

                if (!SkipJsonValue(text, ref index, 0))
                {
                    return null;
                }

                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    return null;
                }

                if (text[index] == ',')
                {
                    index++;
                    continue;
                }

                return null;
            }

            return null;
        }

        private static string? ReadJsonString(string text, ref int index)
        {
            if (index >= text.Length || text[index] != '"')
            {
                return null;
            }

            index++;
            int start = index;
            while (index < text.Length)
            {
                char current = text[index];
                if (current == '"')
                {
                    string value = text.Substring(start, index - start);
                    index++;
                    return value;
                }

                if (current == '\\')
                {
                    index += 2;
                    continue;
                }

                if (current < 0x20)
                {
                    return null;
                }

                index++;
            }

            return null;
        }

        private static bool SkipJsonValue(string text, ref int index, int depth)
        {
            if (depth > MAX_JSON_DEPTH || index >= text.Length)
            {
                return false;
            }

            char current = text[index];
            if (current == '"')
            {
                return ReadJsonString(text, ref index) != null;
            }

            if (current == '{' || current == '[')
            {
                char closing = current == '{' ? '}' : ']';
                index++;
                SkipWhitespace(text, ref index);
                if (index < text.Length && text[index] == closing)
                {
                    index++;
                    return true;
                }

                while (index < text.Length)
                {
                    SkipWhitespace(text, ref index);
                    if (current == '{')
                    {
                        if (index >= text.Length || text[index] != '"' ||
                            ReadJsonString(text, ref index) == null)
                        {
                            return false;
                        }

                        SkipWhitespace(text, ref index);
                        if (index >= text.Length || text[index] != ':')
                        {
                            return false;
                        }

                        index++;
                        SkipWhitespace(text, ref index);
                    }

                    if (!SkipJsonValue(text, ref index, depth + 1))
                    {
                        return false;
                    }

                    SkipWhitespace(text, ref index);
                    if (index >= text.Length)
                    {
                        return false;
                    }

                    if (text[index] == ',')
                    {
                        index++;
                        continue;
                    }

                    if (text[index] == closing)
                    {
                        index++;
                        return true;
                    }

                    return false;
                }

                return false;
            }

            int literalStart = index;
            while (index < text.Length)
            {
                char c = text[index];
                if (c == ',' || c == '}' || c == ']' ||
                    char.IsWhiteSpace(c))
                {
                    break;
                }

                index++;
            }

            return index > literalStart;
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }
        }
    }
}
