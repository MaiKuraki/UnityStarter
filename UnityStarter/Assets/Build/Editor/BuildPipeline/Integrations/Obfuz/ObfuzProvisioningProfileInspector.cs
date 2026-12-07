using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(ObfuzProvisioningProfile))]
    public sealed class ObfuzProvisioningProfileInspector : UnityEditor.Editor
    {
        private SerializedProperty profileId;
        private SerializedProperty activationEnvironmentVariable;
        private SerializedProperty activationValue;
        private SerializedProperty staticSecretEnvironmentVariable;
        private SerializedProperty dynamicSecretEnvironmentVariable;
        private SerializedProperty requireDynamicSecret;

        private bool showIdentity = true;
        private bool showSecrets = true;
        private bool showValidation = true;

        private void OnEnable()
        {
            profileId = serializedObject.FindProperty("profileId");
            activationEnvironmentVariable =
                serializedObject.FindProperty("activationEnvironmentVariable");
            activationValue =
                serializedObject.FindProperty("activationValue");
            staticSecretEnvironmentVariable =
                serializedObject.FindProperty("staticSecretEnvironmentVariable");
            dynamicSecretEnvironmentVariable =
                serializedObject.FindProperty("dynamicSecretEnvironmentVariable");
            requireDynamicSecret =
                serializedObject.FindProperty("requireDynamicSecret");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var profile = (ObfuzProvisioningProfile)target;
            IReadOnlyList<string> errors = profile.ValidateConfiguration();
            List<string> warnings = BuildWarnings(profile);
            BuildInspectorStatus status = errors.Count > 0
                ? new BuildInspectorStatus(BuildInspectorTone.Error, "BLOCKED")
                : warnings.Count > 0
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        warnings.Count + " WARNING"
                        + (warnings.Count == 1 ? string.Empty : "S"))
                    : new BuildInspectorStatus(BuildInspectorTone.Ready, "READY");

            BuildInspectorUi.DrawInspectorTitle(
                "Obfuz Provisioning Profile",
                $"{DisplayValue(profile.ProfileId)}  •  {GetActivationSummary(profile)}",
                BuildInspectorUi.SafetyColor,
                status);

            DrawIdentitySection(profile, errors);
            DrawSecretSection(profile);

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(errors, warnings);
        }

        private void DrawIdentitySection(
            ObfuzProvisioningProfile profile,
            IReadOnlyList<string> errors)
        {
            bool activationConfigured =
                !string.IsNullOrEmpty(profile.ActivationEnvironmentVariable)
                && !string.IsNullOrEmpty(profile.ActivationValue);
            bool alwaysEnvironment =
                string.IsNullOrEmpty(profile.ActivationEnvironmentVariable);
            showIdentity = BuildInspectorUi.DrawFoldoutHeader(
                "Profile Identity",
                showIdentity,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    activationConfigured || alwaysEnvironment
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Error,
                    alwaysEnvironment
                        ? "ALWAYS ENV"
                        : activationConfigured
                            ? "ACTIVATION"
                            : "INCOMPLETE"),
                "Names and activation rules only. Secret values are never serialized.");
            if (!showIdentity)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                profileId,
                new GUIContent(
                    "Profile ID",
                    "Stable non-secret identity used in logs and build evidence."));
            BuildInspectorUi.DrawResponsivePropertyField(
                activationEnvironmentVariable,
                new GUIContent(
                    "Activation Variable",
                    "Environment variable that activates environment-backed secrets. Leave empty to always use environment variables."));
            using (new EditorGUI.DisabledScope(
                       string.IsNullOrEmpty(
                           activationEnvironmentVariable.stringValue)))
            {
                BuildInspectorUi.DrawResponsivePropertyField(
                    activationValue,
                    new GUIContent(
                        "Activation Value",
                        "Required value of the activation environment variable."));
            }

            BuildInspectorUi.DrawMutedText(
                alwaysEnvironment
                    ? "Every build using this profile requires environment-provided secrets."
                    : "Development and Local Release Preview may use persisted Obfuz seeds when the activation value is absent. Release builds fail closed.");
            DrawErrors(errors);
            BuildInspectorUi.EndPanel();
        }

        private void DrawSecretSection(ObfuzProvisioningProfile profile)
        {
            showSecrets = BuildInspectorUi.DrawFoldoutHeader(
                "Secret Environment",
                showSecrets,
                BuildInspectorUi.PlayerColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    requireDynamicSecret.boolValue
                        ? "STATIC + DYNAMIC"
                        : "STATIC"),
                "Only environment variable names are stored. Values are read by the build process and never displayed.");
            if (!showSecrets)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                staticSecretEnvironmentVariable,
                new GUIContent(
                    "Static Secret Variable",
                    "Environment variable containing the static Obfuz secret seed."));
            BuildInspectorUi.DrawResponsivePropertyField(
                dynamicSecretEnvironmentVariable,
                new GUIContent(
                    "Dynamic Secret Variable",
                    "Environment variable containing the dynamic Obfuz secret seed."));
            BuildInspectorUi.DrawResponsivePropertyField(
                requireDynamicSecret,
                new GUIContent(
                    "Require Dynamic Secret",
                    "Fail an activated profile when the dynamic secret variable is absent."));

            DrawEnvironmentPresence(
                "Static secret",
                profile.StaticSecretEnvironmentVariable,
                required: true);
            DrawEnvironmentPresence(
                "Dynamic secret",
                profile.DynamicSecretEnvironmentVariable,
                required: profile.RequireDynamicSecret);
            DrawEnvironmentPresence(
                "Profile activation",
                profile.ActivationEnvironmentVariable,
                required: false,
                expectedValue: profile.ActivationValue);

            BuildInspectorUi.DrawMutedText(
                "Presence is evaluated in the current Editor process. Secret values are never shown or copied into this asset.");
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
                            : "READY"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (errors.Count == 0 && warnings.Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "Profile syntax is valid. Release activation and required secret presence are checked again by Build preflight.",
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

            BuildInspectorUi.DrawMutedText(
                "The Build pipeline verifies the persisted Obfuz VM contract before executing any invocation. Use Obfuz > GenerateEncryptionVM only when changing the VM algorithm contract.");
            BuildInspectorUi.EndPanel();
        }

        private static List<string> BuildWarnings(
            ObfuzProvisioningProfile profile)
        {
            var warnings = new List<string>();
            string activationVariable = profile.ActivationEnvironmentVariable;
            if (!string.IsNullOrEmpty(activationVariable))
            {
                string value = Environment.GetEnvironmentVariable(
                    activationVariable)?.Trim();
                if (!string.Equals(
                        value,
                        profile.ActivationValue,
                        StringComparison.Ordinal))
                {
                    warnings.Add(
                        $"Activation variable '{activationVariable}' does not match '{profile.ActivationValue}' in this Editor process. Release builds require it.");
                }
            }

            if (!HasEnvironmentValue(profile.StaticSecretEnvironmentVariable))
            {
                warnings.Add(
                    $"Static secret variable '{profile.StaticSecretEnvironmentVariable}' is not present in this Editor process.");
            }

            if (profile.RequireDynamicSecret
                && !HasEnvironmentValue(
                    profile.DynamicSecretEnvironmentVariable))
            {
                warnings.Add(
                    $"Dynamic secret variable '{profile.DynamicSecretEnvironmentVariable}' is required but not present in this Editor process.");
            }

            return warnings;
        }

        private static void DrawEnvironmentPresence(
            string label,
            string variableName,
            bool required,
            string expectedValue = null)
        {
            if (string.IsNullOrWhiteSpace(variableName))
            {
                BuildInspectorUi.DrawNotice(
                    label + ": variable name is empty.",
                    required
                        ? BuildInspectorTone.Error
                        : BuildInspectorTone.Neutral);
                return;
            }

            string actualValue =
                Environment.GetEnvironmentVariable(variableName)?.Trim();
            bool hasValue = !string.IsNullOrWhiteSpace(actualValue);
            bool matches = expectedValue == null
                || string.Equals(
                    actualValue,
                    expectedValue,
                    StringComparison.Ordinal);
            BuildInspectorUi.DrawNotice(
                label + ": '" + variableName + "' is "
                + (hasValue
                    ? expectedValue == null
                        ? "present"
                        : matches ? "present and active" : "present but not active"
                    : "not present")
                + ".",
                hasValue && matches
                    ? BuildInspectorTone.Ready
                    : required ? BuildInspectorTone.Warning : BuildInspectorTone.Neutral);
        }

        private static bool HasEnvironmentValue(string variableName)
        {
            return !string.IsNullOrWhiteSpace(variableName)
                && !string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable(variableName));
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

        private static string GetActivationSummary(
            ObfuzProvisioningProfile profile)
        {
            return string.IsNullOrEmpty(profile.ActivationEnvironmentVariable)
                ? "environment-only"
                : profile.ActivationEnvironmentVariable + "="
                  + profile.ActivationValue;
        }

        private static string DisplayValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "<missing>" : value;
        }
    }
}
