using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Shared Inspector for Player extension markers.</summary>
    [CustomEditor(typeof(PlayerBuildExtensionConfiguration), editorForChildClasses: true)]
    public sealed class PlayerExtensionConfigurationEditor : UnityEditor.Editor
    {
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();

        private void OnEnable()
        {
            wiring.Bind((ScriptableObject)target);
        }

        public override void OnInspectorGUI()
        {
            wiring.Draw();
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();
        }
    }
}
