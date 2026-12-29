namespace CycloneGames.SceneManagement.Runtime
{
    public enum SceneFailureCode
    {
        None = 0,
        StreamingSceneAlreadyActive = 1,
        LifecycleNotRegistered = 2,
        PersistentSceneMissing = 3,
        PersistentSceneEnsureFailed = 4,
        PresenterShowFailed = 5,
        PresenterHideFailed = 6,
        PresenterRecoverFailed = 7,
        ActiveSceneSwitchFailed = 8,
        LifecycleExitFailed = 9,
        LeaseUnloadFailed = 10,
        LifecycleFinalizeFailed = 11,
        MemoryReclaimFailed = 12,
        LeaseLoadFailed = 13,
        LifecycleInitializeFailed = 14,
        LifecycleEnterFailed = 15,
    }
}
