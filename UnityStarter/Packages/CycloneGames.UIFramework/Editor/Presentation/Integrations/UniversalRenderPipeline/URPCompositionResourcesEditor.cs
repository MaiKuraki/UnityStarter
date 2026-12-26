using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Editor.Presentation;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor.Presentation.UniversalRenderPipeline
{
    [CustomEditor(typeof(URPCompositionResources), true)]
    [CanEditMultipleObjects]
    public class URPCompositionResourcesEditor : UnityEditor.Editor
    {
        private SerializedProperty stylizeMaterial;

        protected SerializedProperty StylizeMaterialProperty => stylizeMaterial;

        protected virtual void OnEnable()
        {
            BindProperties();
        }

        protected virtual void BindProperties()
        {
            stylizeMaterial = serializedObject.FindProperty("stylizeMaterial");
        }

        protected virtual void DrawInspectorHeader()
        {
            InspectorUiUtility.DrawInspectorTitle(
                "URP Presentation Composition Resources",
                "Default provider asset for injected composition resources",
                InspectorUiUtility.AssetColor);
        }

        protected virtual void DrawBaseFields()
        {
            if (stylizeMaterial == null)
            {
                BindProperties();
            }

            bool showResources = InspectorUiUtility.DrawFoldoutHeader(
                "Material Bindings",
                true,
                InspectorUiUtility.AssetColor,
                "PROVIDER",
                InspectorUiUtility.KeyColor,
                "Serialized resources owned by the default provider asset.");
            if (showResources)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(stylizeMaterial);
                InspectorUiUtility.EndPanel();
            }
        }

        protected virtual void DrawExtensionFields()
        {
        }

        protected virtual void DrawValidation()
        {
            bool allAvailable = true;
            string firstError = null;
            for (int index = 0; index < targets.Length; index++)
            {
                if (targets[index] is not URPCompositionResources resources)
                {
                    allAvailable = false;
                    continue;
                }

                UIPresentationResourceLeaseResult resolved = resources.Resolve(
                    new UIPresentationResourceRequest(
                        string.Empty,
                        URPCompositionResourceKeys.StylizeMaterial));
                if (!resolved.Succeeded)
                {
                    allAvailable = false;
                    if (string.IsNullOrEmpty(firstError))
                    {
                        UIPresentationFailure failure = resolved.Failure;
                        firstError = failure.IsFailure
                            ? failure.ErrorKey.Value + ": " + failure.Detail
                            : "Stylize material is unavailable.";
                    }
                }
                else
                {
                    resolved.Lease.Release();
                }
            }

            bool showStatus = InspectorUiUtility.DrawFoldoutHeader(
                "Provider Status",
                true,
                allAvailable
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.WarningColor,
                allAvailable ? "READY" : "MISSING",
                allAvailable
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.WarningColor,
                "Default provider resolution status for the canonical stylize-material key.");
            if (showStatus)
            {
                InspectorUiUtility.BeginPanel();
                InspectorUiUtility.DrawStatusRow(
                    "Provider",
                    "Injected (replaceable)",
                    InspectorUiUtility.RuntimeColor);
                InspectorUiUtility.DrawStatusRow(
                    "Binding",
                    "default",
                    InspectorUiUtility.NeutralColor);
                InspectorUiUtility.DrawStatusRow(
                    "Resource Key",
                    URPCompositionResourceKeys.StylizeMaterial.Value,
                    InspectorUiUtility.AssetColor);
                InspectorUiUtility.DrawStatusRow(
                    "Availability",
                    allAvailable ? "Available" : "Unavailable",
                    allAvailable
                        ? InspectorUiUtility.SuccessColor
                        : InspectorUiUtility.WarningColor);
                if (!allAvailable)
                {
                    InspectorUiUtility.DrawNotice(
                        string.IsNullOrEmpty(firstError)
                            ? "Resource provider validation failed."
                            : firstError,
                        InspectorUiUtility.WarningColor);
                }

                InspectorUiUtility.EndPanel();
            }
        }

        protected virtual void DrawFooter()
        {
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawInspectorHeader();
            DrawBaseFields();
            DrawExtensionFields();
            DrawValidation();
            DrawFooter();
            serializedObject.ApplyModifiedProperties();
        }
    }
}
