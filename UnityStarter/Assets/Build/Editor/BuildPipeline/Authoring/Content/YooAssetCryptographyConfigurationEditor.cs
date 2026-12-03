using System;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Fallback Inspector for YooAsset cryptography configurations. Concrete
    /// provider editors may override this editor when they need a specialized layout.
    /// </summary>
    [CustomEditor(
        typeof(YooAssetCryptographyConfiguration),
        editorForChildClasses: true)]
    public sealed class YooAssetCryptographyConfigurationEditor :
        UnityEditor.Editor
    {
        private bool showCryptographyFields = true;
        private string adapterId;
        private string providerError;
        private YooAssetCryptographyAvailability availability;

        private void OnEnable()
        {
            RefreshAvailability();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            BuildInspectorStatus status = availability.IsAvailable
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    "AVAILABLE")
                : !string.IsNullOrEmpty(providerError)
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Error,
                        "INVALID")
                    : new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        availability.Status.ToString().ToUpperInvariant());
            BuildInspectorUi.DrawInspectorTitle(
                "YooAsset Cryptography",
                $"{target.GetType().Name}"
                + (string.IsNullOrWhiteSpace(adapterId)
                    ? string.Empty
                    : $"  •  {adapterId}"),
                BuildInspectorUi.AdvancedColor,
                status);

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                "Adapter",
                string.IsNullOrWhiteSpace(adapterId) ? "<invalid>" : adapterId,
                availability.IsAvailable
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning);
            BuildInspectorUi.DrawStatusRow(
                "Runtime Contract",
                string.IsNullOrWhiteSpace(
                    availability.RuntimeDecryptContractId)
                    ? "<unresolved>"
                    : availability.RuntimeDecryptContractId,
                availability.IsAvailable
                    ? BuildInspectorTone.Info
                    : BuildInspectorTone.Neutral);
            if (!string.IsNullOrWhiteSpace(availability.Diagnostic))
            {
                BuildInspectorUi.DrawNotice(
                    availability.Diagnostic,
                    availability.IsAvailable
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Warning);
            }

            if (!string.IsNullOrEmpty(providerError))
            {
                BuildInspectorUi.DrawNotice(providerError, BuildInspectorTone.Error);
            }

            BuildInspectorUi.DrawNotice(
                "Store only non-secret policy references in this asset. Keys and credentials belong in a dedicated secret store.",
                BuildInspectorTone.Warning);
            BuildInspectorUi.EndPanel();

            showCryptographyFields = BuildInspectorSerializedFields.DrawSection(
                serializedObject,
                showCryptographyFields,
                BuildInspectorUi.AdvancedColor,
                "Provider-Specific Fields",
                "All serialized fields declared by this cryptography configuration, including inherited and subclass fields.");
            if (BuildInspectorSerializedFields.Collect(serializedObject).Count == 0)
            {
                BuildInspectorUi.DrawNotice(
                    "This cryptography configuration declares no serialized fields.",
                    BuildInspectorTone.Info);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void RefreshAvailability()
        {
            adapterId = string.Empty;
            providerError = null;
            availability = default;
            try
            {
                var configuration = (YooAssetCryptographyConfiguration)target;
                adapterId = configuration.AdapterId?.Trim();
                availability =
                    YooAssetCryptographyAuthoringCatalog.Inspect(configuration);
            }
            catch (Exception exception)
            {
                providerError = exception.Message;
            }
        }
    }
}
