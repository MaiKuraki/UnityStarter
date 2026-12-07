using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomPropertyDrawer(typeof(BuildCapabilityGate))]
    internal sealed class BuildCapabilityGateDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty mode = property.FindPropertyRelative(
                BuildCapabilityGate.ModePropertyName);
            float height = EditorGUIUtility.singleLineHeight;
            if ((BuildCapabilityGateMode)mode.enumValueIndex
                != BuildCapabilityGateMode.Always)
            {
                height += Spacing + EditorGUIUtility.singleLineHeight;
            }

            return height;
        }

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            SerializedProperty mode = property.FindPropertyRelative(
                BuildCapabilityGate.ModePropertyName);
            SerializedProperty capabilityId = property.FindPropertyRelative(
                BuildCapabilityGate.CapabilityIdPropertyName);
            Rect modeRect = new Rect(
                position.x,
                position.y,
                position.width,
                EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(
                modeRect,
                mode,
                new GUIContent(
                    label.text,
                    "Always ignores the capability. Enabled and Disabled compare it with the active BuildRequest."));

            if ((BuildCapabilityGateMode)mode.enumValueIndex
                == BuildCapabilityGateMode.Always)
            {
                EditorGUI.EndProperty();
                return;
            }

            Rect capabilityRect = new Rect(
                position.x,
                modeRect.yMax + Spacing,
                position.width,
                EditorGUIUtility.singleLineHeight);
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(
                capabilityRect,
                new GUIContent(
                    "Capability ID",
                    "Lowercase capability identifier from the active BuildRequest, for example 'cheat'."),
                capabilityId.stringValue);
            if (EditorGUI.EndChangeCheck())
            {
                capabilityId.stringValue = value.Trim();
            }

            EditorGUI.EndProperty();
        }
    }
}
