using System;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Fallback Inspector for third-party Atlas Pipeline providers.
    /// More specific provider editors take precedence for their concrete types.
    /// </summary>
    [CustomEditor(
        typeof(AtlasPipelineBuildConfiguration),
        editorForChildClasses: true)]
    public sealed class AtlasPipelineBuildConfigurationEditor :
        UnityEditor.Editor
    {
        private const string ModePropertyName = "mode";

        private SerializedProperty mode;
        private bool showMode = true;
        private bool showProviderFields = true;
        private string providerId;
        private string providerError;
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();

        private void OnEnable()
        {
            mode = serializedObject.FindProperty(ModePropertyName);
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
                "Atlas Pipeline Provider",
                $"{target.GetType().Name}"
                + (string.IsNullOrWhiteSpace(providerId)
                    ? string.Empty
                    : $"  •  {providerId}"),
                BuildInspectorUi.ContentColor,
                status);
            wiring.Draw();

            BuildInspectorUi.BeginPanel();
            DrawReadOnlyValue("Provider ID", providerId);
            DrawReadOnlyValue("Configuration Type", target.GetType().FullName);
            if (!string.IsNullOrEmpty(providerError))
            {
                BuildInspectorUi.DrawNotice(
                    providerError,
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();

            showMode = BuildInspectorUi.DrawFoldoutHeader(
                "Processing Mode",
                showMode,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    FormatMode((AtlasPipelineBuildMode)mode.enumValueIndex)),
                "Controls whether this Atlas provider validates only, generates outputs, or remains inactive.");
            if (showMode)
            {
                BuildInspectorUi.BeginPanel();
                BuildInspectorUi.DrawResponsivePropertyField(
                    mode,
                    new GUIContent(
                        "Mode",
                        "Disabled performs no provider lookup. ValidateOnly never writes files. Generate validates and then executes the provider."));
                BuildInspectorUi.EndPanel();
            }

            showProviderFields = BuildInspectorSerializedFields.DrawSection(
                serializedObject,
                showProviderFields,
                BuildInspectorUi.AdvancedColor,
                "Provider-Specific Fields",
                "Serialized fields declared by this provider configuration, including inherited and subclass fields.",
                ModePropertyName);
            if (BuildInspectorSerializedFields.Collect(
                    serializedObject,
                    ModePropertyName).Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "This provider configuration declares no additional serialized fields.",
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
                var configuration = (AtlasPipelineBuildConfiguration)target;
                providerId = configuration.ProviderId?.Trim();
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    providerId,
                    "Atlas Pipeline provider ID");
            }
            catch (Exception exception)
            {
                providerError = exception.Message;
            }
        }

        private static string FormatMode(AtlasPipelineBuildMode buildMode)
        {
            switch (buildMode)
            {
                case AtlasPipelineBuildMode.Disabled:
                    return "Disabled";
                case AtlasPipelineBuildMode.ValidateOnly:
                    return "Validate Only";
                case AtlasPipelineBuildMode.Generate:
                    return "Generate";
                default:
                    return "<invalid>";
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
