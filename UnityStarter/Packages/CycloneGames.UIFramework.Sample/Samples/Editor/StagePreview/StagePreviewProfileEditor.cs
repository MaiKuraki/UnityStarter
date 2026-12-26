using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Editor.Presentation;
using CycloneGames.UIFramework.Samples.StagePreview;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.Editor
{
    [CustomEditor(typeof(StagePreviewProfile))]
    [CanEditMultipleObjects]
    public sealed class StagePreviewProfileEditor
        : UIPresentationProfileEditor
    {
        private SerializedProperty displayTitle;

        protected override void BindProperties()
        {
            base.BindProperties();
            displayTitle = serializedObject.FindProperty("displayTitle");
        }

        protected override void DrawExtensionFields()
        {
            if (displayTitle == null)
            {
                BindProperties();
            }

            bool expanded = InspectorUiUtility.DrawFoldoutHeader(
                "Sample Metadata",
                true,
                InspectorUiUtility.SetupColor,
                "SAMPLE",
                InspectorUiUtility.KeyColor,
                "Sample-owned profile metadata shown alongside the base policy fields.");
            if (!expanded)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(displayTitle);
            InspectorUiUtility.DrawMutedText(
                "Capability key and backend configuration editing is inherited from the framework profile inspector.");
            InspectorUiUtility.EndPanel();
        }
    }
}
