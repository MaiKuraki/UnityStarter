using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Hosts persistent service roots on the persistent scene. It only moves scene ownership and keeps the
    /// registry; it never owns or destroys a registered object. The concrete type is required by
    /// <see cref="PersistentSceneProvider"/> because replacing the persistent scene has to migrate the
    /// registered roots, which the read only port cannot express.
    /// </summary>
    public sealed class SceneRootHost : ISceneRootHost
    {
        private readonly List<GameObject> registeredRoots = new List<GameObject>();
        private Scene hostScene;

        public Scene HostScene => UnitySceneApiCompat.IsLoaded(hostScene) ? hostScene : default(Scene);

        public bool TryRegister(GameObject serviceRoot)
        {
            if (serviceRoot == null || !UnitySceneApiCompat.IsLoaded(hostScene))
            {
                return false;
            }

            // Moving a scene requires a root object, and a duplicate entry would make the migration order
            // ambiguous, so both are rejected instead of being silently accepted.
            if (serviceRoot.transform.parent != null || registeredRoots.Contains(serviceRoot))
            {
                return false;
            }

            if (!UnitySceneApiCompat.IsSameScene(serviceRoot.scene, hostScene))
            {
                UnitySceneApiCompat.MoveToScene(serviceRoot, hostScene);
            }

            registeredRoots.Add(serviceRoot);
            return true;
        }

        public bool TryUnregister(GameObject serviceRoot)
        {
            return serviceRoot != null && registeredRoots.Remove(serviceRoot);
        }

        /// <summary>
        /// Rebinds the host scene and migrates every registered root. Validation runs before the first move so
        /// a rejected root leaves the previous host scene untouched.
        /// </summary>
        internal void Attach(Scene scene)
        {
            if (!UnitySceneApiCompat.IsLoaded(scene))
            {
                throw new InvalidOperationException("A root host can only attach to a loaded scene.");
            }

            for (int i = registeredRoots.Count - 1; i >= 0; i--)
            {
                GameObject root = registeredRoots[i];
                if (root == null)
                {
                    registeredRoots.RemoveAt(i);
                    continue;
                }

                if (root.transform.parent != null)
                {
                    throw new InvalidOperationException(
                        "Registered service root '" + root.name + "' must stay a root object to be migrated.");
                }
            }

            int migrated = 0;
            try
            {
                for (; migrated < registeredRoots.Count; migrated++)
                {
                    GameObject root = registeredRoots[migrated];
                    if (!UnitySceneApiCompat.IsSameScene(root.scene, scene))
                    {
                        UnitySceneApiCompat.MoveToScene(root, scene);
                    }
                }
            }
            catch
            {
                if (UnitySceneApiCompat.IsLoaded(hostScene))
                {
                    for (int i = 0; i < migrated; i++)
                    {
                        GameObject root = registeredRoots[i];
                        if (!UnitySceneApiCompat.IsSameScene(root.scene, hostScene))
                        {
                            UnitySceneApiCompat.MoveToScene(root, hostScene);
                        }
                    }
                }

                throw;
            }

            hostScene = scene;
        }

        internal void Detach()
        {
            hostScene = default(Scene);

            for (int i = registeredRoots.Count - 1; i >= 0; i--)
            {
                if (registeredRoots[i] == null)
                {
                    registeredRoots.RemoveAt(i);
                }
            }
        }
    }
}
