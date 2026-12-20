namespace CycloneGames.GameplayFramework.AnimationRuntime
{
    public enum ActorAnimationLifecycleStatus : byte
    {
        Idle = 0,
        Success = 1,
        AlreadyPlaying = 2,
        Ended = 3,
        MissingActor = 4,
        MissingRuntime = 5,
        ActorNotInWorld = 6,
        WrongOwnerThread = 7,
        RuntimeInitializationFailed = 8,
        Disposed = 9
    }
}
