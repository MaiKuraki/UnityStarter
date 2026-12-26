using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Editor.Presentation;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor.Presentation.UniversalRenderPipeline
{
    [CustomEditor(typeof(URPCompositionConfig), true)]
    [CanEditMultipleObjects]
    public class URPCompositionConfigEditor
        : UIPresentationCompositionConfigEditor
    {
        private SerializedProperty outputFormat;
        private SerializedProperty aspectPolicy;
        private SerializedProperty bloomIntensity;
        private SerializedProperty bloomThreshold;
        private SerializedProperty bloomScatter;
        private SerializedProperty postExposure;
        private SerializedProperty contrast;
        private SerializedProperty saturation;

        protected override void BindProperties()
        {
            base.BindProperties();
            outputFormat = serializedObject.FindProperty("outputFormat");
            aspectPolicy = serializedObject.FindProperty("aspectPolicy");
            bloomIntensity = serializedObject.FindProperty("bloomIntensity");
            bloomThreshold = serializedObject.FindProperty("bloomThreshold");
            bloomScatter = serializedObject.FindProperty("bloomScatter");
            postExposure = serializedObject.FindProperty("postExposure");
            contrast = serializedObject.FindProperty("contrast");
            saturation = serializedObject.FindProperty("saturation");
        }

        protected override void DrawExtensionFields()
        {
            if (outputFormat == null)
            {
                BindProperties();
            }

            bool showViewport = InspectorUiUtility.DrawFoldoutHeader(
                "Viewport Output",
                true,
                InspectorUiUtility.SetupColor,
                "TARGET",
                InspectorUiUtility.KeyColor,
                "URP-owned output format and aspect policy.");
            if (showViewport)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(outputFormat);
                EditorGUILayout.PropertyField(aspectPolicy);
                InspectorUiUtility.EndPanel();
            }

            bool showPost = InspectorUiUtility.DrawFoldoutHeader(
                "Post Processing",
                true,
                InspectorUiUtility.AssetColor,
                "VOLUME",
                InspectorUiUtility.RuntimeColor,
                "URP-owned post-processing values converted into open parameter keys.");
            if (showPost)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(bloomIntensity);
                EditorGUILayout.PropertyField(bloomThreshold);
                EditorGUILayout.PropertyField(bloomScatter);
                EditorGUILayout.PropertyField(postExposure);
                EditorGUILayout.PropertyField(contrast);
                EditorGUILayout.PropertyField(saturation);
                InspectorUiUtility.EndPanel();
            }
        }
    }
}
