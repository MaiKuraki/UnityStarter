using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(YooAssetBuildConfiguration))]
    public sealed class YooAssetBuildConfigurationEditor : UnityEditor.Editor
    {
        private const string BundleCollectorSettingTypeName =
            "YooAsset.Editor.BundleCollectorSetting";

        private SerializedProperty buildOutputRoot;
        private SerializedProperty bundledFileRoot;
        private SerializedProperty bundleCollectorSetting;
        private SerializedProperty packages;

        private bool showCatalog = true;
        private bool showOutputRoots = true;
        private bool showProfiles = true;
        private bool showProviderDetails;
        private bool showValidation = true;

        private void OnEnable()
        {
            buildOutputRoot = serializedObject.FindProperty("buildOutputRoot");
            bundledFileRoot = serializedObject.FindProperty("bundledFileRoot");
            bundleCollectorSetting = serializedObject.FindProperty("bundleCollectorSetting");
            packages = serializedObject.FindProperty("packages");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            YooAssetPackageCatalogSnapshot catalog =
                YooAssetPackageAuthoringCatalog.GetSnapshot();
            ValidationResult validation = ValidateConfiguration(catalog);
            int enabledCount = GetEnabledProfileCount();
            BuildInspectorStatus overallStatus = validation.Errors.Count > 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "BLOCKED")
                : validation.Warnings.Count > 0
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        $"{validation.Warnings.Count} WARNING{(validation.Warnings.Count == 1 ? string.Empty : "S")}")
                    : new BuildInspectorStatus(
                        BuildInspectorTone.Ready,
                        "READY");

            BuildInspectorUi.DrawInspectorTitle(
                "YooAsset Content",
                $"{enabledCount} enabled package{(enabledCount == 1 ? string.Empty : "s")}  •  {catalog.Status}",
                BuildInspectorUi.ContentColor,
                overallStatus);

            DrawCatalogSection(catalog);
            DrawOutputRootsSection();
            DrawProfilesSection(enabledCount);
            DrawProviderDetails();

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(validation);
        }

        private void DrawCatalogSection(YooAssetPackageCatalogSnapshot catalog)
        {
            showCatalog = BuildInspectorUi.DrawFoldoutHeader(
                "Collector Catalog",
                showCatalog,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    GetCatalogTone(catalog.Status),
                    GetCatalogStatusLabel(catalog)),
                "The YooAsset Bundle Collector settings are the source for selectable package identities.");
            if (!showCatalog)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawBundleCollectorSetting();
            switch (catalog.Status)
            {
                case YooAssetPackageCatalogStatus.PackageUnavailable:
                    BuildInspectorUi.DrawNotice(
                        "The optional YooAsset package is unavailable. Install a compatible package before building this configuration.",
                        BuildInspectorTone.Warning);
                    break;
                case YooAssetPackageCatalogStatus.Ready:
                    BuildInspectorUi.DrawStatusRow(
                        "Collector Packages",
                        catalog.PackageNames.Count.ToString(),
                        catalog.PackageNames.Count > 0
                            ? BuildInspectorTone.Ready
                            : BuildInspectorTone.Warning);
                    if (catalog.PackageNames.Count > 0)
                    {
                        DrawReadOnlyValue(
                            "Available Packages",
                            string.Join(", ", catalog.PackageNames));
                    }
                    else
                    {
                        BuildInspectorUi.DrawNotice(
                            "The Bundle Collector is valid but contains no packages.",
                            BuildInspectorTone.Warning);
                    }

                    break;
                case YooAssetPackageCatalogStatus.SettingsMissing:
                case YooAssetPackageCatalogStatus.Invalid:
                    BuildInspectorUi.DrawNotice(
                        catalog.Diagnostic,
                        BuildInspectorTone.Error);
                    break;
                default:
                    BuildInspectorUi.DrawNotice(
                        "YooAsset package authoring returned an unknown state.",
                        BuildInspectorTone.Error);
                    break;
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawBundleCollectorSetting()
        {
            var label = new GUIContent(
                "Bundle Collector Setting",
                "Explicit YooAsset Bundle Collector settings asset for this package graph.");
            Type collectorType = ReflectionCache.GetType(
                BundleCollectorSettingTypeName);
            UnityEngine.Object current =
                bundleCollectorSetting.objectReferenceValue;
            if (collectorType == null)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(
                        label,
                        current,
                        typeof(UnityEngine.Object),
                        allowSceneObjects: false);
                }

                return;
            }

            UnityEngine.Object selected = EditorGUILayout.ObjectField(
                label,
                collectorType.IsInstanceOfType(current) ? current : null,
                collectorType,
                allowSceneObjects: false);
            if (selected != current)
            {
                bundleCollectorSetting.objectReferenceValue = selected;
            }
        }

        private void DrawOutputRootsSection()
        {
            showOutputRoots = BuildInspectorUi.DrawFoldoutHeader(
                "Output Roots",
                showOutputRoots,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    "PUBLICATION"));
            if (!showOutputRoots)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildAuthoringPathField.DrawProjectRelativeDirectory(
                buildOutputRoot,
                new GUIContent(
                    "Build Output Root",
                    "Project-relative YooAsset package publication root."),
                YooAssetBuildRootPolicy.DefaultBuildOutputRoot,
                allowEmpty: true);
            BuildAuthoringPathField.DrawProjectRelativeDirectory(
                bundledFileRoot,
                new GUIContent(
                    "Built-In File Root",
                    "Project-relative destination for built-in files. Empty delegates to YooAsset settings."),
                "Assets/StreamingAssets",
                allowEmpty: true);
            BuildInspectorUi.DrawMutedText(
                "Empty root values use the YooAsset defaults. Explicit roots remain version-controlled and portable for CI.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawProfilesSection(int enabledCount)
        {
            showProfiles = BuildInspectorUi.DrawFoldoutHeader(
                "Package Profiles",
                showProfiles,
                BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    packages.arraySize == 0
                        ? BuildInspectorTone.Error
                        : enabledCount > 0
                            ? BuildInspectorTone.Ready
                            : BuildInspectorTone.Warning,
                    $"{enabledCount}/{packages.arraySize} ENABLED"),
                "Each profile is an explicit CI package selection. EditorPrefs are never used.");
            if (!showProfiles)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            int previousIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(
                packages,
                new GUIContent("Configured Packages"),
                includeChildren: true);
            EditorGUI.indentLevel = previousIndent;
            BuildInspectorUi.DrawMutedText(
                "Package names must exactly match Bundle Collector identities. Enable only packages that this content invocation owns.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawProviderDetails()
        {
            showProviderDetails = BuildInspectorUi.DrawFoldoutHeader(
                "Provider Details",
                showProviderDetails,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    "YOOASSET 3"),
                "Supported package range and authoring ownership rules.");
            if (!showProviderDetails)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawNotice(
                "The typed adapter supports com.tuyoogame.yooasset [3.0.6,4.0.0). " +
                "Package profiles are the CI source of truth and never read YooAsset EditorPrefs.",
                BuildInspectorTone.Info);
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(ValidationResult validation)
        {
            int issueCount = validation.Errors.Count + validation.Warnings.Count;
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                validation.Errors.Count == 0
                    ? BuildInspectorUi.SafetyColor
                    : BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    validation.Errors.Count > 0
                        ? BuildInspectorTone.Error
                        : validation.Warnings.Count > 0
                            ? BuildInspectorTone.Warning
                            : BuildInspectorTone.Ready,
                    issueCount == 0
                        ? "READY"
                        : $"{issueCount} ISSUE{(issueCount == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (issueCount == 0)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Authoring",
                    "Ready for preflight",
                    BuildInspectorTone.Ready);
                BuildInspectorUi.DrawMutedText(
                    "Package collection, output roots, cryptography, and publication rules are checked again at build preflight.");
            }
            else
            {
                for (int index = 0; index < validation.Errors.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        validation.Errors[index],
                        BuildInspectorTone.Error);
                }

                for (int index = 0; index < validation.Warnings.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        validation.Warnings[index],
                        BuildInspectorTone.Warning);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private ValidationResult ValidateConfiguration(
            YooAssetPackageCatalogSnapshot catalog)
        {
            var result = new ValidationResult();
            ValidateRootConfiguration(result.Errors);
            if (bundleCollectorSetting == null
                || bundleCollectorSetting.objectReferenceValue == null)
            {
                result.Errors.Add(
                    "Bundle Collector Setting reference is required.");
            }
            else
            {
                Type collectorType = ReflectionCache.GetType(
                    BundleCollectorSettingTypeName);
                if (collectorType != null
                    && !collectorType.IsInstanceOfType(
                        bundleCollectorSetting.objectReferenceValue))
                {
                    result.Errors.Add(
                        "Bundle Collector Setting must reference a YooAsset BundleCollectorSetting asset.");
                }
            }

            switch (catalog.Status)
            {
                case YooAssetPackageCatalogStatus.PackageUnavailable:
                    result.Errors.Add(
                        "The optional YooAsset package is unavailable.");
                    break;
                case YooAssetPackageCatalogStatus.SettingsMissing:
                case YooAssetPackageCatalogStatus.Invalid:
                    result.Errors.Add(catalog.Diagnostic);
                    break;
                case YooAssetPackageCatalogStatus.Ready when catalog.PackageNames.Count == 0:
                    result.Warnings.Add(
                        "YooAsset Bundle Collector settings contain no packages.");
                    break;
            }

            if (packages.arraySize == 0)
            {
                result.Errors.Add("At least one package profile is required.");
                return result;
            }

            var packageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int enabledCount = 0;
            for (int index = 0; index < packages.arraySize; index++)
            {
                SerializedProperty profile = packages.GetArrayElementAtIndex(index);
                if (!profile.FindPropertyRelative("enabled").boolValue)
                {
                    continue;
                }

                enabledCount++;
                string packageName =
                    profile.FindPropertyRelative("packageName").stringValue ?? string.Empty;
                if (!IsSafePathSegment(packageName))
                {
                    result.Errors.Add(
                        $"Package profile {index} has an invalid package name.");
                }
                else if (!packageNames.Add(packageName))
                {
                    result.Errors.Add(
                        $"Package name '{packageName}' is configured more than once.");
                }
                else
                {
                    string missingPackageError = GetMissingPackageError(
                        packageName,
                        catalog.Status,
                        catalog.PackageNames);
                    if (missingPackageError != null)
                    {
                        result.Errors.Add(missingPackageError);
                    }
                }

                string note =
                    profile.FindPropertyRelative("packageNote").stringValue;
                if (string.IsNullOrWhiteSpace(note))
                {
                    result.Errors.Add(
                        $"Package '{packageName}' requires a deterministic package note.");
                }

                var cryptography = profile.FindPropertyRelative("cryptography")
                    .objectReferenceValue as YooAssetCryptographyConfiguration;
                YooAssetCryptographyAvailability cryptographyAvailability =
                    YooAssetCryptographyAuthoringCatalog.Inspect(cryptography);
                if (cryptographyAvailability.Status
                        != YooAssetCryptographyAvailabilityStatus.None
                    && !cryptographyAvailability.IsAvailable)
                {
                    result.Errors.Add(
                        $"Package '{packageName}' cryptography is unavailable: {cryptographyAvailability.Diagnostic}");
                }

                var copyOption = (YooAssetBundledCopyOption)profile
                    .FindPropertyRelative("bundledCopyOption")
                    .enumValueIndex;
                bool tagCopy =
                    copyOption == YooAssetBundledCopyOption.ClearAndCopyByTags
                    || copyOption == YooAssetBundledCopyOption.OnlyCopyByTags;
                if (tagCopy
                    && string.IsNullOrWhiteSpace(
                        profile.FindPropertyRelative("bundledCopyTags").stringValue))
                {
                    result.Errors.Add(
                        $"Package '{packageName}' uses tag-based bundled copy but has no tags.");
                }
            }

            if (enabledCount == 0)
            {
                result.Errors.Add("At least one package profile must be enabled.");
            }

            return result;
        }

        internal static string GetMissingPackageError(
            string packageName,
            YooAssetPackageCatalogStatus catalogStatus,
            IReadOnlyCollection<string> availablePackageNames)
        {
            if (catalogStatus != YooAssetPackageCatalogStatus.Ready
                || string.IsNullOrWhiteSpace(packageName)
                || availablePackageNames == null)
            {
                return null;
            }

            foreach (string availablePackageName in availablePackageNames)
            {
                if (string.Equals(
                        packageName,
                        availablePackageName,
                        StringComparison.Ordinal))
                {
                    return null;
                }
            }

            return $"Package '{packageName}' does not exist in YooAsset Bundle Collector settings. " +
                   "Select an exact package name from the current collector configuration.";
        }

        private void ValidateRootConfiguration(ICollection<string> errors)
        {
            string projectRoot = BuildAuthoringPathField.GetProjectRoot();
            string resolvedBuildRoot = null;
            string resolvedBundledRoot = null;

            try
            {
                resolvedBuildRoot = YooAssetBuildRootPolicy.ResolveBuildOutputRoot(
                    projectRoot,
                    buildOutputRoot.stringValue);
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            if (!string.IsNullOrWhiteSpace(bundledFileRoot.stringValue))
            {
                try
                {
                    resolvedBundledRoot =
                        YooAssetBuildRootPolicy.ResolveConfiguredBundledFileRoot(
                            projectRoot,
                            bundledFileRoot.stringValue);
                }
                catch (Exception exception)
                {
                    errors.Add(exception.Message);
                }
            }

            if (resolvedBuildRoot == null || resolvedBundledRoot == null)
            {
                return;
            }

            try
            {
                YooAssetBuildRootPolicy.EnsureRootsDoNotOverlap(
                    resolvedBuildRoot,
                    resolvedBundledRoot);
            }
            catch (InvalidOperationException exception)
            {
                errors.Add(exception.Message);
            }
        }

        private int GetEnabledProfileCount()
        {
            int count = 0;
            for (int index = 0; index < packages.arraySize; index++)
            {
                if (packages.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("enabled")
                    .boolValue)
                {
                    count++;
                }
            }

            return count;
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private static string GetCatalogStatusLabel(
            YooAssetPackageCatalogSnapshot catalog)
        {
            switch (catalog.Status)
            {
                case YooAssetPackageCatalogStatus.Ready:
                    return $"{catalog.PackageNames.Count} PACKAGE{(catalog.PackageNames.Count == 1 ? string.Empty : "S")}";
                case YooAssetPackageCatalogStatus.PackageUnavailable:
                    return "UNAVAILABLE";
                case YooAssetPackageCatalogStatus.SettingsMissing:
                    return "NO SETTINGS";
                case YooAssetPackageCatalogStatus.Invalid:
                    return "INVALID";
                default:
                    return "UNKNOWN";
            }
        }

        private static BuildInspectorTone GetCatalogTone(
            YooAssetPackageCatalogStatus status)
        {
            switch (status)
            {
                case YooAssetPackageCatalogStatus.Ready:
                    return BuildInspectorTone.Ready;
                case YooAssetPackageCatalogStatus.PackageUnavailable:
                    return BuildInspectorTone.Warning;
                case YooAssetPackageCatalogStatus.SettingsMissing:
                case YooAssetPackageCatalogStatus.Invalid:
                    return BuildInspectorTone.Error;
                default:
                    return BuildInspectorTone.Warning;
            }
        }

        private static bool IsSafePathSegment(string value)
        {
            return YooAssetBuildTokenPolicy.IsValidPackageName(value);
        }

        private sealed class ValidationResult
        {
            internal List<string> Errors { get; } = new List<string>();
            internal List<string> Warnings { get; } = new List<string>();
        }
    }
}
