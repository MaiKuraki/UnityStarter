namespace CycloneGames.SceneManagement.Runtime
{
    public enum SceneTransitionStatus
    {
        /// <summary>
        /// No transition has finished yet. It is zero on purpose so a default constructed result never reads as
        /// a completed transition.
        /// </summary>
        None = 0,
        Succeeded = 1,
        CancelledPreCommit = 2,
        Failed = 3,
        ConcurrentTransition = 4,
    }
}
