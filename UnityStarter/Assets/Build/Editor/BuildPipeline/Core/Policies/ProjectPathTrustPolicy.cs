using System;
using System.IO;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Single implementation of the reparse-point rejection used by every
    /// trusted-root check. A symbolic link or junction below a trusted root can
    /// point anywhere, so it is rejected before a caller resolves a target.
    /// </summary>
    internal static class ProjectPathTrustPolicy
    {
        /// <summary>
        /// Returns the first existing path between <paramref name="anchor"/> and
        /// <paramref name="target"/> that is a reparse point, or null when the
        /// chain is real. Missing segments are skipped: the walk starts at the
        /// deepest existing parent, so a not-yet-created output directory is
        /// still checked against its existing ancestors.
        /// </summary>
        internal static string FindReparsePoint(
            string anchor,
            string target,
            bool includeAnchor)
        {
            string normalizedAnchor = NormalizeDirectory(anchor);
            string normalizedTarget = Path.GetFullPath(target);
            string current = Directory.Exists(normalizedTarget)
                             || File.Exists(normalizedTarget)
                ? normalizedTarget
                : Path.GetDirectoryName(normalizedTarget);
            while (!string.IsNullOrEmpty(current)
                   && (PathsEqual(current, normalizedAnchor)
                       || IsStrictDescendant(normalizedAnchor, current)))
            {
                bool isAnchor = PathsEqual(current, normalizedAnchor);
                if ((includeAnchor || !isAnchor)
                    && (Directory.Exists(current) || File.Exists(current))
                    && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                {
                    return current;
                }

                if (isAnchor)
                {
                    return null;
                }

                current = Path.GetDirectoryName(current);
            }

            // The caller verifies containment first, so this means a broken chain.
            return null;
        }

        internal static void RejectReparsePoint(string path, string label)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException(
                    $"{label} cannot be a symbolic link or reparse point: '{path}'.");
            }
        }

        internal static string NormalizeDirectory(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string root = Path.GetPathRoot(fullPath);
            if (!string.IsNullOrEmpty(root)
                && string.Equals(fullPath, root, PathComparison))
            {
                return root;
            }

            return fullPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
        }

        internal static bool PathsEqual(string first, string second)
        {
            return string.Equals(
                NormalizeDirectory(first),
                NormalizeDirectory(second),
                PathComparison);
        }

        internal static bool IsStrictDescendant(string root, string candidate)
        {
            string normalizedRoot = NormalizeDirectory(root);
            string prefix = normalizedRoot.EndsWith(
                Path.DirectorySeparatorChar.ToString(),
                StringComparison.Ordinal)
                ? normalizedRoot
                : normalizedRoot + Path.DirectorySeparatorChar;
            return Path.GetFullPath(candidate).StartsWith(prefix, PathComparison);
        }

        internal static StringComparison PathComparison =>
            Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
    }
}
