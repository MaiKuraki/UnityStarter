using System;
using System.Collections.Generic;
using System.Threading;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// sceneID keyed lifecycle map. A registration is unique per sceneID, so a duplicate registration fails
    /// instead of replacing the entry a flow may already have resolved. The registry keeps lifecycle
    /// references only and never caches a scene or any engine object. The backing map is not synchronized,
    /// so every access must come from the thread that created the registry.
    /// </summary>
    public sealed class SceneLifecycleRegistry : ISceneLifecycleRegistry
    {
        private readonly Dictionary<string, ISceneLifecycle> lifecycles;
        private readonly int ownerThreadID;

        public SceneLifecycleRegistry()
        {
            lifecycles = new Dictionary<string, ISceneLifecycle>(StringComparer.Ordinal);
            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
        }

        public bool Register(string sceneID, ISceneLifecycle lifecycle)
        {
            GuardOwnerThread();
            ValidateSceneID(sceneID);

            if (lifecycle == null)
            {
                throw new ArgumentNullException(nameof(lifecycle));
            }

            if (lifecycles.ContainsKey(sceneID))
            {
                return false;
            }

            lifecycles.Add(sceneID, lifecycle);
            return true;
        }

        public bool Unregister(string sceneID)
        {
            GuardOwnerThread();
            ValidateSceneID(sceneID);

            return lifecycles.Remove(sceneID);
        }

        public bool TryGet(string sceneID, out ISceneLifecycle lifecycle)
        {
            GuardOwnerThread();
            ValidateSceneID(sceneID);

            return lifecycles.TryGetValue(sceneID, out lifecycle);
        }

        private static void ValidateSceneID(string sceneID)
        {
            if (string.IsNullOrWhiteSpace(sceneID))
            {
                throw new ArgumentException(
                    "Scene ID must not be null, empty or whitespace.",
                    nameof(sceneID));
            }
        }

        private void GuardOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "Lifecycle registry state must be accessed on the thread that created the registry.");
            }
        }
    }
}
