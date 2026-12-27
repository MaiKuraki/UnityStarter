using System;
using System.Collections.Generic;
using System.Reflection;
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
                    UnityEngine.Object.DestroyImmediate(_objects[i]);
                }
            }

            for (int i = _configurations.Count - 1; i >= 0; i--)
            {
                if (_configurations[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_configurations[i]);
                }
            }

            for (int i = _layerConfigurations.Count - 1; i >= 0; i--)
            {
                if (_layerConfigurations[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_layerConfigurations[i]);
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
        public void UIWindow_IsVisibilityRequested_DefaultsTrueTracksSetVisibleAndIgnoresExternalSetActive()
        {
            GameObject windowObject = Track(new GameObject(
                "LocalVisibilityWindow",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            CanvasGroup canvasGroup = windowObject.GetComponent<CanvasGroup>();
            UIWindow window = windowObject.AddComponent<UIWindow>();

            Assert.IsTrue(window.IsVisibilityRequested,
                "IsVisibilityRequested defaults to true before Awake and SetVisible.");
            TestReflection.Invoke(window, "Awake");
            Assert.IsTrue(window.IsVisibilityRequested);
            Assert.AreEqual(UIWindowState.Created, window.State);

            window.SetVisible(false);
            Assert.IsFalse(window.IsVisibilityRequested);
            Assert.IsTrue(windowObject.activeSelf, "CullWhenHidden defaults to false so GameObject stays active.");
            Assert.AreEqual(0f, canvasGroup.alpha);
            Assert.IsFalse(canvasGroup.interactable);
            Assert.IsFalse(canvasGroup.blocksRaycasts);
            Assert.AreEqual(UIWindowState.Created, window.State, "SetVisible must not mutate session State.");

            window.SetVisible(true);
            Assert.IsTrue(window.IsVisibilityRequested);
            Assert.AreEqual(1f, canvasGroup.alpha);
            Assert.IsTrue(canvasGroup.interactable);
            Assert.IsTrue(canvasGroup.blocksRaycasts);
            Assert.AreEqual(UIWindowState.Created, window.State);

            windowObject.SetActive(false);
            Assert.IsTrue(window.IsVisibilityRequested,
                "IsVisibilityRequested tracks SetVisible intent only and must not mirror external SetActive calls.");
            windowObject.SetActive(true);

            for (int i = 0; i < 128; i++)
            {
                if (!window.IsVisibilityRequested)
                {
                    Assert.Fail("warmup IsVisibilityRequested expected true");
                }
            }

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            bool observed = true;
            for (int i = 0; i < 512; i++)
            {
                observed &= window.IsVisibilityRequested;
            }

            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.IsTrue(observed);
            Assert.AreEqual(0L, allocated, "IsVisibilityRequested getter must allocate zero managed bytes.");

            GameObject bareObject = Track(new GameObject("NoCanvasGroupWindow", typeof(RectTransform)));
            UIWindow bareWindow = bareObject.AddComponent<UIWindow>();
            TestReflection.Invoke(bareWindow, "Awake");
            Assert.IsTrue(bareWindow.IsVisibilityRequested);
            bareWindow.SetVisible(false);
            Assert.IsFalse(bareWindow.IsVisibilityRequested);
            Assert.IsFalse(bareObject.activeSelf, "Without CanvasGroup SetVisible keeps its SetActive behavior.");
            bareWindow.SetVisible(true);
            Assert.IsTrue(bareWindow.IsVisibilityRequested);
            Assert.IsTrue(bareObject.activeSelf);
        }

        [Test]
        public void UIWindow_IsVisibilityRequested_CullWhenHidden_ReflectsSetVisibleActivation()
        {
            GameObject windowObject = Track(new GameObject(
                "CulledVisibilityWindow",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            UIWindow window = windowObject.AddComponent<UIWindow>();
            TestReflection.Invoke(window, "Awake");

            UIWindowConfiguration configuration =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            _configurations.Add(configuration);
            TestReflection.SetField(configuration, "cullWhenHidden", true);
            TestReflection.SetField(window, "_configuration", configuration);

            window.SetVisible(false);
            Assert.IsFalse(window.IsVisibilityRequested);
            Assert.IsFalse(windowObject.activeSelf);
            Assert.AreEqual(UIWindowState.Created, window.State);

            window.SetVisible(true);
            Assert.IsTrue(window.IsVisibilityRequested);
            Assert.IsTrue(windowObject.activeSelf);
            Assert.AreEqual(UIWindowState.Created, window.State);
        }

        [Test]
        public void UIWindow_IsVisibilityRequested_OnlyWrittenBySetVisible_NotByDestroyOrForceClosed()
        {
            GameObject objectA = Track(new GameObject("DestroyA", typeof(RectTransform), typeof(CanvasGroup)));
            UIWindow windowA = objectA.AddComponent<UIWindow>();
            TestReflection.Invoke(windowA, "Awake");

            windowA.SetVisible(false);
            TestReflection.Invoke(windowA, "Awake");
            Assert.IsFalse(windowA.IsVisibilityRequested, "Awake must not rewrite local visibility intent.");

            TestReflection.Invoke(windowA, "ForceClosed", true);
            Assert.AreEqual(UIWindowState.Closed, windowA.State);
            Assert.IsFalse(windowA.IsVisibilityRequested,
                "ForceClosed must not overwrite a SetVisible(false) intent.");
            TestReflection.Invoke(windowA, "OnDestroy");
            Assert.IsFalse(windowA.IsVisibilityRequested, "OnDestroy must not clear a hidden SetVisible intent.");
            TestReflection.Invoke(windowA, "NotifyDestroyed");
            Assert.IsFalse(windowA.IsVisibilityRequested, "NotifyDestroyed must not rewrite hidden intent.");

            GameObject objectB = Track(new GameObject("DestroyB", typeof(RectTransform), typeof(CanvasGroup)));
            UIWindow windowB = objectB.AddComponent<UIWindow>();
            TestReflection.Invoke(windowB, "Awake");
            windowB.SetVisible(false);
            windowB.SetVisible(true);
            Assert.IsTrue(windowB.IsVisibilityRequested);

            TestReflection.Invoke(windowB, "ForceClosed", true);
            Assert.AreEqual(UIWindowState.Closed, windowB.State);
            Assert.IsTrue(windowB.IsVisibilityRequested,
                "ForceClosed must not overwrite a SetVisible(true) intent.");

            GameObject objectC = Track(new GameObject("DestroyC", typeof(RectTransform), typeof(CanvasGroup)));
            UIWindow windowC = objectC.AddComponent<UIWindow>();
            TestReflection.Invoke(windowC, "Awake");
            Assert.IsTrue(windowC.IsVisibilityRequested);
            TestReflection.Invoke(windowC, "NotifyDestroyed");
            Assert.IsTrue(windowC.IsVisibilityRequested,
                "Lifetime relay destroy notification must not rewrite local intent.");
            TestReflection.Invoke(windowC, "NotifyDestroyed");
            Assert.IsTrue(windowC.IsVisibilityRequested,
                "Repeated destroy notification stays idempotent and never writes local intent.");
            TestReflection.Invoke(windowC, "OnDestroy");
            Assert.IsTrue(windowC.IsVisibilityRequested,
                "OnDestroy must not rewrite a SetVisible(true) intent.");
        }

        [Test]
        public void UIWindow_SetVisible_IsNonVirtualTemplateWithPrivateNonSerializedIntent()
        {
            MethodInfo setVisible = typeof(UIWindow).GetMethod("SetVisible");
            Assert.IsNotNull(setVisible);
            Assert.IsFalse(setVisible.IsVirtual, "SetVisible must be a non-virtual template method.");
            Assert.AreEqual(typeof(void), setVisible.ReturnType);

            PropertyInfo intentProperty = typeof(UIWindow).GetProperty("IsVisibilityRequested");
            Assert.IsNotNull(intentProperty);
            Assert.IsFalse(intentProperty.GetGetMethod().IsVirtual);
            Assert.IsNotNull(intentProperty.GetSetMethod(true));
            Assert.IsTrue(intentProperty.GetSetMethod(true).IsPrivate,
                "Only UIWindow itself (SetVisible) may write IsVisibilityRequested.");

            GameObject windowObject = Track(new GameObject(
                "SerializationProbeWindow",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            UIWindow window = windowObject.AddComponent<UIWindow>();
            var serialized = new SerializedObject(window);
            SerializedProperty iterator = serialized.GetIterator();
            bool enterChildren = true;
            bool foundIntent = false;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "IsVisibilityRequested")
                {
                    foundIntent = true;
                }
            }

            Assert.IsFalse(foundIntent, "IsVisibilityRequested is a runtime-only intent and never serialized.");
        }

        [Test]
        public void UIWindow_OnVisibilityChanged_ObservesCommittedStateWithoutBaseCall()
        {
            GameObject windowObject = Track(new GameObject(
                "HookOrderWindow",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            CanvasGroup canvasGroup = windowObject.GetComponent<CanvasGroup>();
            var window = windowObject.AddComponent<VisibilityHookProbeWindow>();
            TestReflection.Invoke(window, "Awake");

            Assert.AreEqual(0, window.HookCallCount);
            window.SetVisible(false);
            Assert.AreEqual(1, window.HookCallCount);
            Assert.IsFalse(window.LastHookVisible);
            Assert.IsFalse(window.ObservedIntentAtHook);
            Assert.AreEqual(0f, window.ObservedAlphaAtHook);
            Assert.IsFalse(window.ObservedInteractableAtHook);
            Assert.IsFalse(window.ObservedBlocksRaycastsAtHook);

            canvasGroup.alpha = 0.5f;
            window.SetVisible(true);
            Assert.AreEqual(2, window.HookCallCount);
            Assert.IsTrue(window.LastHookVisible);
            Assert.IsTrue(window.ObservedIntentAtHook);
            Assert.AreEqual(1f, window.ObservedAlphaAtHook,
                "Base CanvasGroup view must already be applied when OnVisibilityChanged runs.");
            Assert.IsTrue(window.ObservedInteractableAtHook);
            Assert.IsTrue(window.ObservedBlocksRaycastsAtHook);
            Assert.AreEqual(1, window.MaxHookDepth);
        }

        [Test]
        public void UIWindow_OnVisibilityChanged_ReentrantSetVisibleThrowsAndRecovers()
        {
            GameObject windowObject = Track(new GameObject(
                "HookReentryWindow",
                typeof(RectTransform),
                typeof(CanvasGroup)));
            var window = windowObject.AddComponent<VisibilityHookProbeWindow>();
            TestReflection.Invoke(window, "Awake");
            window.ReenterOnNextHook = true;

            Assert.Throws<InvalidOperationException>(() => window.SetVisible(false));
            Assert.AreEqual(1, window.HookCallCount,
                "The reentrant inner SetVisible must throw before mutating state or invoking the hook again.");
            Assert.IsFalse(window.ObservedIntentAtHook,
                "Outer SetVisible(false) writes intent and view before invoking the hook.");
            Assert.IsFalse(window.IsVisibilityRequested);
            Assert.AreEqual(0f, window.CanvasGroup.alpha);
            Assert.IsFalse((bool)TestReflection.GetField(window, "_isApplyingVisibility"),
                "Reentrancy guard flag must be reset in finally even when the hook throws.");

            window.SetVisible(true);
            Assert.IsTrue(window.IsVisibilityRequested);
            Assert.AreEqual(1f, window.CanvasGroup.alpha);
            Assert.AreEqual(2, window.HookCallCount);
            Assert.IsTrue(window.ObservedIntentAtHook);
            Assert.AreEqual(1, window.MaxHookDepth);

            window.ReenterOnNextHook = true;
            Assert.Throws<InvalidOperationException>(() => window.SetVisible(false));
            Assert.IsFalse((bool)TestReflection.GetField(window, "_isApplyingVisibility"));
            window.SetVisible(false);
            Assert.IsFalse(window.IsVisibilityRequested);
            Assert.AreEqual(0f, window.CanvasGroup.alpha);
        }

        private sealed class VisibilityHookProbeWindow : UIWindow
        {
            private int _hookDepth;

            public int HookCallCount { get; private set; }
            public int MaxHookDepth { get; private set; }
            public bool LastHookVisible { get; private set; }
            public bool ObservedIntentAtHook { get; private set; }
            public float ObservedAlphaAtHook { get; private set; }
            public bool ObservedInteractableAtHook { get; private set; }
            public bool ObservedBlocksRaycastsAtHook { get; private set; }
            public bool ReenterOnNextHook { get; set; }

            protected override void OnVisibilityChanged(bool visible)
            {
                _hookDepth++;
                if (_hookDepth > MaxHookDepth)
                {
                    MaxHookDepth = _hookDepth;
                }

                try
                {
                    HookCallCount++;
                    LastHookVisible = visible;
                    ObservedIntentAtHook = IsVisibilityRequested;
                    ObservedAlphaAtHook = CanvasGroup != null ? CanvasGroup.alpha : -1f;
                    ObservedInteractableAtHook = CanvasGroup != null && CanvasGroup.interactable;
                    ObservedBlocksRaycastsAtHook = CanvasGroup != null && CanvasGroup.blocksRaycasts;

                    if (ReenterOnNextHook)
                    {
                        ReenterOnNextHook = false;
                        SetVisible(!visible);
                    }
                }
                finally
                {
                    _hookDepth--;
                }
            }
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
