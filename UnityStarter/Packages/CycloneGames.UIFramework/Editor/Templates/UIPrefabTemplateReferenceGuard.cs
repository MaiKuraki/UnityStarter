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
                    continue;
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
                return;
            }

            Dictionary<string, string> templateGuids =
                CollectTemplateGuids(templateAssetFolder, templatePhysicalFolder);
            if (templateGuids.Count == 0)
            {
                return;
            }

            string assetsRoot = NormalizePath(Application.dataPath).TrimEnd('/');
            string packagePhysicalRoot = templatePhysicalFolder.Substring(
                0,
                templatePhysicalFolder.Length - TemplateFolderRelativePath.Length - 1);
            string packagePrefix = packagePhysicalRoot + "/";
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
                string text = TryReadText(normalized);
                if (text == null)
                {
                    continue;
                }

                FindViolationsInText(assetPath, text, templateGuids, violations);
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

                string text = TryReadText(absolutePath);
                if (text == null)
                {
                    continue;
                }

                violations.Clear();
                FindViolationsInText(normalized, text, templateGuids, violations);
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
            string[] lines;
            try
            {
                lines = File.ReadAllLines(metaPath);
            }
            catch (IOException)
            {
                return null;
            }

            for (int index = 0; index < lines.Length; index++)
            {
                if (lines[index].StartsWith("guid:", StringComparison.Ordinal))
                {
                    string value = lines[index].Substring("guid:".Length).Trim();
                    if (value.Length == 32)
                    {
                        return value;
                    }
                }
            }

            return null;
        }

        private static string TryReadText(string path)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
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
