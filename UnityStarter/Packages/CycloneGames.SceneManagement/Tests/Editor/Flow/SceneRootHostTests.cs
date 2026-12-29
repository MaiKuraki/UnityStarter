using System;
using System.Collections.Generic;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneRootHostTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private SceneRootHost host;

        [SetUp]
        public void SetUp()
        {
            host = new SceneRootHost();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < createdObjects.Count; i++)
            {
                if (createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        [Test]
        public void UnboundHost_RejectsEveryRegistration()
        {
            GameObject root = CreateRoot("service-root");

            Assert.That(host.HostScene.IsValid(), Is.False);
            Assert.That(host.TryRegister(root), Is.False);
            Assert.That(host.TryRegister(null), Is.False);
            Assert.That(host.TryUnregister(root), Is.False);
        }

        [Test]
        public void Attach_RejectsAnUnloadedScene()
        {
            Assert.Throws<InvalidOperationException>(() => host.Attach(default(Scene)));
        }

        [Test]
        public void Registration_IsUniqueAndKeepsRootsInTheHostScene()
        {
            Scene hostScene = SceneManager.GetActiveScene();
            host.Attach(hostScene);

            GameObject root = CreateRoot("service-root");

            Assert.That(host.TryRegister(root), Is.True);
            Assert.That(host.TryRegister(root), Is.False, "A duplicate registration must fail closed.");
            Assert.That(UnitySceneApiCompat.IsSameScene(root.scene, hostScene), Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(host.HostScene, hostScene), Is.True);

            Assert.That(host.TryUnregister(root), Is.True);
            Assert.That(host.TryUnregister(root), Is.False);
        }

        [Test]
        public void Registration_RejectsParentedObjects()
        {
            host.Attach(SceneManager.GetActiveScene());

            GameObject parent = CreateRoot("service-parent");
            GameObject child = new GameObject("service-child");
            createdObjects.Add(child);
            child.transform.SetParent(parent.transform, false);

            Assert.That(host.TryRegister(child), Is.False);
        }

        [Test]
        public void Attach_RejectsARegisteredRootThatBecameParented()
        {
            Scene hostScene = SceneManager.GetActiveScene();
            host.Attach(hostScene);

            GameObject root = CreateRoot("service-root");
            GameObject parent = CreateRoot("service-parent");
            Assert.That(host.TryRegister(root), Is.True);

            root.transform.SetParent(parent.transform, false);

            Assert.Throws<InvalidOperationException>(() => host.Attach(hostScene));
            Assert.That(UnitySceneApiCompat.IsSameScene(host.HostScene, hostScene), Is.True);
        }

        private GameObject CreateRoot(string name)
        {
            GameObject root = new GameObject(name);
            createdObjects.Add(root);
            return root;
        }
    }
}
