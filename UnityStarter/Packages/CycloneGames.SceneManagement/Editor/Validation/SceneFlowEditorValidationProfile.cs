using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Editor side declaration of the scene roles a project edits with. It carries no runtime behaviour: the
    /// flow reads its roles from the ports at runtime, and this asset only lets the editor validator decide
    /// which open scene plays which role. A project that never validates its scene setup does not need one.
    /// </summary>
    [CreateAssetMenu(
        fileName = "SceneFlowEditorValidationProfile",
        menuName = "CycloneGames/SceneManagement/Editor Validation Profile")]
    public sealed class SceneFlowEditorValidationProfile : ScriptableObject
    {
        [Tooltip("Scene that plays the persistent scene role while editing.")]
        public SceneAsset persistentScene;

        [Tooltip("Streaming scenes the project edits with, together with the load mode the provider uses for them.")]
        public SceneFlowEditorStreamingSceneEntry[] streamingScenes;
    }
}
