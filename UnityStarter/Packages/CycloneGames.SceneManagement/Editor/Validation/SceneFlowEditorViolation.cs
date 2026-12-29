using System;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// One validation violation. The message is written for the developer who has to fix the scene setup, so
    /// it names the scene and the exact invariant that is broken.
    /// </summary>
    public readonly struct SceneFlowEditorViolation
    {
        public SceneFlowEditorViolation(
            SceneFlowEditorViolationCode code,
            string scenePath,
            string message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            Code = code;
            ScenePath = scenePath ?? string.Empty;
            Message = message;
        }

        public SceneFlowEditorViolationCode Code { get; }

        /// <summary>Asset path of the offending scene, or an empty string when the violation is not scene bound.</summary>
        public string ScenePath { get; }

        public string Message { get; }
    }
}
