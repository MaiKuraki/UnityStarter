using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(HybridCLRBuildConfiguration), editorForChildClasses: true)]
    public sealed class HybridCLRBuildConfigurationEditor : UnityEditor.Editor
    {
        private static readonly HashSet<string> ExplicitlyDrawnProperties =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "m_Script",
                HybridCLRBuildConfiguration.AssemblyOutputGroupsPropertyName,
                HybridCLRBuildConfiguration.AOTDllOutputDirectoryPropertyName,
                HybridCLRBuildConfiguration.AutoProvisionToolchainPropertyName,
                HybridCLRObfuzBuildConfiguration.ObfuzBuildPolicyPropertyName
            };

        private SerializedProperty assemblyOutputGroups;
        private SerializedProperty aotDllOutputDirectory;
        private SerializedProperty autoProvisionToolchain;
        private SerializedProperty obfuzBuildPolicy;
        private bool showAssemblyGroups = true;
        private bool showAotMetadata = true;
        private bool showObfuzPolicy = true;
        private bool showProvisioning = true;
        private bool showAdditionalFields = true;
        private bool showProviderDetails;
        private bool showAdvanced;
        private bool showValidation = true;

        private void OnEnable()
        {
            assemblyOutputGroups = Find(
                HybridCLRBuildConfiguration.AssemblyOutputGroupsPropertyName);
            aotDllOutputDirectory = Find(
                HybridCLRBuildConfiguration.AOTDllOutputDirectoryPropertyName);
            autoProvisionToolchain = Find(
                HybridCLRBuildConfiguration.AutoProvisionToolchainPropertyName);
            if (target is HybridCLRObfuzBuildConfiguration)
            {
                obfuzBuildPolicy = Find(
                    HybridCLRObfuzBuildConfiguration.ObfuzBuildPolicyPropertyName);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawInspectorHeader();
            DrawAotMetadata();
            DrawAssemblyGroups();
            DrawObfuzPolicy();
            DrawProvisioning();
            DrawAdditionalFields();
            DrawProviderDetails();
            DrawAdvancedSettings();

            serializedObject.ApplyModifiedProperties();
            DrawValidation();
        }

        private void DrawInspectorHeader()
        {
            bool obfuz = target is HybridCLRObfuzBuildConfiguration;
            int groupCount = ((HybridCLRBuildConfiguration)target)
                .AssemblyOutputGroups
                .Count;
            BuildInspectorUi.DrawInspectorTitle(
                obfuz ? "HybridCLR + Obfuz" : "HybridCLR",
                "Assembly output groups  •  shared AOT metadata",
                BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    groupCount > 0
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Warning,
                    groupCount > 0
                        ? $"{groupCount} GROUP{(groupCount == 1 ? string.Empty : "S")}"
                        : "NO GROUPS"));
        }

        private void DrawAssemblyGroups()
        {
            int groupCount = ((HybridCLRBuildConfiguration)target)
                .AssemblyOutputGroups
                .Count;
            showAssemblyGroups = BuildInspectorUi.DrawFoldoutHeader(
                "Assembly Output Groups",
                showAssemblyGroups,
                BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    groupCount > 0
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    groupCount.ToString()),
                "Independent HybridCLR assembly outputs compiled in one generation session.");
            if (!showAssemblyGroups)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            int previousIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel++;
            using (BuildInspectorUi.BeginResponsiveLabelWidth())
            {
                EditorGUILayout.PropertyField(
                    assemblyOutputGroups,
                    new GUIContent("Configured Groups"),
                    includeChildren: true);
            }

            EditorGUI.indentLevel = previousIndent;
            BuildInspectorUi.DrawMutedText(
                "Each group is a deployment identity. Its DLL directory can be collected by a different content package; " +
                "the HybridCLR provider does not interpret business group names.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawAotMetadata()
        {
            bool ready = !string.IsNullOrWhiteSpace(
                ((HybridCLRBuildConfiguration)target).AOTDllOutputDirectoryPath);
            showAotMetadata = BuildInspectorUi.DrawFoldoutHeader(
                "Shared AOT Metadata",
                showAotMetadata,
                BuildInspectorUi.SafetyColor,
                new BuildInspectorStatus(
                    ready ? BuildInspectorTone.Ready : BuildInspectorTone.Warning,
                    ready ? "READY" : "REQUIRED"),
                "AOT metadata is shared by every assembly output group.");
            if (!showAotMetadata)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            using (BuildInspectorUi.BeginResponsiveLabelWidth())
            {
                EditorGUILayout.PropertyField(
                    aotDllOutputDirectory,
                    new GUIContent(
                        "AOT Metadata Directory",
                        "Build-exclusive directory below Assets for stripped AOT metadata and AOT.bytes."));
            }

            BuildInspectorUi.DrawMutedText(
                "All groups share this AOT metadata directory. It must not overlap any assembly output directory.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawProvisioning()
        {
            showProvisioning = BuildInspectorUi.DrawFoldoutHeader(
                "Toolchain Provisioning",
                showProvisioning,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    autoProvisionToolchain.boolValue
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Neutral,
                    autoProvisionToolchain.boolValue ? "AUTO" : "MANUAL"),
                "Controls whether build preflight may install or repair the HybridCLR toolchain.");
            if (!showProvisioning)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            EditorGUILayout.PropertyField(
                autoProvisionToolchain,
                new GUIContent(
                    "Auto-Provision Toolchain",
                    "Requires Git and network access to ProjectSettings/HybridCLRSettings.asset repositories."));
            BuildInspectorUi.DrawNotice(
                autoProvisionToolchain.boolValue
                    ? "Preflight may install or repair the matching HybridCLR toolchain. CI must provide Git and network access."
                    : "The matching toolchain must already exist. Run HybridCLRProvisioningCli before CI builds.",
                autoProvisionToolchain.boolValue
                    ? BuildInspectorTone.Info
                    : BuildInspectorTone.Warning);
            BuildInspectorUi.EndPanel();
        }

        private void DrawObfuzPolicy()
        {
            if (!(target is HybridCLRObfuzBuildConfiguration))
            {
                return;
            }

            bool assigned = obfuzBuildPolicy.objectReferenceValue != null;
            showObfuzPolicy = BuildInspectorUi.DrawFoldoutHeader(
                "Obfuz Build Policy",
                showObfuzPolicy,
                BuildInspectorUi.SafetyColor,
                new BuildInspectorStatus(
                    assigned
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    assigned ? "ASSIGNED" : "REQUIRED"),
                "Policy source for this HotUpdate provider. A Player Obfuz extension is optional, but both sources must reference the same policy asset.");
            if (!showObfuzPolicy)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            using (BuildInspectorUi.BeginResponsiveLabelWidth())
            {
                EditorGUILayout.PropertyField(
                    obfuzBuildPolicy,
                    new GUIContent(
                        "Obfuz Build Policy",
                        "Assign the same policy asset used by a selected Obfuz Player extension."));
            }

            BuildInspectorUi.DrawMutedText(
                "HotUpdate-only builds can resolve their Obfuz policy from this field without a Player invocation.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawProviderDetails()
        {
            bool obfuz = target is HybridCLRObfuzBuildConfiguration;
            showProviderDetails = BuildInspectorUi.DrawFoldoutHeader(
                "Provider Details",
                showProviderDetails,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    obfuz ? "OBFUZ" : "STANDARD"),
                "Provider behavior and limitations.");
            if (!showProviderDetails)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawProviderNotice();
            BuildInspectorUi.EndPanel();
        }

        private void DrawAdditionalFields()
        {
            showAdditionalFields = BuildInspectorSerializedFields.DrawSection(
                serializedObject,
                showAdditionalFields,
                BuildInspectorUi.AdvancedColor,
                "Provider-Specific Fields",
                "Serialized fields supplied by inherited or derived HybridCLR provider types. "
                + "The common Build Inspector does not need to know their field names.",
                new List<string>(ExplicitlyDrawnProperties).ToArray());
        }

        private void DrawAdvancedSettings()
        {
            showAdvanced = BuildInspectorUi.DrawFoldoutHeader(
                "Advanced",
                showAdvanced,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Neutral,
                    "POLICY"),
                "Incremental baseline behavior.");
            if (!showAdvanced)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawSubsectionLabel("Incremental Baseline");
            BuildInspectorUi.DrawMutedText(
                "Incremental builds consume a hashed Release baseline and never replace it. " +
                "A qualifying Clean Release Player build publishes the new baseline only after terminal success.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidation()
        {
            IReadOnlyList<string> issues = ValidateConfiguration();
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                issues.Count == 0
                    ? BuildInspectorUi.SafetyColor
                    : BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    issues.Count == 0
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Error,
                    issues.Count == 0
                        ? "READY"
                        : $"{issues.Count} ISSUE{(issues.Count == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (issues.Count == 0)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Authoring",
                    "Ready for preflight",
                    BuildInspectorTone.Ready);
                BuildInspectorUi.DrawMutedText(
                    "Package availability, toolchain compatibility, and output ownership are verified again at build preflight.");
            }
            else
            {
                for (int index = 0; index < issues.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        issues[index],
                        BuildInspectorTone.Error);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawProviderNotice()
        {
            if (target is HybridCLRObfuzBuildConfiguration)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Mode",
                    "HybridCLR + Obfuz",
                    BuildInspectorTone.Info);
                BuildInspectorUi.DrawNotice(
                    "HybridCLR + Obfuz reads Obfuz scope from this provider's policy. If an Obfuz Player extension is selected, it must use the same policy asset. Incremental mode consumes a matching Release baseline; incompatible Vendor layouts fall back to Clean.",
                    BuildInspectorTone.Info);
                return;
            }

            BuildInspectorUi.DrawStatusRow(
                "Mode",
                "Standard HybridCLR",
                BuildInspectorTone.Neutral);
            BuildInspectorUi.DrawMutedText(
                "This provider publishes assembly outputs without Obfuz hot-update DLL processing.");
        }

        private IReadOnlyList<string> ValidateConfiguration()
        {
            var issues = new List<string>();
            var config = (HybridCLRBuildConfiguration)target;
            ValidateAssemblyOutputGroups(config, issues);

            string aotPath = ValidateOutputDirectory(
                config.AOTDllOutputDirectoryPath,
                "AOT Metadata DLL Directory",
                issues);
            ValidateOutputSeparation(
                config.AssemblyOutputGroups,
                aotPath,
                issues);

            if (target is HybridCLRObfuzBuildConfiguration)
            {
                ObfuzBuildPolicy policy =
                    ((HybridCLRObfuzBuildConfiguration)target).ObfuzPolicy;
                if (policy == null)
                {
                    issues.Add(
                        "HybridCLR + Obfuz requires an ObfuzBuildPolicy.");
                }
                else
                {
                    issues.AddRange(policy.ValidateConfiguration());
                }

                if (!ObfuzIntegrator.IsBaseObfuzAvailable()
                    || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
                {
                    issues.Add(
                        "The HybridCLR + Obfuz provider requires compatible HybridCLR, Obfuz, and Obfuz4HybridCLR packages.");
                }
                else if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
                {
                    issues.Add("Obfuz Encryption VM is not compiled.");
                }
            }

            return issues;
        }

        private static void ValidateAssemblyOutputGroups(
            HybridCLRBuildConfiguration config,
            ICollection<string> issues)
        {
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups =
                config.AssemblyOutputGroups;
            if (groups.Count == 0)
            {
                issues.Add("At least one enabled assembly output group is required.");
                return;
            }

            if (groups.Count > HybridCLRBuildConfiguration.MaximumAssemblyOutputGroupCount)
            {
                issues.Add(
                    $"At most {HybridCLRBuildConfiguration.MaximumAssemblyOutputGroupCount} assembly output groups are supported.");
            }

            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            var assemblyNames = new HashSet<string>(StringComparer.Ordinal);
            var assemblyPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < groups.Count; index++)
            {
                HybridCLRAssemblyOutputGroup group = groups[index];
                string groupId = group.DeploymentGroupId ?? string.Empty;
                try
                {
                    BuildIdentityPolicy.ValidateBuildIdentifier(
                        groupId,
                        "assembly output group id");
                }
                catch (ArgumentException exception)
                {
                    issues.Add(exception.Message);
                }

                if (!string.IsNullOrEmpty(groupId) && !groupIds.Add(groupId))
                {
                    issues.Add($"assembly output group id '{groupId}' is configured more than once.");
                }

                IReadOnlyList<string> groupAssemblyNames =
                    group.AssemblyNames;
                if (groupAssemblyNames.Count == 0)
                {
                    issues.Add($"assembly output group '{groupId}' requires at least one assembly definition.");
                }

                foreach (string assemblyName in groupAssemblyNames)
                {
                    if (!assemblyNames.Add(assemblyName))
                    {
                        issues.Add(
                            $"Assembly '{assemblyName}' is assigned to more than one assembly output group.");
                    }
                }

                foreach (string assetPath in group.AssemblyAssetPaths)
                {
                    string normalized = assetPath.Replace('\\', '/');
                    if (!normalized.StartsWith("Assets/", StringComparison.Ordinal)
                        || !normalized.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(
                            $"assembly output group '{groupId}' assembly '{assetPath}' must be an .asmdef below Assets.");
                    }
                    else if (!assemblyPaths.Add(normalized))
                    {
                        issues.Add(
                            $"Assembly '{normalized}' is configured more than once.");
                    }
                }

                ValidateOutputDirectory(
                    group.DllOutputDirectoryPath,
                    $"assembly output group '{groupId}' output",
                    issues);
            }
        }

        private static void ValidateOutputSeparation(
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups,
            string aotPath,
            ICollection<string> issues)
        {
            var outputs = new List<(string Label, string Path)>();
            for (int index = 0; index < groups.Count; index++)
            {
                string path = groups[index].DllOutputDirectoryPath;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    outputs.Add((
                        $"assembly output group '{groups[index].DeploymentGroupId}'",
                        path.Replace('\\', '/').TrimEnd('/')));
                }
            }

            if (!string.IsNullOrWhiteSpace(aotPath))
            {
                outputs.Add(("AOT Metadata", aotPath.Replace('\\', '/').TrimEnd('/')));
            }

            for (int index = 0; index < outputs.Count; index++)
            {
                for (int otherIndex = index + 1; otherIndex < outputs.Count; otherIndex++)
                {
                    string left = outputs[index].Path;
                    string right = outputs[otherIndex].Path;
                    if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase)
                        || IsParentPath(left, right)
                        || IsParentPath(right, left))
                    {
                        issues.Add(
                            $"{outputs[index].Label} and {outputs[otherIndex].Label} output directories must not overlap.");
                    }
                }
            }
        }

        private static string ValidateOutputDirectory(
            string path,
            string label,
            ICollection<string> issues)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                issues.Add(label + " is required.");
                return null;
            }

            string normalized = path.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(normalized)
                || !normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                issues.Add(label + " must reference a folder below Assets.");
                return null;
            }

            return normalized.TrimEnd('/');
        }

        private static bool IsParentPath(string parent, string child)
        {
            return child.StartsWith(parent.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase);
        }

        private SerializedProperty Find(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"HybridCLRBuildConfiguration serialized property '{propertyName}' was not found.");
            }

            return property;
        }
    }

    [CustomPropertyDrawer(typeof(HybridCLRAssemblyOutputGroup))]
    internal sealed class HybridCLRAssemblyOutputGroupDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        private static readonly string[] OrderedFields =
        {
            HybridCLRAssemblyOutputGroup.EnabledPropertyName,
            HybridCLRAssemblyOutputGroup.DeploymentGroupIdPropertyName,
            HybridCLRAssemblyOutputGroup.CapabilityGatePropertyName,
            HybridCLRAssemblyOutputGroup.AssemblyDefinitionsPropertyName,
            HybridCLRAssemblyOutputGroup.DllOutputDirectoryPropertyName
        };

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded)
            {
                return height;
            }

            foreach (string fieldName in OrderedFields)
            {
                SerializedProperty child = property.FindPropertyRelative(fieldName);
                if (child != null)
                {
                    height += Spacing + EditorGUI.GetPropertyHeight(
                        child,
                        includeChildren: true);
                }
            }

            return height + Spacing;
        }

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            SerializedProperty groupId = property.FindPropertyRelative(
                HybridCLRAssemblyOutputGroup.DeploymentGroupIdPropertyName);
            SerializedProperty assemblies = property.FindPropertyRelative(
                HybridCLRAssemblyOutputGroup.AssemblyDefinitionsPropertyName);
            string groupName = string.IsNullOrWhiteSpace(groupId?.stringValue)
                ? "<Unnamed Group>"
                : groupId.stringValue;
            int assemblyCount = assemblies?.arraySize ?? 0;
            Rect foldoutRect = new Rect(
                position.x,
                position.y,
                position.width,
                EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                property.isExpanded,
                $"{groupName}  ({assemblyCount} {(assemblyCount == 1 ? "assembly" : "assemblies")})",
                toggleOnLabelClick: true);

            if (property.isExpanded)
            {
                float y = foldoutRect.yMax + Spacing;
                EditorGUI.indentLevel++;
                foreach (string fieldName in OrderedFields)
                {
                    SerializedProperty child = property.FindPropertyRelative(fieldName);
                    if (child == null)
                    {
                        continue;
                    }

                    float childHeight = EditorGUI.GetPropertyHeight(
                        child,
                        includeChildren: true);
                    Rect childRect = new Rect(
                        position.x,
                        y,
                        position.width,
                        childHeight);
                    EditorGUI.PropertyField(
                        childRect,
                        child,
                        GetFieldLabel(fieldName),
                        includeChildren: true);
                    y += childHeight + Spacing;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private static GUIContent GetFieldLabel(string fieldName)
        {
            if (fieldName == HybridCLRAssemblyOutputGroup.EnabledPropertyName)
            {
                return new GUIContent("Enabled");
            }

            if (fieldName == HybridCLRAssemblyOutputGroup.DeploymentGroupIdPropertyName)
            {
                return new GUIContent(
                    "Deployment Group ID",
                    "Stable lowercase identity used by logs, baselines, and output roles.");
            }

            if (fieldName == HybridCLRAssemblyOutputGroup.CapabilityGatePropertyName)
            {
                return new GUIContent(
                    "Capability Gate",
                    "Optional capability condition evaluated from the active Build Profile before this output group is generated.");
            }

            if (fieldName == HybridCLRAssemblyOutputGroup.AssemblyDefinitionsPropertyName)
            {
                return new GUIContent(
                    "Assembly Definitions",
                    "Project-owned asmdefs compiled into this output group.");
            }

            return new GUIContent(
                "DLL Output Directory",
                "Build-exclusive directory below Assets for this group's DLL.bytes files.");
        }
    }
}
