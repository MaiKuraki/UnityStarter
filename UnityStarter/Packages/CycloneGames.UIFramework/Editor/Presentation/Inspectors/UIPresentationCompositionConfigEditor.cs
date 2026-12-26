using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor.Presentation
{
    [CustomEditor(typeof(UIPresentationCompositionConfig), true)]
    [CanEditMultipleObjects]
    public class UIPresentationCompositionConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty resourceBindingId;

        protected SerializedProperty ResourceBindingIdProperty =>
            resourceBindingId;

        protected virtual void OnEnable()
        {
            BindProperties();
        }

        protected virtual void BindProperties()
        {
            resourceBindingId =
                serializedObject.FindProperty("resourceBindingId");
        }

        protected virtual void DrawInspectorHeader()
        {
            InspectorUiUtility.DrawInspectorTitle(
                "Presentation Composition Config",
                "Provider-neutral composition configuration",
                InspectorUiUtility.SetupColor);
        }

        protected virtual void DrawBaseFields()
        {
            if (resourceBindingId == null)
            {
                BindProperties();
            }

            bool showBinding = InspectorUiUtility.DrawFoldoutHeader(
                "Resource Binding",
                true,
                InspectorUiUtility.SetupColor,
                "BINDING",
                InspectorUiUtility.AssetColor,
                "Optional provider-neutral binding selector forwarded to the injected resource provider.");
            if (showBinding)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(
                    resourceBindingId,
                    new GUIContent(
                        "Resource Binding Id",
                        "Provider-neutral binding selector forwarded to IUIPresentationResourceProvider as UIPresentationResourceRequest.BindingId. Empty selects the provider default binding. It is not a Unity asset reference or AssetManagement path by contract; each provider defines its own mapping."));
                InspectorUiUtility.DrawMutedText(
                    "Leave empty to use the injected provider's default binding. Custom providers may map this selector to their own catalog key, pack location, or addressable name; the default URP resources asset accepts the default (empty) binding only.");
                InspectorUiUtility.EndPanel();
            }
        }

        protected virtual void DrawExtensionFields()
        {
        }

        protected virtual void DrawValidation()
        {
            bool allValid = true;
            string firstError = null;
            for (int index = 0; index < targets.Length; index++)
            {
                if (targets[index] is UIPresentationCompositionConfig config)
                {
                    UIPresentationResult result = config.Validate();
                    if (!result.Succeeded)
                    {
                        allValid = false;
                        if (string.IsNullOrEmpty(firstError))
                        {
                            firstError = result.Failure.ErrorKey.Value
                                + ": "
                                + result.Failure.Detail;
                        }
                    }
                }
            }

            bool showValidation = InspectorUiUtility.DrawFoldoutHeader(
                "Validation",
                true,
                allValid
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.WarningColor,
                allValid ? "VALID" : "CHECK",
                allValid
                    ? InspectorUiUtility.SuccessColor
                    : InspectorUiUtility.WarningColor,
                "Configuration validation result from UIPresentationCompositionConfig.Validate().");
            if (showValidation)
            {
                InspectorUiUtility.BeginPanel();
                InspectorUiUtility.DrawStatusRow(
                    "Configuration",
                    allValid ? "Valid" : "Invalid",
                    allValid
                        ? InspectorUiUtility.SuccessColor
                        : InspectorUiUtility.WarningColor);
                if (!allValid)
                {
                    InspectorUiUtility.DrawNotice(
                        string.IsNullOrEmpty(firstError)
                            ? "Configuration validation failed."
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
