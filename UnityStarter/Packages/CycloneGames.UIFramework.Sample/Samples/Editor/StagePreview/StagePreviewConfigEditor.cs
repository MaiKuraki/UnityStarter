using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Editor.Presentation;
using CycloneGames.UIFramework.Samples.StagePreview;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.Editor
{
    [CustomEditor(typeof(StagePreviewConfig))]
    [CanEditMultipleObjects]
    public sealed class StagePreviewConfigEditor
        : UIPresentationCompositionConfigEditor
    {
        private SerializedProperty spinSpeedDegreesPerSecond;
        private SerializedProperty backgroundColor;
        private SerializedProperty fieldOfView;

        protected override void BindProperties()
        {
            base.BindProperties();
            spinSpeedDegreesPerSecond =
                serializedObject.FindProperty("spinSpeedDegreesPerSecond");
            backgroundColor =
                serializedObject.FindProperty("backgroundColor");
            fieldOfView = serializedObject.FindProperty("fieldOfView");
        }

        protected override void DrawExtensionFields()
        {
            if (spinSpeedDegreesPerSecond == null)
            {
                BindProperties();
            }

            bool expanded = InspectorUiUtility.DrawFoldoutHeader(
                "Stage Preview",
                true,
                InspectorUiUtility.RuntimeColor,
                "STAGE",
                InspectorUiUtility.KeyColor,
                "Sample stage fields published as open parameter keys.");
            if (!expanded)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(spinSpeedDegreesPerSecond);
            EditorGUILayout.PropertyField(backgroundColor);
            EditorGUILayout.PropertyField(fieldOfView);
            InspectorUiUtility.DrawMutedText(
                "Values are collected through UIPresentationParameterSet; the backend never reads serialized fields during activation.");
            InspectorUiUtility.EndPanel();
        }

        protected override void DrawFooter()
        {
            if (target is StagePreviewConfig config)
            {
                string binding = string.IsNullOrEmpty(config.ResourceBindingId)
                    ? "<default>"
                    : config.ResourceBindingId;
                InspectorUiUtility.DrawMutedText(
                    "Resource binding id: " + binding);
            }
        }
    }
}
