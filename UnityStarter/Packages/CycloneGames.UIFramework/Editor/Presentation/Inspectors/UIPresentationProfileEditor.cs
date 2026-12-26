using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Presentation;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor.Presentation
{
    [CustomEditor(typeof(UIPresentationProfile), true)]
    [CanEditMultipleObjects]
    public class UIPresentationProfileEditor : UnityEditor.Editor
    {
        private SerializedProperty profileId;
        private SerializedProperty backendKey;
        private SerializedProperty requiredCapabilityKeys;
        private SerializedProperty optInCapabilityKeys;
        private SerializedProperty backendConfig;
        private bool showRequiredCapabilityKeys = true;
        private bool showOptInCapabilityKeys = true;

        protected SerializedProperty ProfileIdProperty => profileId;

        protected SerializedProperty BackendKeyProperty => backendKey;

        protected virtual void OnEnable()
        {
            BindProperties();
        }

        protected virtual void BindProperties()
        {
            profileId = serializedObject.FindProperty("profileId");
            backendKey = serializedObject.FindProperty("backendKey");
            requiredCapabilityKeys =
                serializedObject.FindProperty("requiredCapabilityKeys");
            optInCapabilityKeys =
                serializedObject.FindProperty("optInCapabilityKeys");
            backendConfig = serializedObject.FindProperty("backendConfig");
        }

        protected virtual void DrawInspectorHeader()
        {
            InspectorUiUtility.DrawInspectorTitle(
                "Presentation Profile",
                "Per-screen presentation policy asset",
                InspectorUiUtility.RuntimeColor);
        }

        protected virtual void DrawBaseFields()
        {
            if (profileId == null)
            {
                BindProperties();
            }

            bool showPolicy = InspectorUiUtility.DrawFoldoutHeader(
                "Profile Policy",
                true,
                InspectorUiUtility.RuntimeColor,
                "ASSET",
                InspectorUiUtility.AssetColor,
                "Profile identity, registered backend key, and optional backend configuration asset.");
            if (showPolicy)
            {
                InspectorUiUtility.BeginPanel();
                EditorGUILayout.PropertyField(profileId);
                EditorGUILayout.PropertyField(backendKey);
                EditorGUILayout.PropertyField(backendConfig);
                InspectorUiUtility.EndPanel();
            }

            bool showCapabilities = InspectorUiUtility.DrawFoldoutHeader(
                "Capabilities",
                true,
                InspectorUiUtility.SetupColor,
                "KEYS",
                InspectorUiUtility.KeyColor,
                "Required and opt-in capability keys negotiated against the selected backend.");
            if (showCapabilities)
            {
                InspectorUiUtility.BeginPanel();
                string requiredSummary = requiredCapabilityKeys.hasMultipleDifferentValues
                    ? "Mixed"
                    : requiredCapabilityKeys.arraySize
                        + (requiredCapabilityKeys.arraySize == 1 ? " key" : " keys");
                using (InspectorUiUtility.BeginNestedFoldout(
                           "Required Capability Keys",
                           ref showRequiredCapabilityKeys,
                           summary: requiredSummary,
                           tooltip: "Capability keys the selected backend must declare. Missing capabilities reject activation."))
                {
                    if (showRequiredCapabilityKeys)
                    {
                        InspectorUiUtility.DrawStringArrayProperty(
                            requiredCapabilityKeys,
                            "List is Empty",
                            "Add required capability key");
                    }
                }

                EditorGUILayout.Space(2f);
                string optInSummary = optInCapabilityKeys.hasMultipleDifferentValues
                    ? "Mixed"
                    : optInCapabilityKeys.arraySize
                        + (optInCapabilityKeys.arraySize == 1 ? " key" : " keys");
                using (InspectorUiUtility.BeginNestedFoldout(
                           "Opt In Capability Keys",
                           ref showOptInCapabilityKeys,
                           summary: optInSummary,
                           tooltip: "Optional capability keys that explicitly opt this screen into advanced features."))
                {
                    if (showOptInCapabilityKeys)
                    {
                        InspectorUiUtility.DrawStringArrayProperty(
                            optInCapabilityKeys,
                            "List is Empty",
                            "Add opt-in capability key");
                    }
                }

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
                if (targets[index] is UIPresentationProfile profile)
                {
                    UIPresentationResult result = profile.Validate();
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
                "Profile validation result from UIPresentationProfile.Validate().");
            if (showValidation)
            {
                InspectorUiUtility.BeginPanel();
                InspectorUiUtility.DrawStatusRow(
                    "Profile validation",
                    allValid ? "Valid" : "Invalid",
                    allValid
                        ? InspectorUiUtility.SuccessColor
                        : InspectorUiUtility.WarningColor);
                if (!allValid)
                {
                    InspectorUiUtility.DrawNotice(
                        string.IsNullOrEmpty(firstError)
                            ? "Profile validation failed."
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
