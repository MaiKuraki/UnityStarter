using System;
using System.Collections.Generic;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Immutable input of one validation run: the declared roles plus the editor scene setup they are checked
    /// against. Collecting the facts and deciding on them are separate steps so the rules stay testable
    /// without touching the scenes the developer currently has open.
    /// </summary>
    public sealed class SceneFlowEditorSetupSnapshot
    {
        public SceneFlowEditorSetupSnapshot(
            string persistentScenePath,
            IReadOnlyList<SceneFlowEditorStreamingSceneDeclaration> streamingScenes,
            IReadOnlyList<SceneFlowEditorSceneState> openScenes,
            SceneFlowEditorSceneLighting persistentSceneLighting)
        {
            PersistentScenePath = persistentScenePath ?? throw new ArgumentNullException(nameof(persistentScenePath));
            StreamingScenes = streamingScenes ?? throw new ArgumentNullException(nameof(streamingScenes));
            OpenScenes = openScenes ?? throw new ArgumentNullException(nameof(openScenes));
            PersistentSceneLighting = persistentSceneLighting;
        }

        /// <summary>Declared asset path of the scene that plays the persistent role.</summary>
        public string PersistentScenePath { get; }

        public IReadOnlyList<SceneFlowEditorStreamingSceneDeclaration> StreamingScenes { get; }

        public IReadOnlyList<SceneFlowEditorSceneState> OpenScenes { get; }

        /// <summary>Lighting facts of the persistent scene; only meaningful while that scene is open.</summary>
        public SceneFlowEditorSceneLighting PersistentSceneLighting { get; }
    }
}
