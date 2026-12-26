using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using CycloneGames.UIFramework.Samples.StagePreview;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class StagePreviewControllerTests
    {
        private readonly List<UnityEngine.Object> ownedObjects =
            new List<UnityEngine.Object>();
        private readonly List<GameObject> ownedGameObjects =
            new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = ownedGameObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                if (ownedGameObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedGameObjects[index]);
                }
            }

            ownedGameObjects.Clear();
            for (int index = ownedObjects.Count - 1; index >= 0; index--)
            {
                if (ownedObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedObjects[index]);
                }
            }

            ownedObjects.Clear();
        }

        [Test]
        public async Task Controller_InitializesDemoAndReleasesOnShutdown()
        {
            RectTransform host = CreateHost();
            StagePreviewProfile profile =
                SampleTestPaths.LoadAsset<StagePreviewProfile>(
                    "Samples/StagePreview/Config/StagePreviewProfile.asset");
            StagePreviewResourceProvider resources = SampleTestPaths.LoadAsset<StagePreviewResourceProvider>(
                "Samples/StagePreview/Config/StagePreviewResources.asset");
            StagePreviewContentProvider content = SampleTestPaths.LoadAsset<StagePreviewContentProvider>(
                "Samples/StagePreview/Config/StagePreviewContent.asset");
            StagePreviewSampleController controller = CreateController(
                host,
                profile,
                resources,
                content);

            bool initialized = await controller.InitializeAsync(
                CancellationToken.None);
            Assert.IsTrue(initialized);
            Assert.IsTrue(controller.IsReady);
            Assert.IsNotNull(controller.Surface);
            Assert.IsNotNull(controller.ContentSession);
            Assert.AreEqual(
                UIPresentationSurfaceStatus.Active,
                controller.Surface.Status);
            Assert.IsTrue(controller.ContentSession.IsMounted);
            Assert.AreEqual(2, host.childCount);
            Camera camera = host.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(camera);
            Assert.IsNotNull(camera.targetTexture);
            RawImage image = host.GetComponentInChildren<RawImage>(true);
            Assert.IsNotNull(image);
            Assert.AreSame(camera.targetTexture, image.texture);
            Renderer[] renderers =
                host.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0));
            for (int index = 0; index < renderers.Length; index++)
            {
                Assert.AreSame(
                    resources.StageMaterial,
                    renderers[index].sharedMaterial);
            }

            GameObject visual = controller.ContentSession.Root;
            Quaternion before = visual.transform.localRotation;
            Assert.IsTrue(controller.RotateVisual(30f));
            Assert.AreNotEqual(before, visual.transform.localRotation);
            Assert.IsTrue(controller.SetSpinSpeed(90f));
            Assert.IsTrue(controller.DispatchPointerClick());
            IUIPresentationDiagnosticsSurface diagnosticsSurface =
                controller.Surface as IUIPresentationDiagnosticsSurface;
            Assert.IsNotNull(diagnosticsSurface);
            UIPresentationSurfaceDiagnostics diagnostics =
                diagnosticsSurface.GetDiagnostics();
            Assert.AreEqual(1, diagnostics.ClickCount);
            Assert.AreEqual(1, diagnostics.VisualCount);
            int refreshBefore = diagnostics.RefreshCount;
            controller.AdvancePreview(0.25f);
            Assert.That(
                diagnosticsSurface.GetDiagnostics().RefreshCount,
                Is.GreaterThan(refreshBefore));
            controller.SetPaused(true);
            Assert.IsFalse(camera.enabled);
            controller.SetPaused(false);
            controller.SetHostVisible(false);
            Assert.IsFalse(camera.enabled);
            controller.SetHostVisible(true);
            Assert.IsTrue(camera.enabled);

            controller.Shutdown();
            Assert.IsFalse(controller.IsReady);
            Assert.AreEqual(0, host.childCount);
            Assert.IsTrue(visual == null);
            controller.Shutdown();

            RectTransform invalidHost = CreateHost();
            StagePreviewResourceProvider emptyResources =
                ScriptableObject.CreateInstance<StagePreviewResourceProvider>();
            ownedObjects.Add(emptyResources);
            StagePreviewSampleController invalidController =
                CreateController(
                    invalidHost,
                    profile,
                    emptyResources,
                    content);
            bool invalidResult = await invalidController.InitializeAsync(
                CancellationToken.None);
            Assert.IsFalse(invalidResult);
            Assert.IsFalse(invalidController.IsReady);
            Assert.AreEqual(0, invalidHost.childCount);
            Assert.IsNull(invalidController.Surface);
            invalidController.Shutdown();
        }

        private RectTransform CreateHost()
        {
            var host = new GameObject(
                "SampleStageTestHost",
                typeof(RectTransform),
                typeof(Canvas));
            host.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            host.GetComponent<RectTransform>().sizeDelta =
                new Vector2(512f, 512f);
            ownedGameObjects.Add(host);
            return host.GetComponent<RectTransform>();
        }

        private StagePreviewSampleController CreateController(
            RectTransform host,
            StagePreviewProfile profile,
            StagePreviewResourceProvider resources,
            StagePreviewContentProvider content)
        {
            var controllerObject = new GameObject("SampleStageController");
            var controller =
                controllerObject.AddComponent<StagePreviewSampleController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("hostRoot").objectReferenceValue = host;
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.FindProperty("resources").objectReferenceValue =
                resources;
            serialized.FindProperty("content").objectReferenceValue = content;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ownedGameObjects.Add(controllerObject);
            return controller;
        }
    }
}
