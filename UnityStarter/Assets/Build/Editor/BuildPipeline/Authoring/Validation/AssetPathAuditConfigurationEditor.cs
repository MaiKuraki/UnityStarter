using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(AssetPathAuditConfiguration))]
    public sealed class AssetPathAuditConfigurationEditor : UnityEditor.Editor
    {
        private SerializedProperty auditProjectAssetTree;
        private SerializedProperty failOnNonAsciiInProjectAssetTree;
        private SerializedProperty enforceWin32PathBudget;
        private SerializedProperty failBuildOnViolation;
        private SerializedProperty maximumEntryCount;
        private SerializedProperty additionalRelativeRoots;
        private SerializedProperty excludedRelativePrefixes;
        private ReorderableList additionalRootList;
        private ReorderableList excludedPrefixList;

        private bool showScope = true;
        private bool showPolicy = true;
        private bool showAdditionalRoots = true;
        private bool showExcludedPrefixes;
        private bool showValidation = true;

        private void OnEnable()
        {
            auditProjectAssetTree =
                serializedObject.FindProperty("auditProjectAssetTree");
            failOnNonAsciiInProjectAssetTree =
                serializedObject.FindProperty("failOnNonAsciiInProjectAssetTree");
            enforceWin32PathBudget =
                serializedObject.FindProperty("enforceWin32PathBudget");
            failBuildOnViolation =
                serializedObject.FindProperty("failBuildOnViolation");
            maximumEntryCount =
                serializedObject.FindProperty("maximumEntryCount");
            additionalRelativeRoots =
                serializedObject.FindProperty("additionalRelativeRoots");
            excludedRelativePrefixes =
                serializedObject.FindProperty("excludedRelativePrefixes");
            additionalRootList = CreateStringList(additionalRelativeRoots);
            excludedPrefixList = CreateStringList(excludedRelativePrefixes);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ConfigurationValidation validation = ValidateConfiguration();
            BuildInspectorStatus status = validation.Errors.Count > 0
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
                "Asset Path Audit",
                $"{validation.ScopeCount} scope{(validation.ScopeCount == 1 ? string.Empty : "s")}"
                + $"  •  {GetFailureMode()}"
                + $"  •  {GetEntryBudgetLabel()} entry budget",
                BuildInspectorUi.SafetyColor,
                status);

            DrawScopeSection(validation);
            DrawPolicySection();
            DrawAdditionalRootsSection();
            DrawExcludedPrefixesSection();

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(validation);
        }

        private void DrawScopeSection(ConfigurationValidation validation)
        {
            showScope = BuildInspectorUi.DrawFoldoutHeader(
                "Audit Scope",
                showScope,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    auditProjectAssetTree.boolValue
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Warning,
                    auditProjectAssetTree.boolValue
                        ? "PROJECT + STREAMING"
                        : "STREAMING ONLY"),
                "Controls the broad Assets scan. Assets/StreamingAssets remains a strict mandatory scope.");
            if (!showScope)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                auditProjectAssetTree,
                new GUIContent(
                    "Audit Project Asset Tree",
                    "Scan the whole Assets tree in addition to the always-strict StreamingAssets scope."));
            using (new EditorGUI.DisabledScope(!auditProjectAssetTree.boolValue))
            {
                BuildInspectorUi.DrawResponsivePropertyField(
                    failOnNonAsciiInProjectAssetTree,
                    new GUIContent(
                        "Non-ASCII Errors In Project",
                        "Treat project-tree non-ASCII findings as errors instead of warnings."));
            }

            if (!auditProjectAssetTree.boolValue)
            {
                BuildInspectorUi.DrawNotice(
                    "The broad Assets tree is not scanned. StreamingAssets and explicitly configured additional roots remain audited.",
                    BuildInspectorTone.Warning);
            }

            DrawReadOnlyValue("Project Root", GetProjectRoot());
            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Copy Root", "Copy the resolved Unity project root.")),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Reveal", "Reveal the Unity project root."))
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (command == 0)
            {
                EditorGUIUtility.systemCopyBuffer = GetProjectRoot();
            }
            else if (command == 1)
            {
                EditorUtility.RevealInFinder(GetProjectRoot());
            }

            BuildInspectorUi.DrawMutedText(
                $"Planned scopes: {validation.ScopeCount}. StreamingAssets is always strict and cannot be disabled by this asset.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawPolicySection()
        {
            showPolicy = BuildInspectorUi.DrawFoldoutHeader(
                "Failure Policy",
                showPolicy,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    failBuildOnViolation.boolValue
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    failBuildOnViolation.boolValue ? "FAIL BUILD" : "REPORT WARNINGS"),
                "Controls finding severity, Win32 path enforcement, and the bounded scan budget.");
            if (!showPolicy)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                enforceWin32PathBudget,
                new GUIContent(
                    "Enforce Win32 Budget",
                    "Reject composed paths that exceed the Win32 MAX_PATH budget."));
            BuildInspectorUi.DrawResponsivePropertyField(
                failBuildOnViolation,
                new GUIContent(
                    "Fail Build On Violation",
                    "Disable only to report findings as warnings while adopting the audit."));
            BuildInspectorUi.DrawResponsivePropertyField(
                maximumEntryCount,
                new GUIContent(
                    "Maximum Entry Count",
                    "0 uses the built-in default. Exhausting the budget fails instead of certifying a partial scan."));
            BuildInspectorUi.DrawMutedText(
                $"{GetEntryBudgetLabel()} entries per run."
                + (maximumEntryCount.intValue == 0
                    ? " The value is the built-in safe default."
                    : " The configured budget is explicit."));
            if (!failBuildOnViolation.boolValue)
            {
                BuildInspectorUi.DrawNotice(
                    "Portable-path findings are reported as warnings by this optional step. StreamingAssets names still fail the mandatory Player preflight.",
                    BuildInspectorTone.Warning);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawAdditionalRootsSection()
        {
            showAdditionalRoots = BuildInspectorUi.DrawFoldoutHeader(
                "Additional Content Roots",
                showAdditionalRoots,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    additionalRelativeRoots.arraySize == 0
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Info,
                    additionalRelativeRoots.arraySize == 0
                        ? "NONE"
                        : $"{additionalRelativeRoots.arraySize} ROOT{(additionalRelativeRoots.arraySize == 1 ? string.Empty : "S")}"),
                "Strict project-relative roots outside the normal Assets scope.");
            if (!showAdditionalRoots)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (additionalRelativeRoots.arraySize == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "No extra roots are configured. Add ServerData or another project-relative content root only when it ships with the build.");
            }

            additionalRootList.DoLayoutList();
            BuildInspectorUi.EndPanel();
        }

        private void DrawExcludedPrefixesSection()
        {
            showExcludedPrefixes = BuildInspectorUi.DrawFoldoutHeader(
                "Excluded Prefixes",
                showExcludedPrefixes,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    excludedRelativePrefixes.arraySize == 0
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Info,
                    excludedRelativePrefixes.arraySize == 0
                        ? "NONE"
                        : $"{excludedRelativePrefixes.arraySize} EXCLUSION{(excludedRelativePrefixes.arraySize == 1 ? string.Empty : "S")}"),
                "Project-relative prefixes skipped because they never reach a Player or CDN artifact.");
            if (!showExcludedPrefixes)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Excluding the Assets/StreamingAssets root itself is rejected. Exclude a child directory instead.");
            excludedPrefixList.DoLayoutList();
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(ConfigurationValidation validation)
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
            BuildInspectorUi.DrawStatusRow(
                "Scopes",
                validation.ScopeCount.ToString(),
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawStatusRow(
                "Finding Severity",
                failBuildOnViolation.boolValue ? "Error" : "Warning",
                failBuildOnViolation.boolValue
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning);
            BuildInspectorUi.DrawStatusRow(
                "Entry Budget",
                GetEntryBudgetLabel(),
                BuildInspectorTone.Info);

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

            if (issueCount == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "Scope wiring is valid. The actual filesystem audit runs during build preflight and remains bounded by the configured entry count.");
            }

            BuildInspectorUi.EndPanel();
        }

        private ConfigurationValidation ValidateConfiguration()
        {
            var validation = new ConfigurationValidation();
            string[] roots = ReadStringArray(additionalRelativeRoots);
            string[] exclusions = ReadStringArray(excludedRelativePrefixes);
            ValidateEntries(
                roots,
                "Additional root",
                requireExistingDirectory: true,
                validation);
            ValidateEntries(
                exclusions,
                "Excluded prefix",
                requireExistingDirectory: false,
                validation);
            string[] validRoots = FilterValidEntries(roots);
            string[] validExclusions = FilterValidEntries(exclusions);

            try
            {
                var request = new AssetPathAuditPlanRequest(
                    GetProjectRoot(),
                    auditProjectAssetTree: auditProjectAssetTree.boolValue,
                    nonAsciiIsErrorInProjectAssetTree:
                        failOnNonAsciiInProjectAssetTree.boolValue,
                    enforceWin32PathBudget: enforceWin32PathBudget.boolValue,
                    findingsAreErrors: failBuildOnViolation.boolValue,
                    additionalRelativeRoots: validRoots,
                    excludedRelativePrefixes: validExclusions,
                    maximumEntryCount: maximumEntryCount.intValue);
                IReadOnlyList<PortableAssetPathAuditScope> scopes =
                    AssetPathAuditPlan.CreateScopes(request, validation.Errors);
                validation.ScopeCount = scopes.Count;
            }
            catch (Exception exception)
            {
                validation.Errors.Add(exception.Message);
            }

            if (!auditProjectAssetTree.boolValue)
            {
                validation.Warnings.Add(
                    "The project-wide Assets scan is disabled. Only StreamingAssets and additional roots are covered.");
            }

            if (!auditProjectAssetTree.boolValue
                && failOnNonAsciiInProjectAssetTree.boolValue)
            {
                validation.Warnings.Add(
                    "Non-ASCII error mode is enabled for a project-tree scan that is disabled.");
            }

            if (!failBuildOnViolation.boolValue)
            {
                validation.Warnings.Add(
                    "This optional audit reports findings as warnings. The mandatory StreamingAssets Player preflight still fails independently.");
            }

            return validation;
        }

        private static string[] FilterValidEntries(IReadOnlyList<string> entries)
        {
            var valid = new List<string>(entries.Count);
            for (int index = 0; index < entries.Count; index++)
            {
                string entry = entries[index]?.Trim();
                if (string.IsNullOrWhiteSpace(entry))
                {
                    continue;
                }

                string normalized = entry.Replace('\\', '/').Trim('/');
                try
                {
                    BuildPathPolicy.ValidatePortableProjectRelativePath(
                        normalized,
                        "Asset path audit entry");
                    valid.Add(normalized);
                }
                catch (Exception)
                {
                }
            }

            return valid.ToArray();
        }

        private void ValidateEntries(
            IReadOnlyList<string> entries,
            string label,
            bool requireExistingDirectory,
            ConfigurationValidation validation)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string projectRoot = GetProjectRoot();
            for (int index = 0; index < entries.Count; index++)
            {
                string entry = entries[index]?.Trim();
                if (string.IsNullOrWhiteSpace(entry))
                {
                    validation.Errors.Add($"{label} {index} is empty.");
                    continue;
                }

                string normalized = entry.Replace('\\', '/').Trim('/');
                if (!seen.Add(normalized))
                {
                    validation.Errors.Add(
                        $"{label} '{entry}' is configured more than once.");
                    continue;
                }

                try
                {
                    BuildPathPolicy.ValidatePortableProjectRelativePath(
                        normalized,
                        label);
                }
                catch (Exception exception)
                {
                    validation.Errors.Add(
                        $"{label} '{entry}' is invalid: {exception.Message}");
                    continue;
                }

                if (!requireExistingDirectory)
                {
                    continue;
                }

                string resolved;
                try
                {
                    resolved = Path.GetFullPath(Path.Combine(projectRoot, normalized));
                }
                catch (Exception exception)
                {
                    validation.Errors.Add(
                        $"{label} '{entry}' cannot be resolved: {exception.Message}");
                    continue;
                }

                if (!Directory.Exists(resolved))
                {
                    validation.Warnings.Add(
                        $"{label} '{entry}' does not exist on this workstation.");
                }
            }
        }

        private ReorderableList CreateStringList(SerializedProperty property)
        {
            return new ReorderableList(
                serializedObject,
                property,
                draggable: true,
                displayHeader: false,
                displayAddButton: true,
                displayRemoveButton: true)
            {
                drawElementCallback = (rect, index, isActive, isFocused) =>
                {
                    SerializedProperty entry = property.GetArrayElementAtIndex(index);
                    Rect fieldRect = new Rect(
                        rect.x,
                        rect.y + 2f,
                        rect.width,
                        EditorGUIUtility.singleLineHeight);
                    EditorGUI.PropertyField(
                        fieldRect,
                        entry,
                        new GUIContent($"[{index}]"),
                        includeChildren: false);
                },
                elementHeight = EditorGUIUtility.singleLineHeight + 4f,
                onAddCallback = list =>
                {
                    int index = property.arraySize;
                    property.InsertArrayElementAtIndex(index);
                    property.GetArrayElementAtIndex(index).stringValue = string.Empty;
                },
                onRemoveCallback = list =>
                {
                    if (list.index < 0 || list.index >= property.arraySize)
                    {
                        return;
                    }

                    property.DeleteArrayElementAtIndex(list.index);
                    if (list.index >= property.arraySize)
                    {
                        list.index = property.arraySize - 1;
                    }
                }
            };
        }

        private string GetFailureMode()
        {
            return failBuildOnViolation.boolValue
                ? "findings fail build"
                : "findings report warnings";
        }

        private int GetEffectiveEntryBudget()
        {
            return maximumEntryCount.intValue > 0
                ? maximumEntryCount.intValue
                : PortableAssetPathAudit.DefaultMaximumEntryCount;
        }

        private string GetEntryBudgetLabel()
        {
            return maximumEntryCount.intValue < 0
                ? "<invalid>"
                : GetEffectiveEntryBudget().ToString("N0");
        }

        private static string[] ReadStringArray(SerializedProperty property)
        {
            var values = new string[property.arraySize];
            for (int index = 0; index < property.arraySize; index++)
            {
                values[index] = property.GetArrayElementAtIndex(index).stringValue;
            }

            return values;
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private sealed class ConfigurationValidation
        {
            internal List<string> Errors { get; } = new List<string>();
            internal List<string> Warnings { get; } = new List<string>();
            internal int ScopeCount { get; set; }
        }
    }
}
