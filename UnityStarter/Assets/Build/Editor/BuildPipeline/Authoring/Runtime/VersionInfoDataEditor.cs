using System;
using System.Collections.Generic;
using System.Globalization;
using Build.Data;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(VersionInfoData))]
    public sealed class VersionInfoDataEditor : UnityEditor.Editor
    {
        private SerializedProperty applicationVersion;
        private SerializedProperty applicationDisplayVersion;
        private SerializedProperty contentVersion;
        private SerializedProperty packageVersion;
        private SerializedProperty commitHash;
        private SerializedProperty commitCount;
        private SerializedProperty commitBranch;
        private SerializedProperty commitDate;
        private SerializedProperty buildDate;

        private bool showProvenance = true;
        private bool showBuildTimestamp = true;
        private bool showRuntimeContract;
        private bool showValidation = true;

        private void OnEnable()
        {
            applicationVersion = serializedObject.FindProperty(
                nameof(VersionInfoData.applicationVersion));
            applicationDisplayVersion = serializedObject.FindProperty(
                nameof(VersionInfoData.applicationDisplayVersion));
            contentVersion = serializedObject.FindProperty(
                nameof(VersionInfoData.contentVersion));
            packageVersion = serializedObject.FindProperty(
                nameof(VersionInfoData.packageVersion));
            commitHash = serializedObject.FindProperty("commitHash");
            commitCount = serializedObject.FindProperty("commitCount");
            commitBranch = serializedObject.FindProperty("commitBranch");
            commitDate = serializedObject.FindProperty(
                nameof(VersionInfoData.commitDate));
            buildDate = serializedObject.FindProperty(
                nameof(VersionInfoData.buildDate));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var warnings = new List<string>();
            if (IsEmpty())
            {
                warnings.Add(
                    "No generated metadata is populated. The Build pipeline normally fills this asset only while producing a Player.");
            }
            else
            {
                AddMissingWarning(applicationVersion, "Application Version", warnings);
                AddMissingWarning(
                    applicationDisplayVersion,
                    "Application Display Version",
                    warnings);
                AddMissingWarning(contentVersion, "Content Version", warnings);
                AddMissingWarning(packageVersion, "Package Version", warnings);
                AddMissingWarning(commitHash, "Commit Hash", warnings);
                AddMissingWarning(commitCount, "Commit Count", warnings);
                AddMissingWarning(commitBranch, "Commit Branch", warnings);
                AddMissingWarning(commitDate, "Commit Date", warnings);
                AddMissingWarning(buildDate, "Build Date", warnings);
                ValidateTimestamp(commitDate, "Commit Date", warnings);
                ValidateTimestamp(buildDate, "Build Date", warnings);
            }

            BuildInspectorStatus status = warnings.Count == 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    "READY")
                : new BuildInspectorStatus(
                    BuildInspectorTone.Warning,
                    IsEmpty() ? "UNASSIGNED" : "INCOMPLETE");

            BuildInspectorUi.DrawInspectorTitle(
                "Runtime Version Info",
                "Generated Player metadata  •  native Application.version remains the primary app version",
                BuildInspectorUi.AdvancedColor,
                status);
            BuildInspectorUi.DrawNotice(
                "This asset is transactionally generated for Player builds and restored afterward. "
                + "Do not use these values as the application version or commit generated build metadata.",
                BuildInspectorTone.Info);

            DrawProvenanceSection();
            DrawBuildTimestampSection();
            DrawRuntimeContract();
            DrawValidationSection(warnings);
        }

        private void DrawProvenanceSection()
        {
            showProvenance = BuildInspectorUi.DrawFoldoutHeader(
                "Source Provenance",
                showProvenance,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    contentVersion.stringValue.Length == 0
                        || packageVersion.stringValue.Length == 0
                        ? BuildInspectorTone.Warning
                        : BuildInspectorTone.Info,
                    contentVersion.stringValue.Length == 0
                        || packageVersion.stringValue.Length == 0
                        ? "MISSING"
                        : "CAPTURED"),
                "Read-only versions and source revision captured when the Build pipeline authors this asset.");
            if (!showProvenance)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue(
                "Application Version",
                applicationVersion.stringValue,
                "Native application version written to PlayerSettings.bundleVersion.");
            DrawReadOnlyValue(
                "Application Display Version",
                applicationDisplayVersion.stringValue,
                "Version shown in the game UI, store page, or support report.");
            DrawReadOnlyValue(
                "Content Version",
                contentVersion.stringValue,
                "Resolved ContentVersion used by the build pipeline.");
            DrawReadOnlyValue(
                "Package Version",
                packageVersion.stringValue,
                "Default PackageVersion passed to the asset-content provider. Per-package overrides are recorded in the build result.");
            DrawReadOnlyValue(
                "Revision",
                commitHash.stringValue,
                "Git commit, Perforce changelist, or Subversion revision captured for the build.");
            DrawReadOnlyValue(
                "Revision Number",
                commitCount.stringValue,
                "Provider revision number.");
            DrawReadOnlyValue(
                "Branch / Stream / URL",
                commitBranch.stringValue,
                "Git branch, Perforce stream, or Subversion repository URL.");
            DrawReadOnlyValue(
                "Revision Date",
                commitDate.stringValue,
                "Timestamp of the source revision used by this build.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawBuildTimestampSection()
        {
            showBuildTimestamp = BuildInspectorUi.DrawFoldoutHeader(
                "Build Timestamp",
                showBuildTimestamp,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    buildDate.stringValue.Length == 0
                        ? BuildInspectorTone.Warning
                        : BuildInspectorTone.Info,
                    buildDate.stringValue.Length == 0 ? "MISSING" : "CAPTURED"),
                "UTC timestamp written when the transactional Player build starts.");
            if (!showBuildTimestamp)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue(
                "Build Date",
                buildDate.stringValue,
                "UTC build timestamp in yyyy-MM-ddTHH:mm:ssZ form.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawRuntimeContract()
        {
            showRuntimeContract = BuildInspectorUi.DrawFoldoutHeader(
                "Runtime Contract",
                showRuntimeContract,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Neutral,
                    "READ ONLY"),
                "How this ScriptableObject relates to Unity application and content versions.");
            if (!showRuntimeContract)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Unity Application.version represents the native Player version from PlayerSettings.bundleVersion.");
            BuildInspectorUi.DrawMutedText(
                "Application Display Version is display text. Content Version identifies the built content. Package Version is the default provider version and may be overridden per package.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(IReadOnlyList<string> warnings)
        {
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                warnings.Count == 0
                    ? BuildInspectorUi.SafetyColor
                    : BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    warnings.Count == 0
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    warnings.Count == 0
                        ? "READY"
                        : $"{warnings.Count} WARNING{(warnings.Count == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (warnings.Count == 0)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Generated metadata",
                    "Complete",
                    BuildInspectorTone.Ready);
                BuildInspectorUi.DrawMutedText(
                    "The Build pipeline may still replace these values when a new Player is produced.");
            }
            else
            {
                for (int index = 0; index < warnings.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        warnings[index],
                        BuildInspectorTone.Warning);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private bool IsEmpty()
        {
            return string.IsNullOrWhiteSpace(applicationVersion.stringValue)
                   && string.IsNullOrWhiteSpace(applicationDisplayVersion.stringValue)
                   && string.IsNullOrWhiteSpace(contentVersion.stringValue)
                   && string.IsNullOrWhiteSpace(packageVersion.stringValue)
                   && string.IsNullOrWhiteSpace(commitHash.stringValue)
                   && string.IsNullOrWhiteSpace(commitCount.stringValue)
                   && string.IsNullOrWhiteSpace(commitBranch.stringValue)
                   && string.IsNullOrWhiteSpace(commitDate.stringValue)
                   && string.IsNullOrWhiteSpace(buildDate.stringValue);
        }

        private static void AddMissingWarning(
            SerializedProperty property,
            string label,
            ICollection<string> warnings)
        {
            if (string.IsNullOrWhiteSpace(property.stringValue))
            {
                warnings.Add($"{label} is missing.");
            }
        }

        private static void ValidateTimestamp(
            SerializedProperty property,
            string label,
            ICollection<string> warnings)
        {
            string value = property.stringValue;
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (!DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out _))
            {
                warnings.Add(
                    $"{label} is not a recognized timestamp: '{value}'.");
            }
        }

        private static void DrawReadOnlyValue(
            string label,
            string value,
            string tooltip)
        {
            EditorGUILayout.LabelField(
                new GUIContent(label, tooltip),
                EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

    }
}
