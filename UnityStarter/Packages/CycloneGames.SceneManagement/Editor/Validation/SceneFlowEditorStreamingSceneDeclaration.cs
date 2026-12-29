using System;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Role declaration the rules consume: the scene asset path plus the load mode the project uses for it.
    /// The profile stores an asset reference and the collector resolves it to a path, so the rules stay
    /// independent of asset objects and can be exercised without touching the asset database.
    /// </summary>
    public readonly struct SceneFlowEditorStreamingSceneDeclaration
    {
        public SceneFlowEditorStreamingSceneDeclaration(string scenePath, LoadSceneMode loadMode)
        {
            ScenePath = scenePath ?? string.Empty;
            LoadMode = loadMode;
        }

        /// <summary>Asset path of the declared streaming scene, or an empty string when no scene is assigned.</summary>
        public string ScenePath { get; }

        public LoadSceneMode LoadMode { get; }
    }
}
