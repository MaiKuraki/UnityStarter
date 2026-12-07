using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Verifies the Player startup assembly list after HybridCLR and Unity have
    /// finished writing the build output.
    /// </summary>
    internal static class HybridCLRPlayerBuildArtifactValidation
    {
        internal const string ScriptingAssembliesFileName =
            "ScriptingAssemblies.json";
        internal const long MaximumScriptingAssembliesBytes =
            16L * 1024L * 1024L;

        private const string DebugFlag = "<color=cyan>[HybridCLR]</color>";
        private const string ManagedAssemblySuffix = ".dll";
        private const string PlayerBackupDirectoryMarker =
            "_BackUpThisFolder_ButDontShipItWithYourGame";

        internal static IReadOnlyList<string> Validate(
            BuildRequest buildRequest,
            HybridCLRBuildConfiguration configuration,
            string stagedOutputPath,
            IReadOnlyList<string> buildFilePaths)
        {
            if (buildRequest == null)
            {
                throw new ArgumentNullException(nameof(buildRequest));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            if (string.IsNullOrWhiteSpace(stagedOutputPath))
            {
                throw new ArgumentException(
                    "A staged Player output path is required.",
                    nameof(stagedOutputPath));
            }

            IReadOnlyList<string> configuredAssemblyNames =
                configuration.AssemblyNames;
            IReadOnlyList<string> activeAssemblyNames =
                configuration.GetActiveAssemblyNames(buildRequest);
            IReadOnlyList<string> activeAssemblies =
                NormalizeNames(activeAssemblyNames);
            IReadOnlyList<string> excludedAssemblies = NormalizeNames(
                configuredAssemblyNames
                    .Except(
                        activeAssemblyNames,
                        StringComparer.OrdinalIgnoreCase));
            if (activeAssemblies.Count == 0)
            {
                return new[]
                {
                    "No active HybridCLR assemblies are available for Player artifact validation."
                };
            }

            IReadOnlyList<string> manifests;
            try
            {
                manifests = FindScriptingAssembliesFiles(
                    buildRequest,
                    stagedOutputPath,
                    buildFilePaths);
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                return new[]
                {
                    "Failed to resolve the Player ScriptingAssemblies inventory: " +
                    exception.Message
                };
            }

            if (manifests.Count == 0)
            {
                if (!RequiresLooseScriptingAssemblies(buildRequest.Target))
                {
                    Debug.LogWarning(
                        $"{DebugFlag} Player target " +
                        $"'{buildRequest.Target}' does not expose " +
                        $"'{ScriptingAssembliesFileName}' as a staged loose " +
                        "file. Startup assembly validation was skipped.");
                    return Array.Empty<string>();
                }

                return new[]
                {
                    "The Player build completed, but its staged output does not " +
                    $"contain '{ScriptingAssembliesFileName}'. HybridCLR cannot " +
                    "verify the startup assembly inventory."
                };
            }

            var errors = new List<string>();
            for (int index = 0; index < manifests.Count; index++)
            {
                ValidateManifest(
                    manifests[index],
                    activeAssemblies,
                    excludedAssemblies,
                    errors);
            }

            if (errors.Count == 0)
            {
                Debug.Log(
                    $"{DebugFlag} Player startup assemblies verified. " +
                    $"Active=[{string.Join(", ", activeAssemblies)}], " +
                    $"Excluded=[{string.Join(", ", excludedAssemblies)}].");
            }

            return errors;
        }

        internal static IReadOnlyList<string> FindScriptingAssembliesFiles(
            BuildRequest buildRequest,
            string stagedOutputPath,
            IReadOnlyList<string> buildFilePaths)
        {
            string root = ResolveStagedOutputRoot(
                buildRequest,
                stagedOutputPath);
            var candidates = new HashSet<string>(
                Path.DirectorySeparatorChar == '\\'
                    ? StringComparer.OrdinalIgnoreCase
                    : StringComparer.Ordinal);
            if (buildFilePaths != null)
            {
                for (int index = 0; index < buildFilePaths.Count; index++)
                {
                    string path = buildFilePaths[index];
                    if (string.IsNullOrWhiteSpace(path))
                    {
                        continue;
                    }

                    string fullPath = Path.GetFullPath(
                        Path.IsPathRooted(path)
                            ? path
                            : Path.Combine(root, path));
                    if (IsMatchingManifest(root, fullPath))
                    {
                        candidates.Add(fullPath);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                string[] discovered = Directory.GetFiles(
                    root,
                    ScriptingAssembliesFileName,
                    SearchOption.AllDirectories);
                foreach (string path in discovered)
                {
                    string fullPath = Path.GetFullPath(path);
                    if (IsMatchingManifest(root, fullPath))
                    {
                        candidates.Add(fullPath);
                    }
                }
            }

            return candidates
                .OrderBy(path => path.Length)
                .ThenBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        private static string ResolveStagedOutputRoot(
            BuildRequest request,
            string stagedOutputPath)
        {
            string fullPath = Path.GetFullPath(stagedOutputPath);
            string root = request.OutputIsFolder
                ? fullPath
                : Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                throw new DirectoryNotFoundException(
                    $"The staged Player output root does not exist: " +
                    $"'{root ?? "<null>"}'.");
            }

            return Path.GetFullPath(root);
        }

        private static bool RequiresLooseScriptingAssemblies(
            UnityEditor.BuildTarget target)
        {
            return target == UnityEditor.BuildTarget.StandaloneWindows
                || target == UnityEditor.BuildTarget.StandaloneWindows64
                || target == UnityEditor.BuildTarget.StandaloneLinux64
                || target == UnityEditor.BuildTarget.StandaloneOSX;
        }

        private static bool IsMatchingManifest(
            string root,
            string fullPath)
        {
            if (!string.Equals(
                    Path.GetFileName(fullPath),
                    ScriptingAssembliesFileName,
                    StringComparison.OrdinalIgnoreCase)
                || !File.Exists(fullPath)
                || fullPath.IndexOf(
                    PlayerBackupDirectoryMarker,
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            StringComparison comparison =
                Path.DirectorySeparatorChar == '\\'
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;
            string rootPrefix = root.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(rootPrefix, comparison);
        }

        private static void ValidateManifest(
            string path,
            IReadOnlyList<string> activeAssemblies,
            IReadOnlyList<string> excludedAssemblies,
            ICollection<string> errors)
        {
            FileInfo file = new FileInfo(path);
            if (file.Length > MaximumScriptingAssembliesBytes)
            {
                errors.Add(
                    $"Player ScriptingAssemblies inventory is larger than " +
                    $"{MaximumScriptingAssembliesBytes} bytes: '{path}'.");
                return;
            }

            ScriptingAssembliesDocument document;
            try
            {
                document = JsonUtility.FromJson<ScriptingAssembliesDocument>(
                    File.ReadAllText(path));
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                errors.Add(
                    $"Failed to read Player ScriptingAssemblies inventory " +
                    $"'{path}': {exception.Message}");
                return;
            }

            if (document?.names == null)
            {
                errors.Add(
                    $"Player ScriptingAssemblies inventory has no names array: " +
                    $"'{path}'.");
                return;
            }

            IReadOnlyList<string> actualAssemblies = NormalizeNames(
                document.names);
            var actual = new HashSet<string>(
                actualAssemblies,
                StringComparer.OrdinalIgnoreCase);
            var expected = new HashSet<string>(
                activeAssemblies,
                StringComparer.OrdinalIgnoreCase);
            var excluded = new HashSet<string>(
                excludedAssemblies,
                StringComparer.OrdinalIgnoreCase);

            string[] missing = expected
                .Where(name => !actual.Contains(name))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (missing.Length > 0)
            {
                errors.Add(
                    "Player ScriptingAssemblies inventory is missing active " +
                    $"HybridCLR assemblies '{path}': " +
                    $"{string.Join(", ", missing)}.");
            }

            string[] leaked = actual
                .Where(excluded.Contains)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (leaked.Length > 0)
            {
                errors.Add(
                    "Player ScriptingAssemblies inventory contains assemblies " +
                    "excluded by HybridCLR capability gates " +
                    $"'{path}': {string.Join(", ", leaked)}. " +
                    "Exclude the corresponding asmdef from Player compilation " +
                    "with a define constraint before publishing.");
            }
        }

        private static IReadOnlyList<string> NormalizeNames(
            IEnumerable<string> names)
        {
            if (names == null)
            {
                return Array.Empty<string>();
            }

            return names
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name =>
                {
                    string normalized = name.Trim();
                    return normalized.EndsWith(
                            ManagedAssemblySuffix,
                            StringComparison.OrdinalIgnoreCase)
                        ? normalized.Substring(
                            0,
                            normalized.Length - ManagedAssemblySuffix.Length)
                        : normalized;
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        [Serializable]
        private sealed class ScriptingAssembliesDocument
        {
            public string[] names;
        }
    }
}
