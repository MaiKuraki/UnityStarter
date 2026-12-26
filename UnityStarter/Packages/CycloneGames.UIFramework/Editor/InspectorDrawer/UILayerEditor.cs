// Copyright (c) CycloneGames
// Licensed under the MIT License.

using CycloneGames.UIFramework.Runtime;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor
{
    [CustomEditor(typeof(UILayer), true)]
    [CanEditMultipleObjects]
    public sealed class UILayerEditor : UnityEditor.Editor
    {
        private SerializedProperty _configuration;
        private bool _showAuthoring = true;
        private bool _showRuntime = true;

        private void OnEnable()
        {
            _configuration = serializedObject.FindProperty("configuration");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            UILayerConfiguration configuration = _configuration.hasMultipleDifferentValues
                ? null
                : _configuration.objectReferenceValue as UILayerConfiguration;
            bool hasConfiguration = _configuration.hasMultipleDifferentValues || configuration != null;
            bool isValid = _configuration.hasMultipleDifferentValues
                || (configuration != null && configuration.IsValid);
            string subtitle = configuration != null && configuration.IsValid
                ? "Layer id: " + configuration.LayerID
                : "Ordered owner for a group of UI windows";
            InspectorUiUtility.DrawInspectorTitle(
                "UI Layer",
                subtitle,
                InspectorUiUtility.SetupColor);

            _showAuthoring = InspectorUiUtility.DrawFoldoutHeader(
                "Layer Authoring",
                _showAuthoring,
                InspectorUiUtility.SetupColor,
                hasConfiguration && isValid ? "READY" : "REQUIRED",
                hasConfiguration && isValid
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.WarningColor);
            if (_showAuthoring)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(_configuration, new GUIContent(
                    "Layer Configuration",
                    "Layer definition asset that owns the stable Layer ID used by window configuration and runtime lookup."));
                if (!_configuration.hasMultipleDifferentValues)
                {
                    if (configuration == null)
                    {
                        EditorGUILayout.HelpBox(
                            "A UILayerConfiguration asset is required. Each UIRoot must bind every configuration to exactly one UILayer.",
                            MessageType.Warning);
                    }
                    else if (!configuration.IsValid)
                    {
                        EditorGUILayout.HelpBox(
                            "The assigned UILayerConfiguration requires a non-empty Layer ID.",
                            MessageType.Warning);
                    }
                }

                InspectorUiUtility.EndPanel();
            }

            string runtimeBadge = EditorApplication.isPlaying ? "LIVE" : "PLAY MODE";
            _showRuntime = InspectorUiUtility.DrawFoldoutHeader(
                "Runtime Status",
                _showRuntime,
                InspectorUiUtility.RuntimeColor,
                runtimeBadge,
                EditorApplication.isPlaying
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.NeutralColor);
            if (_showRuntime)
            {
                InspectorUiUtility.BeginPanel();
                if (EditorApplication.isPlaying && !serializedObject.isEditingMultipleObjects)
                {
                    UILayer layer = target as UILayer;
                    string layerID = layer != null ? layer.LayerID : string.Empty;
                    string displayName = layer != null ? layer.DisplayName : string.Empty;
                    InspectorUiUtility.DrawStatusRow(
                        "Registered Windows",
                        layer == null ? "Unavailable" : layer.WindowCount.ToString(),
                        InspectorUiUtility.SuccessColor);
                    InspectorUiUtility.DrawStatusRow(
                        "Layer ID",
                        string.IsNullOrWhiteSpace(layerID) ? "Unassigned" : layerID,
                        string.IsNullOrWhiteSpace(layerID)
                            ? InspectorUiUtility.WarningColor
                            : InspectorUiUtility.SetupColor);
                    InspectorUiUtility.DrawStatusRow(
                        "Display Name",
                        string.IsNullOrWhiteSpace(displayName) ? "Unassigned" : displayName,
                        string.IsNullOrWhiteSpace(displayName)
                            ? InspectorUiUtility.WarningColor
                            : InspectorUiUtility.NeutralColor);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Enter Play Mode to inspect the registered window count. Runtime values refresh only when Unity repaints this Inspector.",
                        MessageType.Info);
                }

                InspectorUiUtility.EndPanel();
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
