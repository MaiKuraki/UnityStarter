using System;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Fallback Inspector for third-party hot-update provider configurations.
    /// More specific provider editors take precedence for their concrete types.
    /// </summary>
    [CustomEditor(typeof(HotUpdateBuildConfiguration), editorForChildClasses: true)]
    public sealed class HotUpdateBuildConfigurationEditor : UnityEditor.Editor
    {
        private bool showProviderFields = true;
        private string providerId;
        private string providerError;
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();

        private void OnEnable()
        {
            wiring.Bind((ScriptableObject)target);
            ResolveProviderId();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            ResolveProviderId();

            BuildInspectorStatus status = !string.IsNullOrEmpty(providerError)
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "INVALID")
                : new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    "PROVIDER");
            BuildInspectorUi.DrawInspectorTitle(
                "Hot Update Provider",
                $"{target.GetType().Name}"
                + (string.IsNullOrWhiteSpace(providerId)
                    ? string.Empty
                    : $"  •  {providerId}"),
                BuildInspectorUi.HotUpdateColor,
                status);
            wiring.Draw();

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue("Provider ID", providerId);
            DrawReadOnlyValue("Configuration Type", target.GetType().FullName);
            if (!string.IsNullOrEmpty(providerError))
            {
                BuildInspectorUi.DrawNotice(providerError, BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();

            showProviderFields = BuildInspectorSerializedFields.DrawSection(
                serializedObject,
                showProviderFields,
                BuildInspectorUi.AdvancedColor,
                "Provider-Specific Fields",
                "All serialized fields declared by this provider configuration, including inherited and subclass fields.");
            if (BuildInspectorSerializedFields.Collect(serializedObject).Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "This provider configuration declares no serialized fields.",
                    BuildInspectorTone.Info);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void ResolveProviderId()
        {
            providerId = string.Empty;
            providerError = null;
            try
            {
                var configuration = (HotUpdateBuildConfiguration)target;
                providerId = configuration.ProviderId?.Trim();
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    providerId,
                    "Hot-update provider ID");
            }
            catch (Exception exception)
            {
                providerError = exception.Message;
            }
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }
    }
}
