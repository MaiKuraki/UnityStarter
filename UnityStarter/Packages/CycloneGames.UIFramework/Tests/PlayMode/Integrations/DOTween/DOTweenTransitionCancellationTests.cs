#if CYCLONEGAMES_HAS_DOTWEEN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using CycloneGames.UIFramework.Runtime;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CycloneGames.UIFramework.Tests.PlayMode
{
    public sealed class DOTweenTransitionCancellationTests
    {
        private GameObject windowObject;

        [SetUp]
        public void SetUp()
        {
            windowObject = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (windowObject != null)
            {
                UnityEngine.Object.Destroy(windowObject);
                windowObject = null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CancelCloseMidway_DoesNotForceAlphaToZero()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(0.4f));
            UIWindow window = CreateWindow();
            var group = window.GetComponent<CanvasGroup>();

            group.alpha = 1f;
            yield return driver.PlayOpenAsync(window, CancellationToken.None).ToCoroutine();

            Assert.That(group.alpha, Is.EqualTo(1f).Within(0.01f), "Open should reach alpha 1.");

            using var cts = new CancellationTokenSource();
            UniTask closeTask = driver.PlayCloseAsync(window, cts.Token);

            yield return new WaitForSecondsRealtime(0.2f);
            float alphaAtCancel = group.alpha;
            cts.Cancel();

            Exception captured = null;
            yield return closeTask.ToCoroutine(exception => captured = exception);

            Debug.Log(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[anim-cancel-dotween] alphaAtCancel={0:F3} alphaAfterCancel={1:F3} exception={2}",
                alphaAtCancel,
                group.alpha,
                captured == null ? "none" : captured.GetType().Name));

            Assert.That(alphaAtCancel, Is.LessThan(1f).And.GreaterThan(0f),
                "Test requires the close to be interrupted midway.");
            Assert.That(group.alpha, Is.EqualTo(alphaAtCancel).Within(0.05f),
                "A cancelled close must not overwrite the current alpha with a terminal value.");
        }

        [UnityTest]
        public IEnumerator CancelOpenMidway_DoesNotForceAlphaToOne()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(0.4f));
            UIWindow window = CreateWindow();
            var group = window.GetComponent<CanvasGroup>();
            group.alpha = 0f;

            using var cts = new CancellationTokenSource();
            UniTask openTask = driver.PlayOpenAsync(window, cts.Token);

            yield return new WaitForSecondsRealtime(0.2f);
            float alphaAtCancel = group.alpha;
            cts.Cancel();

            Exception captured = null;
            yield return openTask.ToCoroutine(exception => captured = exception);

            Debug.Log(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[anim-cancel-dotween] open alphaAtCancel={0:F3} alphaAfterCancel={1:F3} exception={2}",
                alphaAtCancel,
                group.alpha,
                captured == null ? "none" : captured.GetType().Name));

            Assert.That(group.alpha, Is.EqualTo(alphaAtCancel).Within(0.05f),
                "A cancelled open must not force alpha to 1.");
        }

        [UnityTest]
        public IEnumerator ReopenAfterCancelledClose_ReachesFullAlpha()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(0.2f));
            UIWindow window = CreateWindow();
            var group = window.GetComponent<CanvasGroup>();

            yield return driver.PlayOpenAsync(window, CancellationToken.None).ToCoroutine();

            using (var cts = new CancellationTokenSource())
            {
                UniTask closeTask = driver.PlayCloseAsync(window, cts.Token);
                yield return new WaitForSecondsRealtime(0.08f);
                cts.Cancel();
                yield return closeTask.ToCoroutine(_ => { });
            }

            yield return driver.PlayOpenAsync(window, CancellationToken.None).ToCoroutine();

            Assert.That(group.alpha, Is.EqualTo(1f).Within(0.01f),
                "Reopening after a cancelled close must still reach full alpha.");
            Assert.IsTrue(group.interactable, "Interactable must be restored after open.");
            Assert.IsTrue(group.blocksRaycasts, "Raycast blocking must be restored after open.");
        }

        [UnityTest]
        public IEnumerator PreCancelledToken_LeavesWindowUntouched()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(0.2f));
            UIWindow window = CreateWindow();
            var group = window.GetComponent<CanvasGroup>();
            group.alpha = 0.37f;

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Exception captured = null;
            yield return driver.PlayCloseAsync(window, cts.Token).ToCoroutine(exception => captured = exception);

            Assert.That(captured, Is.InstanceOf<OperationCanceledException>());
            Assert.That(group.alpha, Is.EqualTo(0.37f).Within(0.001f),
                "A pre-cancelled close must not modify alpha.");
        }

        [UnityTest]
        public IEnumerator DestroyDuringOpenWithoutCancelToken_CompletesOrThrowsWithoutHanging()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(30f));
            UIWindow window = CreateWindow();

            UniTask openTask = driver.PlayOpenAsync(window, CancellationToken.None);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            UnityEngine.Object.Destroy(window.gameObject);
            windowObject = null;

            bool settled = false;
            Exception captured = null;
            ObserveAsync(openTask, exception =>
            {
                captured = exception;
                settled = true;
            }).Forget();

            for (int frame = 0; frame < 90 && !settled; frame++)
            {
                yield return null;
            }

            Assert.IsTrue(settled,
                "Even without external ct cancellation, KillOnDestroy must settle ToUniTask await via " +
                "onKill (normal resume or MissingReferenceException on final state write), never hang.");
            if (captured != null)
            {
                Assert.That(
                    captured,
                    Is.InstanceOf<MissingReferenceException>().Or.InstanceOf<OperationCanceledException>());
            }
        }

        [UnityTest]
        public IEnumerator DestroyDuringOpenWithCancelToken_ConvergesCleanlyWithinBoundedFrames()
        {
            var driver = new DOTweenTransitionDriver(new FadeConfig(30f));
            UIWindow window = CreateWindow();

            using var cts = new CancellationTokenSource();
            UniTask closeTask = driver.PlayCloseAsync(window, cts.Token);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            UnityEngine.Object.Destroy(window.gameObject);
            windowObject = null;
            cts.Cancel();

            bool settled = false;
            Exception captured = null;
            ObserveAsync(closeTask, exception =>
            {
                captured = exception;
                settled = true;
            }).Forget();

            for (int frame = 0; frame < 90 && !settled; frame++)
            {
                yield return null;
            }

            Assert.IsTrue(settled, "PlayCloseAsync must settle within bounded frames after Destroy and Cancel.");
            if (captured != null)
            {
                Assert.That(captured, Is.InstanceOf<OperationCanceledException>());
            }
        }

        [UnityTest]
        public IEnumerator ServiceOpenWithDotweenDriver_ExternalDestroyConvergesWithinBoundedFrames()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var owned = new List<UnityEngine.Object>(8);
                UIService service = null;
                try
                {
                    UIRoot root = CreateServiceRoot(owned, out UILayerConfiguration layerConfiguration);
                    UIWindowConfiguration configuration = CreateServiceConfiguration(
                        "DotweenDestroyOpen",
                        layerConfiguration,
                        owned);
                    var driver = new DOTweenTransitionDriver(new FadeConfig(30f));
                    service = new UIService(
                        root,
                        options: new UIServiceOptions { DefaultTransitionDriver = driver });

                    UniTask<UIWindow> openTask = service.OpenAsync(configuration);
                    UIWindow live = null;
                    for (int frame = 0; frame < 30 && live == null; frame++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        UIWindow[] all = root.GetComponentsInChildren<UIWindow>(true);
                        if (all.Length == 1 && all[0].State == UIWindowState.Opening)
                        {
                            live = all[0];
                        }
                    }

                    Assert.IsNotNull(live, "Window must be instantiated and inside Opening transition.");
                    UnityEngine.Object.Destroy(live.gameObject);

                    for (int frame = 0; frame < 60 && openTask.Status == UniTaskStatus.Pending; frame++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    Assert.AreNotEqual(UniTaskStatus.Pending, openTask.Status,
                        "OpenAsync must not hang when a DOTween-transitioning window is destroyed externally.");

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
                    Assert.IsTrue(live.IsVisibilityRequested,
                        "External destroy must not rewrite the default SetVisible intent.");
                    Assert.AreEqual(0, service.ActiveWindowCount);
                    Assert.IsFalse(service.TryGetWindow("DotweenDestroyOpen", out _));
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

        private static async UniTask ObserveAsync(UniTask task, Action<Exception> onSettled)
        {
            try
            {
                await task;
                onSettled(null);
            }
            catch (Exception exception)
            {
                onSettled(exception);
            }
        }

        private static UIRoot CreateServiceRoot(List<UnityEngine.Object> owned, out UILayerConfiguration layerConfiguration)
        {
            var rootObject = new GameObject("DotweenUIRoot", typeof(RectTransform), typeof(Canvas));
            rootObject.SetActive(false);
            owned.Add(rootObject);
            UIRoot root = rootObject.AddComponent<UIRoot>();

            var layerObject = new GameObject("DotweenUILayer", typeof(RectTransform), typeof(Canvas));
            layerObject.transform.SetParent(rootObject.transform, false);
            UILayer layer = layerObject.AddComponent<UILayer>();
            layerConfiguration = ScriptableObject.CreateInstance<UILayerConfiguration>();
            SetPrivateField(layerConfiguration, "layerID", "Main");
            SetPrivateField(layerConfiguration, "displayName", "Main");
            SetPrivateField(layer, "configuration", layerConfiguration);
            owned.Add(layerConfiguration);

            SetPrivateField(root, "rootCanvas", rootObject.GetComponent<Canvas>());
            SetPrivateField(root, "layerList", new List<UILayer> { layer });
            rootObject.SetActive(true);
            return root;
        }

        private static UIWindowConfiguration CreateServiceConfiguration(
            string windowId,
            UILayerConfiguration layer,
            List<UnityEngine.Object> owned)
        {
            var prefabObject = new GameObject(windowId + "_Prefab", typeof(RectTransform), typeof(CanvasGroup));
            UIWindow prefab = prefabObject.AddComponent<UIWindow>();
            owned.Add(prefabObject);

            UIWindowConfiguration configuration = ScriptableObject.CreateInstance<UIWindowConfiguration>();
            SetPrivateField(configuration, "windowId", windowId);
            SetPrivateField(configuration, "source", UIWindowConfiguration.PrefabSource.PrefabReference);
            SetPrivateField(configuration, "windowPrefab", prefab);
            SetPrivateField(configuration, "layer", layer);
            owned.Add(configuration);
            return configuration;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, fieldName);
            field.SetValue(target, value);
        }

        private UIWindow CreateWindow()
        {
            windowObject = new GameObject(
                "DotweenCancelWindow",
                typeof(RectTransform),
                typeof(CanvasGroup));
            return windowObject.AddComponent<UIWindow>();
        }
    }
}
#endif
