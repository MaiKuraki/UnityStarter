using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Single entry point for every Unity scene API the flow depends on. Version sensitive surfaces are
    /// avoided instead of branched: scene identity is compared through Scene equality and the rendered frame
    /// gate runs on the UniTask player loop, so neither a scene handle type nor Awaitable leaks into flow
    /// logic. An editor version that changes a signature is adapted in this file only.
    /// </summary>
    internal static class UnitySceneApiCompat
    {
        internal static int SceneCount => SceneManager.sceneCount;

        internal static Scene GetSceneAt(int index)
        {
            return SceneManager.GetSceneAt(index);
        }

        internal static Scene GetActiveScene()
        {
            return SceneManager.GetActiveScene();
        }

        internal static bool IsValid(Scene scene)
        {
            return scene.IsValid();
        }

        internal static bool IsLoaded(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded;
        }

        internal static bool IsSameScene(Scene left, Scene right)
        {
            return left == right;
        }

        internal static Scene CreateScene(string sceneName)
        {
            return SceneManager.CreateScene(sceneName);
        }

        internal static bool TrySetActiveScene(Scene scene)
        {
            return IsLoaded(scene) && SceneManager.SetActiveScene(scene);
        }

        internal static void MoveToScene(GameObject root, Scene scene)
        {
            SceneManager.MoveGameObjectToScene(root, scene);
        }

        internal static UniTask UnloadSceneAsync(Scene scene, CancellationToken cancellationToken)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                throw new InvalidOperationException(
                    "Unity refused to start unloading scene '" + scene.name + "'.");
            }

            return operation.ToUniTask(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Resumes at the last post late update point of the next frame, which guarantees that the frame the
        /// caller is leaving has already been submitted to the renderer.
        /// </summary>
        internal static UniTask WaitForRenderedFrameAsync(CancellationToken cancellationToken)
        {
            return UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate, cancellationToken);
        }
    }
}
