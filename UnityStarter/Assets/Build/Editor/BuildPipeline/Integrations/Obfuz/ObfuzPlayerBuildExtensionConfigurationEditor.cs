using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(ObfuzPlayerBuildExtensionConfiguration))]
    public sealed class ObfuzPlayerBuildExtensionConfigurationEditor :
        UnityEditor.Editor
    {
        private SerializedProperty buildPolicy;

        private bool showPolicy = true;
        private bool showProvisioning = true;
        private string providerId;
        private string providerError;
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();

        private void OnEnable()
        {
            buildPolicy = serializedObject.FindProperty("buildPolicy");
            wiring.Bind((ScriptableObject)target);
            ResolveProviderId();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            ResolveProviderId();

            var configuration =
                (ObfuzPlayerBuildExtensionConfiguration)target;
            ObfuzBuildPolicy policy = configuration.BuildPolicy;
            IReadOnlyList<string> policyErrors = policy == null
                ? Array.Empty<string>()
                : policy.ValidateConfiguration();
            BuildInspectorUi.DrawInspectorTitle(
                "Obfuz Player Extension",
                $"{target.GetType().Name}  •  {DisplayValue(providerId)}",
                BuildInspectorUi.PlayerColor,
                ResolveStatus(policy, policyErrors));
            wiring.Draw();

            DrawIdentity();
            DrawPolicy(policy, policyErrors);
            if (policy != null)
            {
                DrawProvisioning(policy);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawIdentity()
        {
            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue("Provider ID", providerId);
            DrawReadOnlyValue("Marker Type", target.GetType().FullName);
            if (!string.IsNullOrEmpty(providerError))
            {
                BuildInspectorUi.DrawNotice(
                    providerError,
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawPolicy(
            ObfuzBuildPolicy policy,
            IReadOnlyList<string> policyErrors)
        {
            showPolicy = BuildInspectorUi.DrawFoldoutHeader(
                "Build Policy",
                showPolicy,
                BuildInspectorUi.SetupColor,
                ResolvePolicyStatus(policy, policyErrors),
                "Selects the project-owned Obfuz scope and release rules for this Player build.");
            if (!showPolicy)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                buildPolicy,
                new GUIContent(
                    "Obfuz Build Policy",
                    "Required project-owned policy for Player and HotUpdate obfuscation."));
            if (policy == null)
            {
                BuildInspectorUi.DrawNotice(
                    "Assign an ObfuzBuildPolicy before building.",
                    BuildInspectorTone.Error);
                BuildInspectorUi.EndPanel();
                return;
            }

            DrawReadOnlyValue("Policy ID", policy.PolicyId);
            DrawReadOnlyValue(
                "Player Obfuscation",
                policy.EnablePlayerObfuscation ? "Enabled" : "Disabled");
            DrawReadOnlyValue(
                "HotUpdate Policy",
                policy.HotUpdatePolicy.ToString());
            DrawReadOnlyValue(
                "Pass Preset",
                policy.PassPreset.ToString());
            DrawReadOnlyValue(
                "Release Eligible",
                policy.EligibleForRelease ? "Yes" : "No");
            for (int index = 0; index < policyErrors.Count; index++)
            {
                BuildInspectorUi.DrawNotice(
                    policyErrors[index],
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawProvisioning(ObfuzBuildPolicy policy)
        {
            ObfuzProvisioningProfile profile = policy.ProvisioningProfile;
            showProvisioning = BuildInspectorUi.DrawFoldoutHeader(
                "Provisioning",
                showProvisioning,
                BuildInspectorUi.PlayerColor,
                new BuildInspectorStatus(
                    profile == null
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Ready,
                    profile == null ? "MANUAL" : "PROFILE"),
                "Provisioning is configured on the assigned ObfuzBuildPolicy.");
            if (!showProvisioning)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue(
                "Provisioning Source",
                profile == null
                    ? "Manual key files"
                    : "Profile: " + DisplayValue(profile.ProfileId));
            BuildInspectorUi.DrawMutedText(
                "Edit the provisioning profile on ObfuzBuildPolicy.");
            BuildInspectorUi.EndPanel();
        }

        private void ResolveProviderId()
        {
            providerId = string.Empty;
            providerError = null;
            try
            {
                var configuration =
                    (ObfuzPlayerBuildExtensionConfiguration)target;
                providerId = configuration.ProviderId?.Trim();
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    providerId,
                    "Player extension provider ID");
            }
            catch (Exception exception)
            {
                providerError = exception.Message;
            }
        }

        private static BuildInspectorStatus ResolveStatus(
            ObfuzBuildPolicy policy,
            IReadOnlyList<string> policyErrors)
        {
            if (policy == null)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "POLICY REQUIRED");
            }

            return policyErrors.Count == 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    "READY")
                : new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "POLICY BLOCKED");
        }

        private static BuildInspectorStatus ResolvePolicyStatus(
            ObfuzBuildPolicy policy,
            IReadOnlyList<string> policyErrors)
        {
            if (policy == null)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "REQUIRED");
            }

            return policyErrors.Count == 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    "READY")
                : new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "INVALID");
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private static string DisplayValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "<missing>" : value;
        }
    }
}
