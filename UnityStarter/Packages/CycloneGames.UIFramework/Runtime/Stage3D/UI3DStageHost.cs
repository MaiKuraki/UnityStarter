using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.UIFramework.Stage3D
{
    [DisallowMultipleComponent]
    public sealed class UI3DStageHost : MonoBehaviour
    {
        private UI3DStagePool pool;
        private bool trimIdleOnNextIdleFrame;
        private bool sceneHookRegistered;

        public UI3DStagePool Pool
        {
            get
            {
                StageThread.Check();
                if (pool == null)
                {
                    pool = new UI3DStagePool();
                }

                return pool;
            }
        }

        private void OnEnable()
        {
            RegisterSceneHook();
        }

        private void OnDisable()
        {
            UnregisterSceneHook();
        }

        private void OnDestroy()
        {
            UnregisterSceneHook();
            UI3DStagePool current = pool;
            pool = null;
            if (current != null)
            {
                current.ReleaseAll();
            }
        }

        private void OnActiveSceneChanged(Scene previousScene, Scene nextScene)
        {
            trimIdleOnNextIdleFrame = true;
        }

        private void LateUpdate()
        {
            if (!trimIdleOnNextIdleFrame)
            {
                return;
            }

            UI3DStagePool current = pool;
            if (current == null || current.IsDisposed)
            {
                trimIdleOnNextIdleFrame = false;
                return;
            }

            if (current.ActiveLeaseCount > 0)
            {
                return;
            }

            current.TrimIdle();
            trimIdleOnNextIdleFrame = false;
        }

        private void RegisterSceneHook()
        {
            if (sceneHookRegistered)
            {
                return;
            }

            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            sceneHookRegistered = true;
        }

        private void UnregisterSceneHook()
        {
            if (!sceneHookRegistered)
            {
                return;
            }

            sceneHookRegistered = false;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        }
    }
}
