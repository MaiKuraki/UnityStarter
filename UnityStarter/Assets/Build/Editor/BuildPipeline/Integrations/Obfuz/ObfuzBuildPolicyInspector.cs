using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(ObfuzBuildPolicy))]
    public sealed class ObfuzBuildPolicyInspector : UnityEditor.Editor
    {
        private SerializedProperty policyId;
        private SerializedProperty enablePlayerObfuscation;
        private SerializedProperty hotUpdatePolicy;
        private SerializedProperty passPreset;
        private SerializedProperty provisioningProfile;
        private SerializedProperty dynamicKeyPackageOutputPath;
        private SerializedProperty eligibleForRelease;
        private SerializedProperty allowReleaseWithoutObfuscation;

        private bool showScope = true;
        private bool showProvisioning = true;
        private bool showValidation = true;

        private void OnEnable()
        {
            policyId = serializedObject.FindProperty("policyId");
            enablePlayerObfuscation =
                serializedObject.FindProperty("enablePlayerObfuscation");
            hotUpdatePolicy =
                serializedObject.FindProperty("hotUpdatePolicy");
            passPreset = serializedObject.FindProperty("passPreset");
            provisioningProfile =
                serializedObject.FindProperty("provisioningProfile");
            dynamicKeyPackageOutputPath =
                serializedObject.FindProperty("dynamicKeyPackageOutputPath");
            eligibleForRelease =
                serializedObject.FindProperty("eligibleForRelease");
            allowReleaseWithoutObfuscation =
                serializedObject.FindProperty("allowReleaseWithoutObfuscation");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var policy = (ObfuzBuildPolicy)target;
            IReadOnlyList<string> errors = policy.ValidateConfiguration();
            List<string> warnings = BuildWarnings(policy);
            BuildInspectorStatus status = errors.Count > 0
                ? new BuildInspectorStatus(BuildInspectorTone.Error, "BLOCKED")
                : warnings.Count > 0
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        warnings.Count + " WARNING"
                        + (warnings.Count == 1 ? string.Empty : "S"))
                    : new BuildInspectorStatus(BuildInspectorTone.Ready, "READY");

            BuildInspectorUi.DrawInspectorTitle(
                "Obfuz Build Policy",
                $"{DisplayValue(policy.PolicyId)}  •  {GetScopeSummary(policy)}",
                BuildInspectorUi.SafetyColor,
                status);

            DrawScopeSection(policy, errors);
            DrawProvisioningSection(policy);

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(errors, warnings);
        }

        private void DrawScopeSection(
            ObfuzBuildPolicy policy,
            IReadOnlyList<string> errors)
        {
            showScope = BuildInspectorUi.DrawFoldoutHeader(
                "Build Scope",
                showScope,
                BuildInspectorUi.PlayerColor,
                new BuildInspectorStatus(
                    GetScopeTone(policy),
                    GetScopeStatus(policy)),
                "Selects Player and HotUpdate obfuscation for this build profile.");
            if (!showScope)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                policyId,
                new GUIContent(
                    "Policy ID",
                    "Stable non-secret identity used in logs and build evidence."));
            BuildInspectorUi.DrawResponsivePropertyField(
                enablePlayerObfuscation,
                new GUIContent(
                    "Player Obfuscation",
                    "Applies the selected Obfuz pass preset to Player assemblies."));
            BuildInspectorUi.DrawResponsivePropertyField(
                hotUpdatePolicy,
                new GUIContent(
                    "HotUpdate Policy",
                    "Inherit uses the selected HotUpdate provider. Required and Forbidden enforce a provider match."));
            BuildInspectorUi.DrawResponsivePropertyField(
                passPreset,
                new GUIContent(
                    "Pass Preset",
                    "Run-scoped Obfuz pass selection. Vendor Settings preserves the persisted ProjectSettings/Obfuz.asset values."));
            BuildInspectorUi.DrawResponsivePropertyField(
                eligibleForRelease,
                new GUIContent(
                    "Eligible For Release",
                    "Allows this policy to be selected by a formal Release build."));
            BuildInspectorUi.DrawResponsivePropertyField(
                allowReleaseWithoutObfuscation,
                new GUIContent(
                    "Allow Release Without Obfuz",
                    "Permit a Release build when Player or HotUpdate obfuscation is disabled."));
            DrawErrors(errors);
            if (allowReleaseWithoutObfuscation.boolValue)
            {
                BuildInspectorUi.DrawNotice(
                    "This policy permits a Release build without full Obfuz coverage. The exception is included in build evidence.",
                    BuildInspectorTone.Warning);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawProvisioningSection(ObfuzBuildPolicy policy)
        {
            showProvisioning = BuildInspectorUi.DrawFoldoutHeader(
                "Provisioning",
                showProvisioning,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    policy.ProvisioningProfile == null
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Ready,
                    policy.ProvisioningProfile == null
                        ? "MANUAL"
                        : "PROFILE"),
                "Optional environment-backed secret provisioning. Key files can also be managed manually.");
            if (!showProvisioning)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                provisioningProfile,
                new GUIContent(
                    "Provisioning Profile",
                    "Optional project-owned profile that reads secret seeds from environment variables."));
            BuildInspectorUi.DrawResponsivePropertyField(
                dynamicKeyPackageOutputPath,
                new GUIContent(
                    "Dynamic-Key Package",
                    "Project-relative .bin artifact published through the build transaction. Keep it outside Assets so Unity does not bundle or import it."));
            BuildInspectorUi.DrawMutedText(
                "Without a profile, Obfuz uses the persisted development seeds and existing key files. Release builds should normally use a protected provisioning profile.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(
            IReadOnlyList<string> errors,
            IReadOnlyList<string> warnings)
        {
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    errors.Count > 0
                        ? BuildInspectorTone.Error
                        : warnings.Count > 0
                            ? BuildInspectorTone.Warning
                            : BuildInspectorTone.Ready,
                    errors.Count > 0
                        ? errors.Count + " ERROR"
                          + (errors.Count == 1 ? string.Empty : "S")
                        : warnings.Count > 0
                            ? warnings.Count + " WARNING"
                              + (warnings.Count == 1 ? string.Empty : "S")
                            : "READY"),
                "Policy syntax and release requirements.");
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (errors.Count == 0 && warnings.Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "The policy is syntactically valid. Provider consistency and release scope are checked again during Build preflight.",
                    BuildInspectorTone.Ready);
            }
            else
            {
                for (int index = 0; index < errors.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        errors[index],
                        BuildInspectorTone.Error);
                }

                for (int index = 0; index < warnings.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        warnings[index],
                        BuildInspectorTone.Warning);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private static List<string> BuildWarnings(ObfuzBuildPolicy policy)
        {
            var warnings = new List<string>();
            if (policy.ProvisioningProfile == null
                && (policy.EnablePlayerObfuscation
                    || policy.HotUpdatePolicy
                    != ObfuzHotUpdatePolicy.Forbidden))
            {
                warnings.Add(
                    "No provisioning profile is assigned. Existing key files and persisted development seeds will be used.");
            }

            if (policy.PassPreset == ObfuzPassPreset.Disabled
                && policy.HotUpdatePolicy == ObfuzHotUpdatePolicy.Inherit)
            {
                warnings.Add(
                    "Pass Preset Disabled is incompatible with an inherited HotUpdate Obfuz provider. Build preflight will reject that combination.");
            }

            return warnings;
        }

        private static BuildInspectorTone GetScopeTone(ObfuzBuildPolicy policy)
        {
            if (policy.PassPreset == ObfuzPassPreset.Disabled
                && (policy.EnablePlayerObfuscation
                    || policy.HotUpdatePolicy
                    == ObfuzHotUpdatePolicy.Required))
            {
                return BuildInspectorTone.Error;
            }

            if (!policy.EnablePlayerObfuscation
                || policy.HotUpdatePolicy == ObfuzHotUpdatePolicy.Forbidden)
            {
                return BuildInspectorTone.Warning;
            }

            return BuildInspectorTone.Ready;
        }

        private static string GetScopeStatus(ObfuzBuildPolicy policy)
        {
            if (!policy.EnablePlayerObfuscation
                && policy.HotUpdatePolicy == ObfuzHotUpdatePolicy.Forbidden)
            {
                return "DISABLED";
            }

            if (policy.EnablePlayerObfuscation
                && policy.HotUpdatePolicy == ObfuzHotUpdatePolicy.Required)
            {
                return "FULL";
            }

            return "CUSTOM";
        }

        private static string GetScopeSummary(ObfuzBuildPolicy policy)
        {
            return "Player=" + (policy.EnablePlayerObfuscation
                    ? "Enabled"
                    : "Disabled")
                + " • HotUpdate=" + policy.HotUpdatePolicy;
        }

        private static void DrawErrors(IReadOnlyList<string> errors)
        {
            for (int index = 0; index < errors.Count; index++)
            {
                BuildInspectorUi.DrawNotice(
                    errors[index],
                    BuildInspectorTone.Error);
            }
        }

        private static string DisplayValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "<missing>" : value;
        }
    }
}
