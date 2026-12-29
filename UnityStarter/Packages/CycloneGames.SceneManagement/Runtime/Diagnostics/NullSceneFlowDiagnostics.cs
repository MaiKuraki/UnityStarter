using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Diagnostics implementation for hosts without an observation sink, including dedicated servers.
    /// </summary>
    public sealed class NullSceneFlowDiagnostics : ISceneFlowDiagnostics
    {
        public void OnTransitionStarted(string targetSceneID)
        {
        }

        public void OnCommitPointReached(string targetSceneID)
        {
        }

        public void OnTransitionFinished(in SceneTransitionResult result)
        {
        }

        public void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception)
        {
        }
    }
}
