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
    public sealed class StagePreviewSurfaceTests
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
        public void Surface_ActivatesRefreshesRoutesPointersAndRollsBack()
        {
            RectTransform host = CreateHost();
            StagePreviewResourceProvider resources = SampleTestPaths.LoadAsset<StagePreviewResourceProvider>(
                "Samples/StagePreview/Config/StagePreviewResources.asset");
            StagePreviewConfig config = SampleTestPaths.LoadAsset<StagePreviewConfig>(
                "Samples/StagePreview/Config/StagePreviewConfig.asset");
            var backend = new StagePreviewBackend(resources);
            var request = new UIPresentationRequest(
                "sample.ui.profile.stage-preview",
                "sample.ui.slot",
                host,
                new UIPresentationViewportSize(256, 256, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.DirtyFrame,
                    1),
                UIPresentationKeySet.Empty);

            UIPresentationSurfaceResult created =
                backend.CreateSurface(in request, config);
            Assert.IsTrue(created.Succeeded);
            var surface = (StagePreviewSurface)created.Surface;
            Assert.AreEqual(UIPresentationSurfaceStatus.Inactive, surface.Status);
            Assert.AreEqual(0, host.childCount);

            Assert.IsTrue(surface.Activate().Succeeded);
            Assert.AreEqual(UIPresentationSurfaceStatus.Active, surface.Status);
            Assert.AreEqual(2, host.childCount);
            Camera camera = host.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(camera);
            Assert.IsNotNull(camera.targetTexture);
            Assert.IsTrue(camera.enabled);
            RawImage image = host.GetComponentInChildren<RawImage>(true);
            Assert.IsNotNull(image);
            Assert.AreSame(camera.targetTexture, image.texture);
            Assert.IsTrue(surface.Capabilities.Contains(
                StagePreviewKeys.StagePreviewCapability));
            Assert.IsTrue(surface.Capabilities.Contains(
                StagePreviewKeys.SpinControl));

            GameObject visual = CreateVisual(out Renderer visualRenderer);
            UIPresentationResult attached = surface.AttachVisual(
                visual,
                surface.VisualAnchor,
                UIPresentationVisualRoleKeys.Model);
            Assert.IsTrue(attached.Succeeded);
            Assert.AreEqual(1, surface.VisualCount);
            Assert.AreEqual(1, surface.VisualAttachCount);
            Assert.AreEqual(surface.VisualAnchor, visual.transform.parent);
            Assert.AreEqual(5, visual.layer);
            Assert.IsTrue(surface.AttachVisual(
                visual,
                surface.VisualAnchor,
                UIPresentationVisualRoleKeys.Model).Failure.ErrorKey
                == UIPresentationErrorKeys.InvalidState);
            Assert.AreSame(resources.StageMaterial, visualRenderer.sharedMaterial);

            Assert.AreEqual(0, surface.RefreshCount);
            surface.Advance(0.5f);
            Assert.AreEqual(0, surface.RefreshCount);
            surface.RequestRedraw();
            Assert.AreEqual(1, surface.RedrawRequestCount);
            Quaternion before = visual.transform.localRotation;
            Assert.IsTrue(surface.SetSpinSpeed(180f).Succeeded);
            Assert.AreEqual(180f, surface.SpinSpeedDegreesPerSecond, 0.001f);
            surface.Advance(0.25f);
            Assert.AreEqual(1, surface.RefreshCount);
            Assert.AreNotEqual(before, visual.transform.localRotation);
            Assert.IsFalse(surface.SetSpinSpeed(-1f).Succeeded);
            Assert.IsTrue(surface.RotateVisual(30f));
            Assert.IsFalse(surface.RotateVisual(0f));

            var listener = new RecordingPointerListener();
            surface.SetPointerListener(listener);
            var click = new UIPresentationPointerEvent(
                1,
                UIPresentationPointerKeys.PhaseClick,
                UIPresentationPointerKeys.ButtonPrimary,
                new UIPresentationTargetToken(7UL),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                0f,
                false);
            Assert.IsTrue(surface.HandlePointerEvent(in click));
            Assert.AreEqual(1, listener.Received);
            UIPresentationSurfaceDiagnostics diagnostics =
                surface.GetDiagnostics();
            Assert.AreEqual(1, diagnostics.ClickCount);
            Assert.AreEqual(7UL, diagnostics.LastTarget.Value);
            Assert.AreEqual(1, diagnostics.VisualCount);

            surface.SetPaused(true);
            Assert.IsFalse(camera.enabled);
            surface.RequestRedraw();
            surface.Advance(0.25f);
            Assert.AreEqual(1, surface.RefreshCount);
            surface.SetPaused(false);
            Assert.IsTrue(camera.enabled);
            surface.SetHostVisible(false);
            Assert.IsFalse(camera.enabled);
            Assert.IsFalse(image.gameObject.activeSelf);
            surface.SetHostVisible(true);
            Assert.IsTrue(camera.enabled);
            Assert.IsTrue(image.gameObject.activeSelf);

            surface.Release();
            Assert.AreEqual(UIPresentationSurfaceStatus.Inactive, surface.Status);
            Assert.AreEqual(0, host.childCount);
            Assert.AreNotEqual(null, visual);
            Assert.IsNull(surface.VisualAnchor);
            Assert.IsTrue(surface.Activate().Succeeded);
            Assert.AreEqual(UIPresentationSurfaceStatus.Active, surface.Status);
            surface.Dispose();
            Assert.AreEqual(UIPresentationSurfaceStatus.Disposed, surface.Status);
            Assert.AreEqual(0, host.childCount);
            Assert.AreEqual(
                UIPresentationErrorKeys.Disposed,
                surface.Activate().Failure.ErrorKey);
            UnityEngine.Object.DestroyImmediate(visual);

            RectTransform failingHost = CreateHost();
            var failingBackend = new StagePreviewBackend(
                new FailingResourceProvider());
            var failingRequest = new UIPresentationRequest(
                "sample.ui.profile.stage-preview",
                "sample.ui.slot",
                failingHost,
                new UIPresentationViewportSize(256, 256, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Empty);
            UIPresentationSurfaceResult failingSurface =
                failingBackend.CreateSurface(in failingRequest, config);
            Assert.IsTrue(failingSurface.Succeeded);
            UIPresentationResult failedActivation =
                failingSurface.Surface.Activate();
            Assert.IsFalse(failedActivation.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                failedActivation.Failure.ErrorKey);
            Assert.AreEqual(
                UIPresentationSurfaceStatus.Rejected,
                failingSurface.Surface.Status);
            Assert.AreEqual(0, failingHost.childCount);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidState,
                failingSurface.Surface.Activate().Failure.ErrorKey);
            failingSurface.Surface.Dispose();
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

        private GameObject CreateVisual(out Renderer renderer)
        {
            GameObject visual = GameObject.CreatePrimitive(
                PrimitiveType.Cube);
            visual.name = "SampleTestVisual";
            ownedGameObjects.Add(visual);
            renderer = visual.GetComponent<Renderer>();
            Assert.IsNotNull(renderer);
            return visual;
        }

        private sealed class RecordingPointerListener
            : IUIPresentationPointerListener
        {
            public int Received { get; private set; }

            public void OnPresentationPointerEvent(
                in UIPresentationPointerEvent pointerEvent)
            {
                Received++;
            }
        }

        private sealed class FailingResourceProvider
            : IUIPresentationResourceProvider
        {
            public bool IsAvailable => true;

            public UIPresentationResourceLeaseResult Resolve(
                in UIPresentationResourceRequest request)
            {
                return UIPresentationResourceLeaseResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        "Simulated resolution failure."));
            }
        }
    }
}
