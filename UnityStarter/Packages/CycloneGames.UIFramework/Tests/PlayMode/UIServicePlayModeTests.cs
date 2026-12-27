using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.PlayMode
{
    public sealed class UIServicePlayModeTests
    {
        private sealed class CountingBinder : IUIWindowBinder
        {
            public int DisposeCount { get; private set; }

            public IUIWindowBinding Bind(UIWindowBindingContext context)
            {
                return new Binding(this);
            }

            private sealed class Binding : IUIWindowBinding
            {
                private CountingBinder _owner;

                public Binding(CountingBinder owner)
                {
                    _owner = owner;
                }

                public void OnWindowStateChanged(WindowStateCallbackType state) { }

                public void Dispose()
                {
                    CountingBinder owner = _owner;
                    if (owner == null)
                    {
                        return;
                    }

                    _owner = null;
                    owner.DisposeCount++;
                }
            }
        }

        private sealed class GatedCloseTransitionDriver : IUIWindowTransitionDriver
        {
            private readonly UniTaskCompletionSource _gate = new UniTaskCompletionSource();

            public CancellationToken ObservedCloseToken { get; private set; }

            public UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
            {
                ObservedCloseToken = cancellationToken;
                return _gate.Task.AttachExternalCancellation(cancellationToken);
            }

            public void Release() => _gate.TrySetResult();
        }

        [UnityTest]
        public IEnumerator SceneBoundWindow_ClosesWhenActiveSceneChanges()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                Scene originalScene = SceneManager.GetActiveScene();
                Scene temporaryScene = default;

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "SceneWindow",
                        layerConfiguration,
                        sceneBound: true,
                        owned);
                    service = new UIService(root);

                    UIWindow window = await service.OpenAsync(configuration);
                    Assert.AreEqual(1, service.ActiveWindowCount);
                    Assert.IsTrue(window.IsSceneBound);
                    Assert.AreEqual(originalScene.handle, window.BoundSceneHandle);

                    temporaryScene = SceneManager.CreateScene(
                        "UIFramework_PlayMode_" + Guid.NewGuid().ToString("N"));
                    Assert.IsTrue(SceneManager.SetActiveScene(temporaryScene));
                    await UniTask.Yield(PlayerLoopTiming.Update);

                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("SceneWindow", out _));
                }
                finally
                {
                    service?.Dispose();

                    if (originalScene.IsValid() && originalScene.isLoaded)
                    {
                        SceneManager.SetActiveScene(originalScene);
                    }

                    if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                    {
                        AsyncOperation unload = SceneManager.UnloadSceneAsync(temporaryScene);
                        while (unload != null && !unload.isDone)
                        {
                            await UniTask.Yield(PlayerLoopTiming.Update);
                        }
                    }

                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator ExternalDestroy_RemovesSessionAndDisposesBinding()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "ExternalDestroyWindow",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    var binder = new CountingBinder();
                    service = new UIService(
                        root,
                        assetProvider: null,
                        options: null,
                        binders: new IUIWindowBinder[] { binder });
                    UIWindow window = await service.OpenAsync(configuration);

                    UnityEngine.Object.Destroy(window.gameObject);
                    await UniTask.Yield(PlayerLoopTiming.Update);

                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("ExternalDestroyWindow", out _));
                    Assert.AreEqual(1, binder.DisposeCount);
                }
                finally
                {
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator ExternalDestroyDuringClose_CancelsTargetLifetimeTransition()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var transition = new GatedCloseTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "DestroyDuringClose",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    service = new UIService(
                        root,
                        options: new UIServiceOptions
                        {
                            DefaultTransitionDriver = transition,
                        });
                    UIWindow window = await service.OpenAsync(configuration);
                    UniTask<bool> close = service.CloseAsync("DestroyDuringClose");
                    Assert.AreEqual(UniTaskStatus.Pending, close.Status);

                    UnityEngine.Object.Destroy(window.gameObject);
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    Assert.IsTrue(await close);

                    Assert.IsTrue(transition.ObservedCloseToken.IsCancellationRequested);
                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("DestroyDuringClose", out _));
                }
                finally
                {
                    transition.Release();
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator IsVisibilityRequested_TracksSetVisibleWithoutChangingState_AndRealDestroyPreservesIntent()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "PlayModeLocalVisibility",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    service = new UIService(root);

                    UIWindow window = await service.OpenAsync(configuration);
                    Assert.IsTrue(window.IsVisibilityRequested);
                    Assert.AreEqual(UIWindowState.Open, window.State);

                    window.SetVisible(false);
                    Assert.IsFalse(window.IsVisibilityRequested);
                    Assert.AreEqual(UIWindowState.Open, window.State,
                        "SetVisible(false) must leave session state Open.");
                    Assert.IsTrue(window.gameObject.activeSelf);

                    window.SetVisible(true);
                    Assert.IsTrue(window.IsVisibilityRequested);
                    Assert.AreEqual(UIWindowState.Open, window.State);

                    UIWindow destroyedReference = window;
                    UnityEngine.Object.Destroy(window.gameObject);

                    int frames = 0;
                    while (frames < 30 && service.ActiveWindowCount != 0)
                    {
                        frames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("PlayModeLocalVisibility", out _));
                    Assert.IsTrue(destroyedReference.IsVisibilityRequested,
                        "Engine teardown must not rewrite the last SetVisible(true) intent.");
                    Assert.AreEqual(UIWindowState.Closed, destroyedReference.State);
                }
                finally
                {
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator ExternalDestroyDuringOpenTransition_ConvergesWithinBoundedFrames()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var transition = new GatedOpenTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "DestroyDuringOpen",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    service = new UIService(
                        root,
                        options: new UIServiceOptions
                        {
                            DefaultTransitionDriver = transition,
                        });

                    UniTask<UIWindow> openTask = service.OpenAsync(configuration);
                    int waitFrames = 0;
                    while (!transition.OpenStarted && waitFrames < 30)
                    {
                        waitFrames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.IsTrue(transition.OpenStarted, "Open transition must have started.");
                    Assert.AreEqual(UniTaskStatus.Pending, openTask.Status,
                        "Open must still be waiting on the gated transition before Destroy.");

                    UIWindow[] liveWindows = root.GetComponentsInChildren<UIWindow>(true);
                    Assert.AreEqual(1, liveWindows.Length);
                    UIWindow window = liveWindows[0];
                    Assert.IsTrue(window.IsVisibilityRequested);
                    Assert.AreEqual(UIWindowState.Opening, window.State);

                    UnityEngine.Object.Destroy(window.gameObject);

                    int frames = 0;
                    while (openTask.Status == UniTaskStatus.Pending && frames < 30)
                    {
                        frames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(
                        UniTaskStatus.Pending,
                        openTask.Status,
                        "Externally destroyed window during open transition must not leave OpenAsync hanging.");

                    Exception observed = null;
                    try
                    {
                        await openTask;
                    }
                    catch (Exception exception)
                    {
                        observed = exception;
                    }

                    Assert.IsInstanceOf<InvalidOperationException>(observed);
                    Assert.IsTrue(transition.ObservedOpenToken.IsCancellationRequested);
                    Assert.IsTrue(window.IsVisibilityRequested,
                        "Managed teardown must not rewrite the last SetVisible(true) intent on the retained reference.");
                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("DestroyDuringOpen", out _));
                }
                finally
                {
                    transition.Release();
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator SetVisibleFalseDuringOpen_StopsPerFrameAlphaWriterAndCommitsHiddenOpen()
        {
            return UniTask.ToCoroutine(async () =>
            {
                const string windowId = "PerFrameAlphaWriterWin";
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var driver = new PerFrameAlphaWriterTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    TrackingAssetProvider provider = CreateProviderAssets(
                        windowId,
                        layerConfiguration,
                        owned,
                        out _);
                    var binder = new CountingBinder();
                    service = new UIService(
                        root,
                        assetProvider: provider,
                        options: null,
                        binders: new IUIWindowBinder[] { binder });

                    UniTask<UIWindow> openTask = service.OpenAsync(
                        windowId,
                        new UIOpenOptions(transitionDriver: driver));
                    UIWindow window = null;
                    int frames = 0;
                    while (frames < 90 && (window == null || driver.WriteCount < 3))
                    {
                        frames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        window = FindLiveWindow(root, windowId);
                    }

                    Assert.IsNotNull(window, "Window must be instantiated under root.");
                    Assert.IsTrue(driver.OpenStarted);
                    Assert.GreaterOrEqual(driver.WriteCount, 3,
                        "Driver must have written alpha on multiple frames before local hide.");
                    Assert.AreEqual(UIWindowState.Opening, window.State);
                    Assert.AreEqual(UniTaskStatus.Pending, openTask.Status);

                    window.SetVisible(false);

                    int settleFrames = 0;
                    while (openTask.Status == UniTaskStatus.Pending && settleFrames < 90)
                    {
                        settleFrames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, openTask.Status,
                        "OpenAsync must complete within bounded frames after local hide stops the writer.");
                    UIWindow opened = await openTask;
                    Assert.AreSame(window, opened);
                    Assert.AreEqual(UIWindowState.Open, window.State,
                        "Local hide must commit Open session rather than rolling it back.");
                    Assert.IsFalse(window.IsVisibilityRequested);
                    Assert.IsTrue(driver.StoppedByCancellation,
                        "Driver must observe cancellation through its PlayOpenAsync ct.");
                    Assert.IsTrue(driver.OpenLoopExited);

                    int settledWriteCount = driver.WriteCount;
                    for (int i = 0; i < 5; i++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        Assert.AreEqual(0f, window.CanvasGroup.alpha,
                            "CanvasGroup alpha must stay 0 after transition cancellation.");
                        Assert.IsFalse(window.CanvasGroup.interactable);
                        Assert.IsFalse(window.CanvasGroup.blocksRaycasts);
                    }

                    Assert.AreEqual(settledWriteCount, driver.WriteCount,
                        "Per-frame writer must never touch alpha again after cancellation.");
                    Assert.IsTrue(window.IsVisibilityRequested == false);
                    Assert.AreEqual(1, service.ActiveWindowCount);
                    Assert.IsTrue(service.TryGetWindow(windowId, out UIWindow tracked));
                    Assert.AreSame(window, tracked);
                    Assert.AreEqual(0, binder.DisposeCount, "Binding must not be rolled back by local hide.");
                    Assert.AreEqual(0, provider.ConfigurationLease.DisposeCount);
                    Assert.AreEqual(0, provider.PrefabLease.DisposeCount);

                    window.SetVisible(true);
                    Assert.IsTrue(window.IsVisibilityRequested);
                    Assert.AreEqual(1f, window.CanvasGroup.alpha);
                    Assert.IsTrue(window.CanvasGroup.interactable);
                    Assert.IsTrue(window.CanvasGroup.blocksRaycasts);
                    Assert.AreEqual(UIWindowState.Open, window.State);
                }
                finally
                {
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator SetVisibleFalseInsideOnOpening_SkipsOpenTransitionAndCommitsHiddenOpen()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var driver = new CountingOpenTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration1 = CreateConfiguration(
                        "HideInOnOpening",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    var prefab1 = new GameObject(
                        "HideOnOpeningTemplate",
                        typeof(RectTransform),
                        typeof(CanvasGroup));
                    owned.Add(prefab1);
                    prefab1.AddComponent<HideOnOpeningProbeWindow>();
                    SetField(configuration1, "windowPrefab", prefab1.GetComponent<UIWindow>());
                    service = new UIService(root);

                    UniTask<UIWindow> open1 = service.OpenAsync(
                        configuration1,
                        new UIOpenOptions(transitionDriver: driver));
                    for (int i = 0; i < 60 && open1.Status == UniTaskStatus.Pending; i++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, open1.Status);
                    UIWindow window1 = await open1;
                    Assert.AreEqual(0, driver.OpenCallCount,
                        "Transition driver PlayOpenAsync must not be called when hidden in OnOpening.");
                    Assert.AreEqual(UIWindowState.Open, window1.State);
                    Assert.IsFalse(window1.IsVisibilityRequested);
                    Assert.AreEqual(0f, window1.CanvasGroup.alpha);

                    UIWindowConfiguration configuration2 = CreateConfiguration(
                        "HideInAwake",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    var prefab2 = new GameObject(
                        "HideInAwakeTemplate",
                        typeof(RectTransform),
                        typeof(CanvasGroup));
                    owned.Add(prefab2);
                    prefab2.AddComponent<HideInAwakeProbeWindow>();
                    SetField(configuration2, "windowPrefab", prefab2.GetComponent<UIWindow>());

                    UniTask<UIWindow> open2 = service.OpenAsync(
                        configuration2,
                        new UIOpenOptions(transitionDriver: driver));
                    for (int i = 0; i < 60 && open2.Status == UniTaskStatus.Pending; i++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, open2.Status);
                    UIWindow window2 = await open2;
                    var awakeProbe = (HideInAwakeProbeWindow)window2;
                    Assert.IsFalse(awakeProbe.IntentSeenInOnOpening,
                        "InitializeRuntime between Awake and OnOpening must not reset SetVisible(false) intent.");
                    Assert.AreEqual(0, driver.OpenCallCount,
                        "Transition driver must also be skipped when hidden in Awake.");
                    Assert.AreEqual(UIWindowState.Open, window2.State);
                    Assert.IsFalse(window2.IsVisibilityRequested);
                    Assert.AreEqual(0f, window2.CanvasGroup.alpha);

                    window2.SetVisible(true);
                    Assert.IsTrue(window2.IsVisibilityRequested);
                    Assert.AreEqual(1f, window2.CanvasGroup.alpha);
                }
                finally
                {
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator LocalHideAndCloseAsyncInSameFrameDuringOpen_ConvergesToClosedWithoutOrphan()
        {
            return UniTask.ToCoroutine(async () =>
            {
                const string windowId = "HideCloseRaceWin";
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var transition = new GatedOpenTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    TrackingAssetProvider provider = CreateProviderAssets(
                        windowId,
                        layerConfiguration,
                        owned,
                        out _);
                    var binder = new CountingBinder();
                    service = new UIService(
                        root,
                        assetProvider: provider,
                        options: null,
                        binders: new IUIWindowBinder[] { binder });

                    UniTask<UIWindow> openTask = service.OpenAsync(
                        windowId,
                        new UIOpenOptions(transitionDriver: transition));
                    UIWindow window = null;
                    int frames = 0;
                    while (frames < 90 && (!transition.OpenStarted || window == null))
                    {
                        frames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        window = FindLiveWindow(root, windowId);
                    }

                    Assert.IsNotNull(window);
                    Assert.IsTrue(transition.OpenStarted);
                    Assert.AreEqual(UIWindowState.Opening, window.State);

                    window.SetVisible(false);
                    UniTask<bool> closeTask = service.CloseAsync(windowId);

                    int settleFrames = 0;
                    while ((openTask.Status == UniTaskStatus.Pending ||
                            closeTask.Status == UniTaskStatus.Pending) && settleFrames < 120)
                    {
                        settleFrames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, openTask.Status,
                        "OpenAsync must settle after same-frame local hide plus CloseAsync.");
                    Assert.AreNotEqual(UniTaskStatus.Pending, closeTask.Status,
                        "CloseAsync must settle after same-frame local hide plus CloseAsync.");
                    Assert.IsTrue(await closeTask);

                    Exception openOutcome = null;
                    try
                    {
                        await openTask;
                    }
                    catch (Exception exception)
                    {
                        openOutcome = exception;
                    }

                    Assert.IsTrue(openOutcome == null || openOutcome is OperationCanceledException,
                        "OpenAsync must only either commit cleanly before CloseAsync or cancel: " + openOutcome);

                    for (int i = 0; i < 3; i++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow(windowId, out _));
                    Assert.IsTrue(window == null, "Closed window GameObject must be destroyed.");
                    Assert.IsFalse(window.IsVisibilityRequested);
                    Assert.AreEqual(1, binder.DisposeCount, "Binding must be disposed exactly once.");
                    Assert.AreEqual(1, provider.ConfigurationLease.DisposeCount,
                        "Configuration lease must be disposed exactly once.");
                    Assert.AreEqual(1, provider.PrefabLease.DisposeCount,
                        "Prefab lease must be disposed exactly once.");
                }
                finally
                {
                    transition.Release();
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        [UnityTest]
        public IEnumerator ExternalDestroyAfterLocalHideDuringOpen_ConvergesCleanly()
        {
            return UniTask.ToCoroutine(async () =>
            {
                const string windowId = "HideThenDestroyWin";
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                var transition = new GatedOpenTransitionDriver();

                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    TrackingAssetProvider provider = CreateProviderAssets(
                        windowId,
                        layerConfiguration,
                        owned,
                        out _);
                    var binder = new CountingBinder();
                    service = new UIService(
                        root,
                        assetProvider: provider,
                        options: null,
                        binders: new IUIWindowBinder[] { binder });

                    UniTask<UIWindow> openTask = service.OpenAsync(
                        windowId,
                        new UIOpenOptions(transitionDriver: transition));
                    UIWindow window = null;
                    int frames = 0;
                    while (frames < 90 && (!transition.OpenStarted || window == null))
                    {
                        frames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        window = FindLiveWindow(root, windowId);
                    }

                    Assert.IsNotNull(window);
                    Assert.IsTrue(transition.OpenStarted);
                    Assert.AreEqual(UIWindowState.Opening, window.State);

                    window.SetVisible(false);
                    UnityEngine.Object.Destroy(window.gameObject);

                    int settleFrames = 0;
                    while ((openTask.Status == UniTaskStatus.Pending || service.ActiveWindowCount != 0) &&
                           settleFrames < 120)
                    {
                        settleFrames++;
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, openTask.Status,
                        "OpenAsync must not hang when window is destroyed externally after local hide.");
                    Exception openOutcome = null;
                    try
                    {
                        await openTask;
                    }
                    catch (Exception exception)
                    {
                        openOutcome = exception;
                    }

                    Assert.IsTrue(
                        openOutcome == null ||
                        openOutcome is OperationCanceledException ||
                        openOutcome is InvalidOperationException,
                        "External destroy after local hide must converge cleanly: " + openOutcome);

                    for (int i = 0; i < 3; i++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow(windowId, out _));
                    Assert.IsTrue(window == null);
                    Assert.IsFalse(window.IsVisibilityRequested,
                        "External destroy must not rewrite the last SetVisible(false) intent.");
                    Assert.AreEqual(1, binder.DisposeCount, "Binding must be disposed exactly once.");
                    Assert.AreEqual(1, provider.ConfigurationLease.DisposeCount,
                        "Configuration lease must be disposed exactly once.");
                    Assert.AreEqual(1, provider.PrefabLease.DisposeCount,
                        "Prefab lease must be disposed exactly once.");
                }
                finally
                {
                    transition.Release();
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        private sealed class PerFrameAlphaWriterTransitionDriver : IUIWindowTransitionDriver
        {
            public int WriteCount { get; private set; }
            public bool OpenStarted { get; private set; }
            public bool StoppedByCancellation { get; private set; }
            public bool OpenLoopExited { get; private set; }

            public async UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
            {
                OpenStarted = true;
                try
                {
                    while (true)
                    {
                        window.CanvasGroup.alpha = 0.5f;
                        WriteCount++;
                        await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    StoppedByCancellation = true;
                }
                finally
                {
                    OpenLoopExited = true;
                }
            }

            public UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }
        }

        private sealed class CountingOpenTransitionDriver : IUIWindowTransitionDriver
        {
            public int OpenCallCount { get; private set; }

            public UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
            {
                OpenCallCount++;
                return UniTask.CompletedTask;
            }

            public UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }
        }

        private sealed class HideOnOpeningProbeWindow : UIWindow
        {
            protected override void OnOpening()
            {
                base.OnOpening();
                SetVisible(false);
            }
        }

        private sealed class HideInAwakeProbeWindow : UIWindow
        {
            public bool IntentSeenInOnOpening { get; private set; } = true;

            protected override void Awake()
            {
                base.Awake();
                SetVisible(false);
            }

            protected override void OnOpening()
            {
                base.OnOpening();
                IntentSeenInOnOpening = IsVisibilityRequested;
            }
        }

        private sealed class TrackingLease<TAsset> : IUIAssetLease<TAsset>
            where TAsset : UnityEngine.Object
        {
            public TrackingLease(TAsset asset)
            {
                Asset = asset;
            }

            public TAsset Asset { get; }
            public int DisposeCount { get; private set; }

            public void Dispose() => DisposeCount++;
        }

        private sealed class TrackingAssetProvider : IUIWindowAssetProvider
        {
            public TrackingAssetProvider(
                TrackingLease<UIWindowConfiguration> configurationLease,
                TrackingLease<GameObject> prefabLease)
            {
                ConfigurationLease = configurationLease;
                PrefabLease = prefabLease;
            }

            public TrackingLease<UIWindowConfiguration> ConfigurationLease { get; }
            public TrackingLease<GameObject> PrefabLease { get; }

            public UniTask<IUIAssetLease<UIWindowConfiguration>> AcquireConfigurationAsync(
                string windowId,
                UIAssetLoadContext context,
                CancellationToken cancellationToken)
            {
                return UniTask.FromResult<IUIAssetLease<UIWindowConfiguration>>(ConfigurationLease);
            }

            public UniTask<IUIAssetLease<GameObject>> AcquirePrefabAsync(
                UIAssetReference reference,
                UIAssetLoadContext context,
                CancellationToken cancellationToken)
            {
                return UniTask.FromResult<IUIAssetLease<GameObject>>(PrefabLease);
            }
        }

        private static TrackingAssetProvider CreateProviderAssets(
            string windowId,
            UILayerConfiguration layer,
            List<UnityEngine.Object> owned,
            out GameObject prefabObject)
        {
            prefabObject = new GameObject(
                windowId + "_Template",
                typeof(RectTransform),
                typeof(CanvasGroup));
            prefabObject.AddComponent<UIWindow>();
            owned.Add(prefabObject);

            var configuration = ScriptableObject.CreateInstance<UIWindowConfiguration>();
            SetField(configuration, "windowId", windowId);
            SetField(configuration, "source", UIWindowConfiguration.PrefabSource.AssetReference);
            SetField(configuration, "prefabAssetRef", new UIAssetReference("UI/" + windowId));
            SetField(configuration, "layer", layer);
            SetField(configuration, "isSceneBound", false);
            owned.Add(configuration);

            return new TrackingAssetProvider(
                new TrackingLease<UIWindowConfiguration>(configuration),
                new TrackingLease<GameObject>(prefabObject));
        }

        private static UIWindow FindLiveWindow(UIRoot root, string windowId)
        {
            UIWindow[] windows = root.GetComponentsInChildren<UIWindow>(true);
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].gameObject.name == windowId)
                {
                    return windows[i];
                }
            }

            return null;
        }

        private sealed class GatedOpenTransitionDriver : IUIWindowTransitionDriver
        {
            private readonly UniTaskCompletionSource _gate = new UniTaskCompletionSource();

            public bool OpenStarted { get; private set; }
            public CancellationToken ObservedOpenToken { get; private set; }

            public UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
            {
                OpenStarted = true;
                ObservedOpenToken = cancellationToken;
                return _gate.Task.AttachExternalCancellation(cancellationToken);
            }

            public UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public void Release() => _gate.TrySetResult();
        }

        [UnityTest]
        public IEnumerator LifecycleInjectionOrder_AwakePrecedesInjectionAndOnOpeningFollowsBindAndStartOpen()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                InjectionProbeWindow.Trace = new List<string>(8);
                try
                {
                    UIRoot root = CreateRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateConfiguration(
                        "PlayProbeWindow",
                        layerConfiguration,
                        sceneBound: false,
                        owned);
                    var prefabObject = new GameObject(
                        "PlayProbeWindow_Prefab",
                        typeof(RectTransform),
                        typeof(CanvasGroup));
                    owned.Add(prefabObject);
                    prefabObject.AddComponent<InjectionProbeWindow>();
                    SetField(configuration, "windowPrefab", prefabObject.GetComponent<UIWindow>());

                    var binders = new IUIWindowBinder[] { new ProbeBinder() };
                    service = new UIService(
                        root,
                        assetProvider: null,
                        options: null,
                        binders: binders);

                    UIWindow window = await service.OpenAsync(configuration);

                    Assert.AreEqual(
                        6,
                        InjectionProbeWindow.Trace.Count,
                        "Trace=" + string.Join("|", InjectionProbeWindow.Trace));
                    Assert.AreEqual(
                        "Awake:cfgNull=True:idEmpty=True:vis=True",
                        InjectionProbeWindow.Trace[0]);
                    Assert.AreEqual("Binder.Bind:cfg=True:id=PlayProbeWindow", InjectionProbeWindow.Trace[1]);
                    Assert.AreEqual("Binding:OnStartOpen", InjectionProbeWindow.Trace[2]);
                    Assert.AreEqual(
                        "Window:OnOpening:cfg=True:id=PlayProbeWindow:state=Opening:vis=True",
                        InjectionProbeWindow.Trace[3]);
                    Assert.AreEqual("Window:OnOpened:state=Open", InjectionProbeWindow.Trace[4]);
                    Assert.AreEqual("Binding:OnFinishedOpen", InjectionProbeWindow.Trace[5]);
                    Assert.AreSame(configuration, window.Configuration);
                    Assert.AreEqual("PlayProbeWindow", window.WindowId);
                    Assert.IsTrue(window.IsVisibilityRequested);
                }
                finally
                {
                    InjectionProbeWindow.Trace = null;
                    service?.Dispose();
                    for (int i = owned.Count - 1; i >= 0; i--)
                    {
                        if (owned[i] != null)
                        {
                            UnityEngine.Object.Destroy(owned[i]);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            });
        }

        private sealed class InjectionProbeWindow : UIWindow
        {
            public static List<string> Trace;

            protected override void Awake()
            {
                base.Awake();
                if (gameObject.name.EndsWith("(Clone)", StringComparison.Ordinal))
                {
                    Trace?.Add(
                        "Awake:cfgNull=" + (Configuration == null) +
                        ":idEmpty=" + (WindowId.Length == 0) +
                        ":vis=" + IsVisibilityRequested);
                }
            }

            protected override void OnOpening()
            {
                Trace?.Add(
                    "Window:OnOpening:cfg=" + (Configuration != null) +
                    ":id=" + WindowId +
                    ":state=" + State +
                    ":vis=" + IsVisibilityRequested);
            }

            protected override void OnOpened()
            {
                Trace?.Add("Window:OnOpened:state=" + State);
            }
        }

        private sealed class ProbeBinder : IUIWindowBinder
        {
            public IUIWindowBinding Bind(UIWindowBindingContext context)
            {
                InjectionProbeWindow.Trace?.Add(
                    "Binder.Bind:cfg=" + (context.Window.Configuration != null) +
                    ":id=" + context.Window.WindowId);
                return new ProbeBinding();
            }

            private sealed class ProbeBinding : IUIWindowBinding
            {
                public void OnWindowStateChanged(WindowStateCallbackType state)
                {
                    InjectionProbeWindow.Trace?.Add("Binding:" + state);
                }

                public void Dispose()
                {
                }
            }
        }

        private static UIRoot CreateRoot(
            List<UnityEngine.Object> owned,
            out UILayerConfiguration layerConfiguration)
        {
            var rootObject = new GameObject(
                "PlayModeUIRoot",
                typeof(RectTransform),
                typeof(Canvas));
            rootObject.SetActive(false);
            owned.Add(rootObject);
            UIRoot root = rootObject.AddComponent<UIRoot>();

            var layerObject = new GameObject(
                "PlayModeUILayer",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster));
            layerObject.transform.SetParent(rootObject.transform, false);
            UILayer layer = layerObject.AddComponent<UILayer>();
            layerConfiguration = ScriptableObject.CreateInstance<UILayerConfiguration>();
            SetField(layerConfiguration, "layerID", "Main");
            SetField(layerConfiguration, "displayName", "Main");
            SetField(layer, "configuration", layerConfiguration);
            owned.Add(layerConfiguration);

            SetField(root, "rootCanvas", rootObject.GetComponent<Canvas>());
            SetField(root, "layerList", new List<UILayer> { layer });
            rootObject.SetActive(true);
            return root;
        }

        private static UIWindowConfiguration CreateConfiguration(
            string windowId,
            UILayerConfiguration layer,
            bool sceneBound,
            List<UnityEngine.Object> owned)
        {
            var prefabObject = new GameObject(
                windowId + "_Prefab",
                typeof(RectTransform),
                typeof(CanvasGroup));
            UIWindow prefab = prefabObject.AddComponent<UIWindow>();
            owned.Add(prefabObject);

            UIWindowConfiguration configuration =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            SetField(configuration, "windowId", windowId);
            SetField(
                configuration,
                "source",
                UIWindowConfiguration.PrefabSource.PrefabReference);
            SetField(configuration, "windowPrefab", prefab);
            SetField(configuration, "layer", layer);
            SetField(configuration, "isSceneBound", sceneBound);
            owned.Add(configuration);
            return configuration;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, fieldName);
            field.SetValue(target, value);
        }
    }
}
