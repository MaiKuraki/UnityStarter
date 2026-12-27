#if CYCLONEGAMES_HAS_PRIMETWEEN
using System.Collections;
using System.Threading;
using CycloneGames.UIFramework.Runtime;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CycloneGames.UIFramework.Tests.PlayMode
{
    public sealed class PrimeTweenTimeScaleBehaviorTests
    {
        private const float TimeoutSeconds = 3f;

        private float originalTimeScale;
        private GameObject windowObject;

        [SetUp]
        public void SetUp()
        {
            originalTimeScale = Time.timeScale;
            windowObject = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = originalTimeScale;
            if (windowObject != null)
            {
                Object.Destroy(windowObject);
                windowObject = null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Open_WhileTimeScaleIsZero_CompletesToVisibleState()
        {
            Time.timeScale = 0f;
            float startTime = Time.time;
            UIWindow window = CreateWindow();
            CanvasGroup group = window.CanvasGroup;
            group.alpha = 0f;
            var driver = new PrimeTweenTransitionDriver(new FadeConfig(0.2f));

            UniTask task = driver.PlayOpenAsync(window, CancellationToken.None);
            yield return CompleteTask(task, "Open while timeScale is 0");

            Assert.AreEqual(1f, group.alpha, 0.001f);
            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
            Assert.AreEqual(startTime, Time.time, "Time.time must not advance while timeScale is 0.");
        }

        [UnityTest]
        public IEnumerator Close_WhileTimeScaleIsZero_CompletesToZeroAlpha()
        {
            Time.timeScale = 0f;
            UIWindow window = CreateWindow();
            CanvasGroup group = window.CanvasGroup;
            group.alpha = 1f;
            var driver = new PrimeTweenTransitionDriver(new FadeConfig(0.2f));

            UniTask task = driver.PlayCloseAsync(window, CancellationToken.None);
            yield return CompleteTask(task, "Close while timeScale is 0");

            Assert.AreEqual(0f, group.alpha, 0.001f);
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts);
        }

        [UnityTest]
        public IEnumerator CompositeOpen_WhileTimeScaleIsZero_RestoresScaleAndPosition()
        {
            Time.timeScale = 0f;
            UIWindow window = CreateWindow();
            Vector3 initialScale = window.transform.localScale;
            Vector2 initialPosition = ((RectTransform)window.transform).anchoredPosition;
            var config = new CompositeConfig(true, new ScaleConfig(0.8f, 0.2f), null, 0.2f);
            var driver = new PrimeTweenTransitionDriver(config);

            UniTask task = driver.PlayOpenAsync(window, CancellationToken.None);
            yield return CompleteTask(task, "Composite open while timeScale is 0");

            Assert.AreEqual(1f, window.CanvasGroup.alpha, 0.001f);
            Assert.Less(Vector3.Distance(initialScale, window.transform.localScale), 0.001f);
            Assert.Less(Vector2.Distance(initialPosition, ((RectTransform)window.transform).anchoredPosition), 0.001f);
        }

        private UIWindow CreateWindow()
        {
            windowObject = new GameObject(
                "MotionTimeScaleWindow",
                typeof(RectTransform),
                typeof(CanvasGroup));
            return windowObject.AddComponent<UIWindow>();
        }

        private static IEnumerator CompleteTask(UniTask task, string operation)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            if (task.Status == UniTaskStatus.Pending)
            {
                Assert.Fail(operation + " timed out.");
            }

            task.GetAwaiter().GetResult();
        }
    }
}
#endif
