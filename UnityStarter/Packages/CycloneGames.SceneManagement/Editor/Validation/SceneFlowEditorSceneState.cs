using System;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Role independent state of one scene that is currently open in the editor. The validator only needs to
    /// know where the scene lives, whether it is loaded and whether it is the active scene; the role itself is
    /// resolved against the declared profile.
    /// </summary>
    public readonly struct SceneFlowEditorSceneState
    {
        public SceneFlowEditorSceneState(string scenePath, bool isLoaded, bool isActive)
        {
            ScenePath = scenePath ?? string.Empty;
            IsLoaded = isLoaded;
            IsActive = isActive;
        }

        /// <summary>Asset path of the scene, or an empty string for a scene that was never saved.</summary>
        public string ScenePath { get; }

        public bool IsLoaded { get; }

        public bool IsActive { get; }
    }
}
