using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Observation port. It must never change flow state and never throw; port exceptions are reported here
    /// instead of being carried inside the transition result.
    /// </summary>
    public interface ISceneFlowDiagnostics
    {
        void OnTransitionStarted(string targetSceneID);

        void OnCommitPointReached(string targetSceneID);

        void OnTransitionFinished(in SceneTransitionResult result);

        void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception);
    }
}
