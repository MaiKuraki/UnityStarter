using System.Collections.Generic;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UIWindowAndLayerTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>(8);
        private readonly List<UIWindowConfiguration> _configurations =
            new List<UIWindowConfiguration>(8);
        private readonly List<UILayerConfiguration> _layerConfigurations =
            new List<UILayerConfiguration>(8);

        [TearDown]
        public void TearDown()
        {
            for (int i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null)
                {
                    Object.DestroyImmediate(_objects[i]);
                }
            }

            for (int i = _configurations.Count - 1; i >= 0; i--)
            {
                if (_configurations[i] != null)
                {
                    Object.DestroyImmediate(_configurations[i]);
                }
            }

            for (int i = _layerConfigurations.Count - 1; i >= 0; i--)
            {
                if (_layerConfigurations[i] != null)
                {
                    Object.DestroyImmediate(_layerConfigurations[i]);
                }
            }

            _objects.Clear();
            _configurations.Clear();
            _layerConfigurations.Clear();
        }

        [Test]
        public void UIWindow_SetVisible_UsesCanvasGroupWithoutDisablingGameObject()
        {
            GameObject windowObject = Track(new GameObject(
                "Window",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            CanvasGroup canvasGroup = windowObject.GetComponent<CanvasGroup>();
            UIWindow window = windowObject.AddComponent<UIWindow>();
            TestReflection.Invoke(window, "Awake");

            window.SetVisible(false);

            Assert.AreEqual(0f, canvasGroup.alpha);
            Assert.IsFalse(canvasGroup.interactable);
            Assert.IsFalse(canvasGroup.blocksRaycasts);
            Assert.IsTrue(windowObject.activeSelf);

            window.SetVisible(true);
            Assert.AreEqual(1f, canvasGroup.alpha);
            Assert.IsTrue(canvasGroup.interactable);
            Assert.IsTrue(canvasGroup.blocksRaycasts);
        }

        [Test]
        public void UIWindow_SetVisible_CullWhenHidden_DeactivatesAndRestoresGameObject()
        {
            GameObject windowObject = Track(new GameObject(
                "Window",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            CanvasGroup canvasGroup = windowObject.GetComponent<CanvasGroup>();
            UIWindow window = windowObject.AddComponent<UIWindow>();
            TestReflection.Invoke(window, "Awake");

            UIWindowConfiguration configuration =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            _configurations.Add(configuration);
            TestReflection.SetField(configuration, "cullWhenHidden", true);
            TestReflection.SetField(window, "_configuration", configuration);

            window.SetVisible(false);

            Assert.IsFalse(windowObject.activeSelf);
            Assert.AreEqual(0f, canvasGroup.alpha);
            Assert.IsFalse(canvasGroup.interactable);
            Assert.IsFalse(canvasGroup.blocksRaycasts);

            window.SetVisible(true);

            Assert.IsTrue(windowObject.activeSelf);
            Assert.AreEqual(1f, canvasGroup.alpha);
            Assert.IsTrue(canvasGroup.interactable);
            Assert.IsTrue(canvasGroup.blocksRaycasts);
        }

        [Test]
        public void UILayer_AuthoringSerializesOnlyStableLayerIdentity()
        {
            UILayer layer = CreateLayer();
            var serializedLayer = new SerializedObject(layer);
            var propertyNames = new List<string>(2);
            SerializedProperty property = serializedLayer.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                propertyNames.Add(property.name);
                enterChildren = false;
            }

            CollectionAssert.AreEqual(
                new[] { "m_Script", "configuration" },
                propertyNames);
        }

        [Test]
        public void UILayer_AttachMaintainsStablePriorityAndSiblingOrder()
        {
            UILayer layer = CreateLayer();
            UIWindow high = CreateWindow("High", 100);
            UIWindow equalFirst = CreateWindow("EqualFirst", 20);
            UIWindow low = CreateWindow("Low", 10);
            UIWindow equalSecond = CreateWindow("EqualSecond", 20);

            Attach(layer, high);
            Attach(layer, equalFirst);
            Attach(layer, low);
            Attach(layer, equalSecond);

            var windows = new List<UIWindow>(8);
            layer.CopyWindows(windows);
            CollectionAssert.AreEqual(
                new[] { low, equalFirst, equalSecond, high },
                windows);
            for (int i = 0; i < windows.Count; i++)
            {
                Assert.AreEqual(i, windows[i].transform.GetSiblingIndex());
                Assert.AreSame(layer, windows[i].ParentLayer);
            }
        }

        [Test]
        public void UILayer_DetachRemovesOnlyOwnedWindowAndIsIdempotent()
        {
            UILayer layer = CreateLayer();
            UIWindow first = CreateWindow("First", 0);
            UIWindow second = CreateWindow("Second", 1);
            Attach(layer, first);
            Attach(layer, second);

            Assert.IsTrue(Detach(layer, first));
            Assert.IsFalse(Detach(layer, first));

            Assert.AreEqual(1, layer.WindowCount);
            Assert.IsNull(first.ParentLayer);
            Assert.IsTrue(layer.TryGetWindow("Second", out UIWindow found));
            Assert.AreSame(second, found);
            Assert.IsFalse(layer.TryGetWindow("First", out _));
        }

        [Test]
        public void UILayer_CopyWindowsClearsAndReusesCallerBuffer()
        {
            UILayer layer = CreateLayer();
            UIWindow first = CreateWindow("First", 0);
            UIWindow second = CreateWindow("Second", 1);
            Attach(layer, first);
            Attach(layer, second);
            var destination = new List<UIWindow>(8) { null };
            int capacity = destination.Capacity;

            layer.CopyWindows(destination);
            layer.CopyWindows(destination);

            Assert.AreEqual(capacity, destination.Capacity);
            CollectionAssert.AreEqual(new[] { first, second }, destination);
        }

        [Test]
        public void UILayer_AttachingSameInstanceTwiceDoesNotDuplicateIt()
        {
            UILayer layer = CreateLayer();
            UIWindow window = CreateWindow("Inventory", 10);

            Attach(layer, window);
            Attach(layer, window);

            Assert.AreEqual(1, layer.WindowCount);
            var destination = new List<UIWindow>(1);
            layer.CopyWindows(destination);
            CollectionAssert.AreEqual(new[] { window }, destination);
        }

        private UILayer CreateLayer()
        {
            GameObject layerObject = Track(new GameObject(
                "Layer",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster)));
            UILayer layer = layerObject.AddComponent<UILayer>();
            UILayerConfiguration configuration = CreateLayerConfiguration("Main");
            TestReflection.SetField(layer, "configuration", configuration);
            return layer;
        }

        private UILayerConfiguration CreateLayerConfiguration(string layerID)
        {
            UILayerConfiguration configuration =
                ScriptableObject.CreateInstance<UILayerConfiguration>();
            TestReflection.SetField(configuration, "layerID", layerID);
            TestReflection.SetField(configuration, "displayName", layerID);
            _layerConfigurations.Add(configuration);
            return configuration;
        }

        private UIRoot CreateEmptyRoot(out UILayer firstLayer, out UILayer secondLayer)
        {
            GameObject rootObject = Track(new GameObject(
                "Root",
                typeof(RectTransform),
                typeof(Canvas)));
            UIRoot root = rootObject.AddComponent<UIRoot>();
            TestReflection.SetField(root, "rootCanvas", rootObject.GetComponent<Canvas>());
            firstLayer = CreateLayerChild(rootObject.transform, "FirstLayer");
            secondLayer = CreateLayerChild(rootObject.transform, "SecondLayer");
            TestReflection.SetField(
                root,
                "layerList",
                new List<UILayer> { firstLayer, secondLayer });
            return root;
        }

        private UILayer CreateLayerChild(Transform parent, string name)
        {
            GameObject layerObject = Track(new GameObject(
                name,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster)));
            layerObject.transform.SetParent(parent, false);
            return layerObject.AddComponent<UILayer>();
        }

        [Test]
        public void UIRoot_RejectsMissingDuplicateConfigurationAndDuplicateLayerID()
        {
            UIRoot root = CreateEmptyRoot(out UILayer firstLayer, out UILayer secondLayer);
            UILayerConfiguration main = CreateLayerConfiguration("Main");
            UILayerConfiguration popup = CreateLayerConfiguration("Popup");
            UILayerConfiguration duplicateId = CreateLayerConfiguration("Main");

            var missingConfiguration = Assert.Throws<System.InvalidOperationException>(
                () => root.EnsureInitialized());
            StringAssert.Contains("UILayerConfiguration", missingConfiguration.Message);

            TestReflection.SetField(firstLayer, "configuration", main);
            TestReflection.SetField(secondLayer, "configuration", main);
            var duplicateConfiguration = Assert.Throws<System.InvalidOperationException>(
                () => root.EnsureInitialized());
            StringAssert.Contains(
                "binds UILayerConfiguration",
                duplicateConfiguration.Message);

            TestReflection.SetField(secondLayer, "configuration", duplicateId);
            var duplicateLayerID = Assert.Throws<System.InvalidOperationException>(
                () => root.EnsureInitialized());
            StringAssert.Contains("duplicate layer id", duplicateLayerID.Message);

            TestReflection.SetField(secondLayer, "configuration", popup);
            root.EnsureInitialized();
            Assert.IsTrue(root.TryGetLayer(main, out UILayer resolvedMain));
            Assert.AreSame(firstLayer, resolvedMain);
            Assert.IsTrue(root.TryGetLayer(popup, out UILayer resolvedPopup));
            Assert.AreSame(secondLayer, resolvedPopup);
            Assert.IsTrue(root.TryGetLayer("Main", out resolvedMain));
            Assert.AreSame(firstLayer, resolvedMain);
            Assert.AreEqual("Main", firstLayer.LayerID);
            Assert.AreEqual("Main", firstLayer.DisplayName);
            Assert.IsFalse(root.TryGetLayer((UILayerConfiguration)null, out _));
        }

        private UIWindow CreateWindow(string windowId, int priority)
        {
            GameObject windowObject = Track(new GameObject(windowId, typeof(RectTransform)));
            UIWindow window = windowObject.AddComponent<UIWindow>();
            UIWindowConfiguration configuration =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            _configurations.Add(configuration);
            TestReflection.SetField(configuration, "priority", priority);
            TestReflection.SetField(window, "_windowId", windowId);
            TestReflection.SetField(window, "_configuration", configuration);
            return window;
        }

        private GameObject Track(GameObject gameObject)
        {
            _objects.Add(gameObject);
            return gameObject;
        }

        private static void Attach(UILayer layer, UIWindow window)
        {
            TestReflection.Invoke(layer, "Attach", window);
        }

        private static bool Detach(UILayer layer, UIWindow window)
        {
            return (bool)TestReflection.Invoke(layer, "Detach", window);
        }
    }
}
