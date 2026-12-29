namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Violation kinds an editor scene setup validation can report. Every kind fails the run: the validator
    /// never downgrades a violation to a warning, because a scene setup that breaks a flow invariant looks
    /// identical to a correct one until a transition runs.
    /// </summary>
    public enum SceneFlowEditorViolationCode
    {
        /// <summary>The validation profile is missing or ambiguous, so no role assignment exists to validate.</summary>
        ProfileUnavailable = 0,

        /// <summary>The declared persistent scene is not open and loaded in the editor scene setup.</summary>
        PersistentSceneMissing = 1,

        /// <summary>More than one declared streaming scene is open at the same time.</summary>
        MultipleStreamingScenes = 2,

        /// <summary>The active scene is neither the persistent scene nor the single open streaming scene.</summary>
        ActiveSceneNotOwned = 3,

        /// <summary>The persistent scene carries lighting content, which breaks the lighting neutral guarantee.</summary>
        PersistentSceneNotLightingNeutral = 4,

        /// <summary>A streaming scene is declared or opened in a way that implies a single mode load.</summary>
        StreamingSceneNotAdditive = 5,

        /// <summary>An open scene is neither the persistent scene nor a declared streaming scene.</summary>
        UndeclaredSceneOpen = 6,

        /// <summary>A declared streaming scene entry carries no scene asset.</summary>
        InvalidSceneDeclaration = 7,
    }
}
