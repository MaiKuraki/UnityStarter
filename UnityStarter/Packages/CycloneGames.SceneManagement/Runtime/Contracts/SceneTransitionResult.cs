using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Only a failed transition carries a failure code, and a port exception never travels inside the
    /// result: it is reported through the diagnostics port. A default constructed result carries
    /// <see cref="SceneTransitionStatus.None"/>, so reading it before the first transition never reports success.
    /// </summary>
    public readonly struct SceneTransitionResult
    {
        public SceneTransitionResult(
            SceneTransitionStatus status,
            SceneFailureCode failureCode,
            string targetSceneID)
        {
            if (!IsDefinedStatus(status))
            {
                throw new ArgumentOutOfRangeException(nameof(status), "Unknown transition status.");
            }

            if (!IsDefinedFailureCode(failureCode))
            {
                throw new ArgumentOutOfRangeException(nameof(failureCode), "Unknown failure code.");
            }

            if (string.IsNullOrWhiteSpace(targetSceneID))
            {
                throw new ArgumentException(
                    "Target scene ID must not be null, empty or whitespace.",
                    nameof(targetSceneID));
            }

            if (status != SceneTransitionStatus.Failed && failureCode != SceneFailureCode.None)
            {
                throw new ArgumentException(
                    "Only a failed transition may carry a failure code.",
                    nameof(failureCode));
            }

            Status = status;
            FailureCode = failureCode;
            TargetSceneID = targetSceneID;
        }

        public SceneTransitionStatus Status { get; }

        public SceneFailureCode FailureCode { get; }

        public string TargetSceneID { get; }

        private static bool IsDefinedStatus(SceneTransitionStatus status)
        {
            switch (status)
            {
                case SceneTransitionStatus.None:
                case SceneTransitionStatus.Succeeded:
                case SceneTransitionStatus.CancelledPreCommit:
                case SceneTransitionStatus.Failed:
                case SceneTransitionStatus.ConcurrentTransition:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsDefinedFailureCode(SceneFailureCode failureCode)
        {
            switch (failureCode)
            {
                case SceneFailureCode.None:
                case SceneFailureCode.StreamingSceneAlreadyActive:
                case SceneFailureCode.LifecycleNotRegistered:
                case SceneFailureCode.PersistentSceneMissing:
                case SceneFailureCode.PersistentSceneEnsureFailed:
                case SceneFailureCode.PresenterShowFailed:
                case SceneFailureCode.PresenterHideFailed:
                case SceneFailureCode.PresenterRecoverFailed:
                case SceneFailureCode.ActiveSceneSwitchFailed:
                case SceneFailureCode.LifecycleExitFailed:
                case SceneFailureCode.LeaseUnloadFailed:
                case SceneFailureCode.LifecycleFinalizeFailed:
                case SceneFailureCode.MemoryReclaimFailed:
                case SceneFailureCode.LeaseLoadFailed:
                case SceneFailureCode.LifecycleInitializeFailed:
                case SceneFailureCode.LifecycleEnterFailed:
                    return true;
                default:
                    return false;
            }
        }
    }
}
