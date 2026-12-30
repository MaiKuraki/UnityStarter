using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CycloneGames.Logging;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor
{
    internal readonly struct UIPrefabTemplateViolation
    {
        public UIPrefabTemplateViolation(string assetPath, string templatePath, string templateGuid)
        {
            AssetPath = assetPath ?? string.Empty;
            TemplatePath = templatePath ?? string.Empty;
            TemplateGuid = templateGuid ?? string.Empty;
        }

        public string AssetPath { get; }

        public string TemplatePath { get; }

        public string TemplateGuid { get; }
    }

    public static class UIPrefabTemplateReferenceGuard
    {
        internal const string PackageId = "com.cyclone-games.ui-framework";
        internal const string TemplateFolderRelativePath = "Editor/Templates";
        private static readonly LogChannel Log = UIFrameworkEditorLog.Channel;
        private const int GuidLength = 32;
        private const int ScanBufferSize = 16384;
        private const int MaxMetaBytes = 1024 * 1024;
        private const long MaxSerializedBytes = 512L * 1024 * 1024;
        private const string MenuPath =
            "Tools/CycloneGames/UI Framework/Validate Prefab Template References";

        [MenuItem(MenuPath)]
        public static void ValidateFromMenu()
        {
            var violations = new List<UIPrefabTemplateViolation>();
            CollectProjectViolations(violations);
            if (violations.Count == 0)
            {
                Log.Info("[UIFramework] Prefab template reference validation passed: 0 direct template references.");
                return;
            }

            string diagnostics = FormatDiagnostics(violations);
            for (int index = 0; index < violations.Count; index++)
            {
                Log.Error(FormatViolation(violations[index]));
            }

            EditorUtility.DisplayDialog("UIFramework Prefab Template Guard", diagnostics, "OK");
        }

        public static void ValidateFromCommandLine()
        {
            var violations = new List<UIPrefabTemplateViolation>();
            CollectProjectViolations(violations);
            if (violations.Count > 0)
            {
                throw new BuildFailedException(FormatDiagnostics(violations));
            }

            Log.Info("[UIFramework] Prefab template reference validation passed: 0 direct template references.");
        }

        internal static bool TryResolveTemplateFolder(
            out string templateAssetFolder,
            out string templatePhysicalFolder)
        {
            templateAssetFolder = string.Empty;
            templatePhysicalFolder = string.Empty;
            UnityEditor.PackageManager.PackageInfo[] packages =
                UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
            for (int index = 0; index < packages.Length; index++)
            {
                UnityEditor.PackageManager.PackageInfo package = packages[index];
                if (!string.Equals(package.name, PackageId, StringComparison.Ordinal))
                {
                    continue;
                }

                string assetRoot = NormalizePath(package.assetPath).TrimEnd('/');
                string physicalRoot = NormalizePath(package.resolvedPath).TrimEnd('/');
                string candidatePhysical = physicalRoot + "/" + TemplateFolderRelativePath;
                if (!Directory.Exists(candidatePhysical))
                {
                    return false;
                }

                templateAssetFolder = assetRoot + "/" + TemplateFolderRelativePath;
                templatePhysicalFolder = candidatePhysical;
                return true;
            }

            return false;
        }

        internal static Dictionary<string, string> CollectTemplateGuids(
            string templateAssetFolder,
            string templatePhysicalFolder)
        {
            var templates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string root = NormalizePath(templatePhysicalFolder).TrimEnd('/');
            string assetRoot = NormalizePath(templateAssetFolder).TrimEnd('/');
            foreach (string metaPath in Directory.EnumerateFiles(root, "*.prefab.meta", SearchOption.AllDirectories))
            {
                string guid = ReadMetaGuid(metaPath);
                if (string.IsNullOrEmpty(guid))
                {
                    throw new BuildFailedException($"Invalid template GUID in '{metaPath}'.");
                }

                string normalizedMeta = NormalizePath(metaPath);
                if (!normalizedMeta.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string relativeMeta = normalizedMeta.Substring(root.Length + 1);
                string relativePrefab = relativeMeta.Substring(0, relativeMeta.Length - ".meta".Length);
                templates[guid] = assetRoot + "/" + relativePrefab;
            }

            return templates;
        }

        internal static void FindViolationsInText(
            string assetPath,
            string text,
            IReadOnlyDictionary<string, string> templateGuids,
            List<UIPrefabTemplateViolation> violations)
        {
            if (string.IsNullOrEmpty(text) || templateGuids == null || violations == null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> pair in templateGuids)
            {
                if (text.IndexOf(pair.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    violations.Add(new UIPrefabTemplateViolation(assetPath, pair.Value, pair.Key));
                }
            }
        }

        internal static void CollectProjectViolations(List<UIPrefabTemplateViolation> violations)
        {
            if (violations == null)
            {
                return;
            }

            if (!TryResolveTemplateFolder(out string templateAssetFolder, out string templatePhysicalFolder))
            {
                throw new BuildFailedException("UIFramework template folder could not be resolved.");
            }

            Dictionary<string, string> templateGuids =
                CollectTemplateGuids(templateAssetFolder, templatePhysicalFolder);
            if (templateGuids.Count == 0)
            {
                throw new BuildFailedException("No UIFramework template GUIDs were found.");
            }

            string assetsRoot = NormalizePath(Application.dataPath).TrimEnd('/');
            string packagePhysicalRoot = templatePhysicalFolder.Substring(
                0,
                templatePhysicalFolder.Length - TemplateFolderRelativePath.Length - 1);
            string packagePrefix = packagePhysicalRoot + "/";
            var buffer = new char[ScanBufferSize];
            foreach (string file in Directory.EnumerateFiles(assetsRoot, "*", SearchOption.AllDirectories))
            {
                string normalized = NormalizePath(file);
                if (!IsSerializedAssetPath(normalized))
                {
                    continue;
                }

                if (normalized.StartsWith(packagePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string assetPath = "Assets" + normalized.Substring(assetsRoot.Length);
                ScanFile(normalized, assetPath, templateGuids, violations, buffer, false);
            }
        }

        internal static void ValidateImportedAssets(string[] assetPaths)
        {
            if (assetPaths == null || assetPaths.Length == 0)
            {
                return;
            }

            if (!TryResolveTemplateFolder(out string templateAssetFolder, out string templatePhysicalFolder))
            {
                return;
            }

            Dictionary<string, string> templateGuids =
                CollectTemplateGuids(templateAssetFolder, templatePhysicalFolder);
            if (templateGuids.Count == 0)
            {
                return;
            }

            string projectRoot = NormalizePath(Application.dataPath).TrimEnd('/');
            if (projectRoot.EndsWith("/Assets", StringComparison.OrdinalIgnoreCase))
            {
                projectRoot = projectRoot.Substring(0, projectRoot.Length - "/Assets".Length);
            }

            string packagePhysicalRoot = templatePhysicalFolder.Substring(
                0,
                templatePhysicalFolder.Length - TemplateFolderRelativePath.Length - 1);
            string packagePrefix = packagePhysicalRoot + "/";
            var violations = new List<UIPrefabTemplateViolation>();
            var buffer = new char[ScanBufferSize];
            for (int index = 0; index < assetPaths.Length; index++)
            {
                string path = assetPaths[index];
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                string normalized = NormalizePath(path);
                if (!normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    || !IsSerializedAssetPath(normalized))
                {
                    continue;
                }

                string absolutePath = normalized.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase)
                    ? normalized
                    : projectRoot + "/" + normalized;
                if (absolutePath.StartsWith(packagePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Imported asset paths can go stale before EditorApplication.delayCall runs:
                // build transactions generate and then delete transient assets under Assets/.
                if (!File.Exists(absolutePath))
                {
                    continue;
                }

                violations.Clear();
                try
                {
                    // Imported paths are snapshots from OnPostprocessAllAssets and can be stale
                    // by the time delayCall runs after a build transaction restores temporary assets.
                    ScanFile(absolutePath, normalized, templateGuids, violations, buffer, true);
                }
                catch (BuildFailedException exception)
                {
                    Log.Error(exception, "Template reference scan was incomplete.");
                    continue;
                }

                for (int violationIndex = 0; violationIndex < violations.Count; violationIndex++)
                {
                    Log.Error(FormatViolation(violations[violationIndex]));
                }
            }
        }

        internal static string FormatViolation(UIPrefabTemplateViolation violation)
        {
            return "[UIFramework][PrefabTemplateGuard] Direct package template reference: asset='"
                + violation.AssetPath
                + "' references template '"
                + violation.TemplatePath
                + "' (guid "
                + violation.TemplateGuid
                + "). Templates under 'Editor/Templates' are Editor-only authoring assets and must not be referenced by project assets. Duplicate the template into your project's Assets folder and reference the project-owned copy (or use the UIWindow Creator, which unpacks into a project-owned prefab).";
        }

        internal static string FormatDiagnostics(IReadOnlyList<UIPrefabTemplateViolation> violations)
        {
            var builder = new StringBuilder(512);
            builder.AppendLine(
                "[UIFramework][PrefabTemplateGuard] Build aborted: project assets directly reference Editor-only package templates.");
            for (int index = 0; index < violations.Count; index++)
            {
                builder.Append("- ");
                builder.AppendLine(FormatViolation(violations[index]));
            }

            builder.Append(
                "Duplicate the referenced template(s) under 'Editor/Templates' into your project's Assets folder and update the references to the project-owned copies.");
            return builder.ToString();
        }

        internal static bool IsSerializedAssetPath(string path)
        {
            return path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase);
        }

        private static string ReadMetaGuid(string metaPath)
        {
            using var stream = File.OpenRead(metaPath);
            if (stream.Length > MaxMetaBytes)
            {
                throw new BuildFailedException($"Template metadata exceeds the scan limit: {metaPath}");
            }

            using var reader = new StreamReader(stream);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith("guid:", StringComparison.Ordinal))
                {
                    string value = line.Substring("guid:".Length).Trim();
                    return Guid.TryParseExact(value, "N", out Guid guid) && guid != Guid.Empty ? value : null;
                }
            }
            return null;
        }

        internal static bool ScanFile(string path, string assetPath,
            IReadOnlyDictionary<string, string> templates, List<UIPrefabTemplateViolation> violations,
            char[] buffer, bool tolerateMissingFile)
        {
            try
            {
                using var stream = File.OpenRead(path);
                if (stream.Length > MaxSerializedBytes)
                {
                    throw new BuildFailedException($"Template scan limit exceeded for '{assetPath}'.");
                }
                using var reader = new StreamReader(stream);
                ScanReader(reader, assetPath, templates, violations, buffer);
                return true;
            }
            catch (Exception exception) when (tolerateMissingFile
                                              && (exception is FileNotFoundException
                                                  || exception is DirectoryNotFoundException))
            {
                // The import path went stale before the delayed scan (e.g. transient build assets).
                return false;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                throw new BuildFailedException($"Cannot inspect '{assetPath}': {exception.Message}");
            }
        }

        internal static void ScanReader(TextReader reader, string assetPath,
            IReadOnlyDictionary<string, string> templates, List<UIPrefabTemplateViolation> violations, char[] buffer)
        {
            if (buffer.Length < GuidLength)
            {
                throw new ArgumentException("Scan buffer is shorter than a GUID.", nameof(buffer));
            }
            int first = violations.Count;
            int overlap = 0;
            int count;
            while ((count = reader.Read(buffer, overlap, buffer.Length - overlap)) > 0)
            {
                int length = overlap + count;
                ReadOnlySpan<char> block = buffer.AsSpan(0, length);
                foreach (KeyValuePair<string, string> pair in templates)
                {
                    if (block.IndexOf(pair.Key.AsSpan(), StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    int i = first;
                    while (i < violations.Count && violations[i].TemplateGuid != pair.Key)
                    {
                        i++;
                    }
                    if (i == violations.Count)
                    {
                        violations.Add(new UIPrefabTemplateViolation(assetPath, pair.Value, pair.Key));
                    }
                }

                // Preserve any partial GUID at the chunk boundary.
                overlap = Math.Min(GuidLength - 1, length);
                Array.Copy(buffer, length - overlap, buffer, 0, overlap);
            }
        }

        private static string NormalizePath(string path)
        {
            return (path ?? string.Empty).Replace('\\', '/');
        }
    }

    internal sealed class UIPrefabTemplateImportPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (!HasSerializedProjectAsset(importedAssets)
                && !HasSerializedProjectAsset(movedAssets))
            {
                return;
            }

            string[] imported = importedAssets;
            string[] moved = movedAssets;
            EditorApplication.delayCall += () =>
            {
                UIPrefabTemplateReferenceGuard.ValidateImportedAssets(imported);
                UIPrefabTemplateReferenceGuard.ValidateImportedAssets(moved);
            };
        }

        private static bool HasSerializedProjectAsset(string[] assetPaths)
        {
            if (assetPaths == null)
            {
                return false;
            }

            for (int index = 0; index < assetPaths.Length; index++)
            {
                string path = assetPaths[index];
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                string normalized = path.Replace('\\', '/');
                if (normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    && UIPrefabTemplateReferenceGuard.IsSerializedAssetPath(normalized))
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal sealed class UIPrefabTemplateBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            var violations = new List<UIPrefabTemplateViolation>();
            UIPrefabTemplateReferenceGuard.CollectProjectViolations(violations);
            if (violations.Count > 0)
            {
                throw new BuildFailedException(
                    UIPrefabTemplateReferenceGuard.FormatDiagnostics(violations));
            }
        }
    }
}
