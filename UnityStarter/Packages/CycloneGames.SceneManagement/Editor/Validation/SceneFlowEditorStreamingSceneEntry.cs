using System;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Declared role of one streaming scene in the editor scene setup. The scene is stored as an asset
    /// reference so the editor keeps the link alive across renames and moves; the load mode is part of the
    /// declaration because the provider decides it at runtime and the editor can only validate what the
    /// project states it will use.
    /// </summary>
    [Serializable]
    public struct SceneFlowEditorStreamingSceneEntry
    {
        public SceneAsset scene;

        public LoadSceneMode loadMode;
    }
}
