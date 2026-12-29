using System;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Active Scene baseline. The flow never trusts the active scene it finds: it re-applies the persistent
    /// scene before unloading and the target scene after loading, so an external rewrite cannot leave
    /// lighting or baked data owned by a scene that is about to disappear.
    /// </summary>
    internal static class SceneActiveScenePolicy
    {
        internal static bool IsActive(Scene scene)
        {
            return UnitySceneApiCompat.IsSameScene(UnitySceneApiCompat.GetActiveScene(), scene);
        }

        internal static void Activate(Scene scene)
        {
            if (!UnitySceneApiCompat.TrySetActiveScene(scene))
            {
                throw new InvalidOperationException(
                    "Failed to make scene '" + scene.name + "' the active scene.");
            }
        }
    }
}
