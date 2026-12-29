using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Hosts persistent service roots on the persistent scene. It only moves scene ownership; it never owns
    /// or destroys the registered objects.
    /// </summary>
    public interface ISceneRootHost
    {
        Scene HostScene { get; }

        bool TryRegister(GameObject serviceRoot);

        bool TryUnregister(GameObject serviceRoot);
    }
}
