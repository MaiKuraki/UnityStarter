using System;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Shared Inspector for Player extension markers.</summary>
    [CustomEditor(typeof(PlayerBuildExtensionConfiguration), editorForChildClasses: true)]
    public sealed class PlayerBuildExtensionConfigurationEditor : UnityEditor.Editor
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
                    "MARKER");
            BuildInspectorUi.DrawInspectorTitle(
                "Player Build Extension",
                $"{target.GetType().Name}"
                + (string.IsNullOrWhiteSpace(providerId)
                    ? string.Empty
                    : $"  •  {providerId}"),
                BuildInspectorUi.PlayerColor,
                status);
            wiring.Draw();

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue("Provider ID", providerId);
            DrawReadOnlyValue("Marker Type", target.GetType().FullName);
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
                "All serialized fields declared by this Player build extension marker, including inherited and subclass fields.");
            if (BuildInspectorSerializedFields.Collect(serializedObject).Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "This marker declares no serialized provider settings. Vendor parameters remain in vendor-owned settings.",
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
                var configuration =
                    (PlayerBuildExtensionConfiguration)target;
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
