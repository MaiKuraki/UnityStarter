using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace CycloneGames.Analyzers
{
    /// <summary>
    /// Bounds analyzer diagnostics to source owned by the verified Unity project or by an embedded
    /// package whose <c>package.json</c> declares a governed package name.
    /// </summary>
    internal static class AnalyzerSourceScope
    {
        private sealed class CachedOwnership
        {
            internal CachedOwnership(bool isRepositoryOwned, bool isNonProductionRuntimePath)
            {
                IsRepositoryOwned = isRepositoryOwned;
                IsNonProductionRuntimePath = isNonProductionRuntimePath;
            }

            internal bool IsRepositoryOwned { get; }

            internal bool IsNonProductionRuntimePath { get; }
        }

        private const int MAX_PROJECT_ROOT_CACHE_ENTRIES = 32;
        private const int MAX_PROJECT_ROOT_ASCENT = 64;
        private const long MAX_PROJECT_VERSION_BYTES = 16 * 1024;
        private const string PROJECT_VERSION_MARKER = "m_EditorVersion:";
        private const string ASSETS_DIRECTORY = "Assets/";
        private const string PACKAGES_DIRECTORY = "Packages/";

        private const string EDITOR_SEGMENT = "/Editor/";
        private const string TESTS_SEGMENT = "/Tests/";
        private const string SAMPLES_SEGMENT = "/Samples/";
        private const string SAMPLE_SEGMENT = "/Sample/";

        private static readonly ConditionalWeakTable<SyntaxTree, CachedOwnership>
            OwnershipBySyntaxTree = new ConditionalWeakTable<SyntaxTree, CachedOwnership>();
        private static readonly ConditionalWeakTable<SyntaxTree, CachedOwnership>.CreateValueCallback
            CreateCachedOwnershipCallback = CreateCachedOwnership;
        private static readonly StringComparison FileSystemPathComparison =
            GetPathComparison();
        private static readonly object ProjectRootCacheGate = new object();
        private static readonly Dictionary<string, bool> ProjectRootCache =
            new Dictionary<string, bool>(GetPathComparer());
        private static readonly Queue<string> ProjectRootCacheOrder = new Queue<string>();

        internal static bool IsRepositoryOwned(SyntaxTree syntaxTree)
        {
            if (syntaxTree == null)
            {
                return false;
            }

            return OwnershipBySyntaxTree
                .GetValue(syntaxTree, CreateCachedOwnershipCallback)
                .IsRepositoryOwned;
        }

        internal static bool IsNonProductionRuntimePath(SyntaxTree syntaxTree)
        {
            if (syntaxTree == null)
            {
                return false;
            }

            return OwnershipBySyntaxTree
                .GetValue(syntaxTree, CreateCachedOwnershipCallback)
                .IsNonProductionRuntimePath;
        }

        internal static bool IsNonProductionRuntimePath(string? filePath)
        {
            return IsNonProductionRuntimePath(filePath, FileSystemPathComparison);
        }

        internal static bool IsNonProductionRuntimePath(
            string? filePath,
            StringComparison pathComparison)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            string slashPath = filePath!.Replace('\\', '/');
            return slashPath.IndexOf(EDITOR_SEGMENT, pathComparison) >= 0 ||
                   slashPath.IndexOf(TESTS_SEGMENT, pathComparison) >= 0 ||
                   slashPath.IndexOf(SAMPLES_SEGMENT, pathComparison) >= 0 ||
                   slashPath.IndexOf(SAMPLE_SEGMENT, pathComparison) >= 0;
        }

        internal static bool IsRepositoryOwned(string? filePath)
        {
            return IsRepositoryOwned(filePath, Environment.CurrentDirectory);
        }

        internal static bool IsRepositoryOwned(
            string? filePath,
            string? relativeBaseDirectory)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return true;
            }

            return TryResolveFullPath(filePath!, relativeBaseDirectory, out string normalizedFullPath) &&
                   IsOwnedProjectSource(normalizedFullPath);
        }

        internal static bool IsCanonicalRelativeSourcePath(string slashPath)
        {
            if (string.IsNullOrEmpty(slashPath) ||
                slashPath.EndsWith("/", StringComparison.Ordinal) ||
                slashPath.IndexOf('/') <= 0)
            {
                return false;
            }

            string[] segments = slashPath.Split('/');
            for (int index = 0; index < segments.Length; index++)
            {
                if (segments[index].Length == 0 ||
                    string.Equals(segments[index], ".", StringComparison.Ordinal) ||
                    string.Equals(segments[index], "..", StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool IsCycloneGamesFrameworkSource(string? filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            if (!TryResolveFullPath(filePath!, Environment.CurrentDirectory, out string normalizedFullPath) ||
                !TryFindProjectRoot(normalizedFullPath, out string projectRoot, out string projectRelativePath) ||
                !IsProjectSourceTree(projectRelativePath))
            {
                return false;
            }

            string? packageRoot = FindEnclosingPackageRoot(normalizedFullPath, projectRoot);
            return packageRoot != null && CycloneGamesPackageIdentity.IsGovernedPackageRoot(packageRoot);
        }

        private static bool IsOwnedProjectSource(string normalizedFullPath)
        {
            if (!TryFindProjectRoot(
                    normalizedFullPath,
                    out string projectRoot,
                    out string projectRelativePath) ||
                !IsProjectSourceTree(projectRelativePath))
            {
                return false;
            }

            string? packageRoot = FindEnclosingPackageRoot(normalizedFullPath, projectRoot);
            if (packageRoot != null)
            {
                return CycloneGamesPackageIdentity.IsGovernedPackageRoot(packageRoot);
            }

            return projectRelativePath.StartsWith(ASSETS_DIRECTORY, FileSystemPathComparison);
        }

        private static bool IsProjectSourceTree(string projectRelativePath)
        {
            return projectRelativePath.StartsWith(ASSETS_DIRECTORY, FileSystemPathComparison) ||
                   projectRelativePath.StartsWith(PACKAGES_DIRECTORY, FileSystemPathComparison);
        }

        private static bool TryResolveFullPath(
            string filePath,
            string? relativeBaseDirectory,
            out string normalizedFullPath)
        {
            string slashPath = filePath.Replace('\\', '/');
            string pathForResolution = filePath;
            if (!Path.IsPathRooted(filePath))
            {
                if (!IsCanonicalRelativeSourcePath(slashPath) ||
                    string.IsNullOrEmpty(relativeBaseDirectory) ||
                    !Path.IsPathRooted(relativeBaseDirectory))
                {
                    normalizedFullPath = string.Empty;
                    return false;
                }

                pathForResolution = Path.Combine(relativeBaseDirectory!, filePath);
            }

            try
            {
                normalizedFullPath = Path.GetFullPath(pathForResolution).Replace('\\', '/');
                return true;
            }
            catch (Exception exception) when (
                exception is ArgumentException ||
                exception is NotSupportedException ||
                exception is PathTooLongException ||
                exception is System.Security.SecurityException)
            {
                normalizedFullPath = string.Empty;
                return false;
            }
        }

        private static bool TryFindProjectRoot(
            string normalizedFullPath,
            out string projectRoot,
            out string projectRelativePath)
        {
            string directory = GetDirectoryPath(normalizedFullPath);
            for (int depth = 0;
                 depth < MAX_PROJECT_ROOT_ASCENT && !string.IsNullOrEmpty(directory);
                 depth++)
            {
                if (HasVerifiedUnityProjectMarker(directory))
                {
                    string prefix = directory.EndsWith("/", StringComparison.Ordinal)
                        ? directory
                        : directory + "/";
                    if (!normalizedFullPath.StartsWith(prefix, FileSystemPathComparison))
                    {
                        break;
                    }

                    projectRoot = directory;
                    projectRelativePath = normalizedFullPath.Substring(prefix.Length);
                    return true;
                }

                string parent = GetParentDirectory(directory);
                if (string.IsNullOrEmpty(parent) ||
                    string.Equals(parent, directory, FileSystemPathComparison))
                {
                    break;
                }

                directory = parent;
            }

            projectRoot = string.Empty;
            projectRelativePath = string.Empty;
            return false;
        }

        private static string? FindEnclosingPackageRoot(string normalizedFullPath, string projectRoot)
        {
            string directory = GetDirectoryPath(normalizedFullPath);
            while (!string.IsNullOrEmpty(directory) &&
                   !string.Equals(directory, projectRoot, FileSystemPathComparison))
            {
                if (CycloneGamesPackageIdentity.HasPackageManifest(directory))
                {
                    return directory;
                }

                string parent = GetParentDirectory(directory);
                if (string.IsNullOrEmpty(parent) ||
                    string.Equals(parent, directory, FileSystemPathComparison))
                {
                    break;
                }

                directory = parent;
            }

            return null;
        }

        private static string GetDirectoryPath(string normalizedFullPath)
        {
            int slash = normalizedFullPath.LastIndexOf('/');
            if (slash < 0)
            {
                return string.Empty;
            }

            return slash == 0 ? "/" : normalizedFullPath.Substring(0, slash);
        }

        private static string GetParentDirectory(string directory)
        {
            if (directory.Length <= 1)
            {
                return string.Empty;
            }

            int slash = directory.LastIndexOf('/');
            if (slash < 0)
            {
                return string.Empty;
            }

            if (slash == 0)
            {
                return "/";
            }

            string parent = directory.Substring(0, slash);
            if (parent.Length == 2 && parent[1] == ':')
            {
                return parent + "/";
            }

            return parent;
        }

        private static bool HasVerifiedUnityProjectMarker(string projectRoot)
        {
            string canonicalRoot;
            try
            {
                canonicalRoot = Path.GetFullPath(projectRoot);
            }
            catch (Exception exception) when (
                exception is ArgumentException ||
                exception is NotSupportedException ||
                exception is PathTooLongException ||
                exception is System.Security.SecurityException)
            {
                return false;
            }

            lock (ProjectRootCacheGate)
            {
                if (ProjectRootCache.TryGetValue(canonicalRoot, out bool cached))
                {
                    return cached;
                }
            }

            bool verified = VerifyUnityProjectMarker(canonicalRoot);
            lock (ProjectRootCacheGate)
            {
                if (ProjectRootCache.TryGetValue(canonicalRoot, out bool cached))
                {
                    return cached;
                }

                while (ProjectRootCache.Count >= MAX_PROJECT_ROOT_CACHE_ENTRIES)
                {
                    string expiredRoot = ProjectRootCacheOrder.Dequeue();
                    ProjectRootCache.Remove(expiredRoot);
                }

                ProjectRootCache.Add(canonicalRoot, verified);
                ProjectRootCacheOrder.Enqueue(canonicalRoot);
                return verified;
            }
        }

        private static bool VerifyUnityProjectMarker(string projectRoot)
        {
            try
            {
                string markerPath = Path.Combine(
                    projectRoot,
                    "ProjectSettings",
                    "ProjectVersion.txt");
                var marker = new FileInfo(markerPath);
                if (!marker.Exists ||
                    (marker.Attributes & (FileAttributes.Directory |
                                          FileAttributes.ReparsePoint |
                                          FileAttributes.Device)) != 0 ||
                    marker.Length <= 0 ||
                    marker.Length > MAX_PROJECT_VERSION_BYTES)
                {
                    return false;
                }

                string contents = File.ReadAllText(marker.FullName);
                return contents.IndexOf(
                           PROJECT_VERSION_MARKER,
                           StringComparison.Ordinal) >= 0;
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

        private static CachedOwnership CreateCachedOwnership(SyntaxTree syntaxTree)
        {
            string filePath = syntaxTree.FilePath;
            return new CachedOwnership(
                IsRepositoryOwned(filePath),
                IsNonProductionRuntimePath(filePath));
        }

        private static StringComparer GetPathComparer()
        {
            return Path.DirectorySeparatorChar == '\\'
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;
        }

        private static StringComparison GetPathComparison()
        {
            return Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        }
    }
}
