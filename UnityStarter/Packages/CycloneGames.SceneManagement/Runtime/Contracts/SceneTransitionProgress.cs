using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Progress is validated at construction so a provider cannot push non-finite or out-of-range values
    /// into a presenter that maps them onto a mask or a bar.
    /// </summary>
    public readonly struct SceneTransitionProgress
    {
        public SceneTransitionProgress(string sceneID, SceneFlowState state, float normalizedProgress)
        {
            if (string.IsNullOrWhiteSpace(sceneID))
            {
                throw new ArgumentException(
                    "Scene ID must not be null, empty or whitespace.",
                    nameof(sceneID));
            }

            if (!IsDefinedState(state))
            {
                throw new ArgumentOutOfRangeException(nameof(state), "Unknown scene flow state.");
            }

            if (float.IsNaN(normalizedProgress) || normalizedProgress < 0f || normalizedProgress > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(normalizedProgress),
                    "Normalized progress must be finite and within [0, 1].");
            }

            SceneID = sceneID;
            State = state;
            NormalizedProgress = normalizedProgress;
        }

        public string SceneID { get; }

        public SceneFlowState State { get; }

        public float NormalizedProgress { get; }

        private static bool IsDefinedState(SceneFlowState state)
        {
            switch (state)
            {
                case SceneFlowState.Idle:
                case SceneFlowState.PreCommit:
                case SceneFlowState.Commit:
                case SceneFlowState.Recovering:
                    return true;
                default:
                    return false;
            }
        }
    }
}
