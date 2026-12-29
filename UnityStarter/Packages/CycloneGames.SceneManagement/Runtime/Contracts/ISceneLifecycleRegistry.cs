namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// sceneID to lifecycle map. Registration is unique per sceneID, so a duplicate registration fails
    /// instead of silently replacing the entry the flow already resolved.
    /// </summary>
    public interface ISceneLifecycleRegistry
    {
        bool Register(string sceneID, ISceneLifecycle lifecycle);

        bool Unregister(string sceneID);

        bool TryGet(string sceneID, out ISceneLifecycle lifecycle);
    }
}
