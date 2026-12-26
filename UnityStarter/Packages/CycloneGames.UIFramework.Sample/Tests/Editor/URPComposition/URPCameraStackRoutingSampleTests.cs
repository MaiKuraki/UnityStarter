using System;
using System.Collections.Generic;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace CycloneGames.UIFramework.Tests.Editor.URPComposition
{
    public sealed class URPCameraStackRoutingSampleTests
    {
        private const string SamplePackagePath =
            "Packages/com.cyclone-games.ui-framework.sample/package.json";

        private readonly List<UnityEngine.Object> ownedObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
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
        public void CameraStackSample_OptsInValidatesAndRoutesThroughBaseCamera()
        {
            string packageRoot = ResolvePackageRoot();
            UIPresentationProfile profile =
                AssetDatabase.LoadAssetAtPath<UIPresentationProfile>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCameraStackRoutingSampleProfile.asset");
            URPCameraStackRoutingConfig config =
                AssetDatabase.LoadAssetAtPath<URPCameraStackRoutingConfig>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCameraStackRoutingSampleConfig.asset");
            Assert.IsNotNull(profile);
            Assert.IsNotNull(config);
            Assert.IsTrue(profile.Validate().Succeeded);
            Assert.IsTrue(config.Validate().Succeeded);
            Assert.AreEqual(
                "cyclone-games.ui.presentation.backend.urp-camera-stack-routing",
                profile.BackendKey);
            Assert.IsTrue(profile.TryGetCapabilitySets(
                out UIPresentationKeySet required,
                out UIPresentationKeySet optIn));
            Assert.IsTrue(required.Contains(
                UIPresentationCapabilityKeys.ViewportIsolation));
            Assert.IsFalse(required.Contains(
                UIPresentationCapabilityKeys.CameraStackRouting));
            Assert.IsTrue(optIn.Contains(
                UIPresentationCapabilityKeys.CameraStackRouting));

            var baseCameraObject = new GameObject("SampleBaseCamera");
            ownedObjects.Add(baseCameraObject);
            var baseCamera = baseCameraObject.AddComponent<Camera>();
            var baseData = baseCameraObject.AddComponent<
                UniversalAdditionalCameraData>();
            baseData.renderType = CameraRenderType.Base;

            var hostObject = new GameObject("SampleRoutingHost", typeof(RectTransform));
            ownedObjects.Add(hostObject);
            var router = new URPCameraStackRouter(baseCamera, 1);
            var registry = new UIPresentationBackendRegistry();
            var backend = new URPCameraStackRoutingBackend(router);
            Assert.IsTrue(registry.Register(backend).Succeeded);
            var sink = new SampleRoutingFailureSink();
            var factory = new UIPresentationSurfaceFactory(registry, sink);
            var spec = new UIPresentationSurfaceSpec(
                "SampleCameraStackWindow",
                profile,
                "sample.ui.urp.camera-stack",
                (RectTransform)hostObject.transform,
                new UIPresentationViewportSize(1280, 720, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Empty);
            UIPresentationSurfaceResult created = factory.CreateSurface(in spec);
            Assert.IsTrue(created.Succeeded, created.Failure.Detail);
            var surface =
                (URPCameraStackRoutingSurface)created.Surface;
            Assert.AreEqual(UIPresentationSurfaceStatus.Inactive, surface.Status);
            Assert.IsTrue(factory.ActivateSurface(in spec, created.Surface).Succeeded);
            Assert.IsTrue(surface.IsRouted);
            Assert.IsNotNull(surface.OverlayCamera);
            Assert.IsNotNull(surface.RoutedCanvas);
            Assert.AreEqual(RenderMode.ScreenSpaceCamera, surface.RoutedCanvas.renderMode);
            Assert.AreSame(surface.OverlayCamera, surface.RoutedCanvas.worldCamera);
            Assert.IsTrue(baseData.cameraStack.Contains(surface.OverlayCamera));
            Assert.AreEqual(1, router.ActiveRouteCount);

            created.Surface.Dispose();
            Assert.AreEqual(0, router.ActiveRouteCount);
            Assert.IsFalse(baseData.cameraStack.Contains(surface.OverlayCamera));
            router.Dispose();
        }

        [Test]
        public void CameraStackSample_FailsClosedWhenBaseCameraIsInvalid()
        {
            string packageRoot = ResolvePackageRoot();
            UIPresentationProfile profile =
                AssetDatabase.LoadAssetAtPath<UIPresentationProfile>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCameraStackRoutingSampleProfile.asset");
            var hostObject = new GameObject("SampleRoutingHost", typeof(RectTransform));
            ownedObjects.Add(hostObject);
            var router = new URPCameraStackRouter(null, 1);
            var registry = new UIPresentationBackendRegistry();
            var backend = new URPCameraStackRoutingBackend(router);
            Assert.IsTrue(registry.Register(backend).Succeeded);
            var sink = new SampleRoutingFailureSink();
            var factory = new UIPresentationSurfaceFactory(registry, sink);
            var spec = new UIPresentationSurfaceSpec(
                "SampleCameraStackWindow",
                profile,
                "sample.ui.urp.camera-stack",
                (RectTransform)hostObject.transform,
                new UIPresentationViewportSize(1280, 720, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Empty);
            UIPresentationSurfaceResult result = factory.CreateSurface(in spec);
            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                result.Failure.ErrorKey);
            Assert.AreEqual(1, sink.Reports.Count);
            Assert.IsNull(result.Surface);
            router.Dispose();
        }

        private static string ResolvePackageRoot()
        {
            PackageInfo info = PackageInfo.FindForAssetPath(SamplePackagePath);
            Assert.IsNotNull(info);
            return "Packages/com.cyclone-games.ui-framework.sample";
        }

        private sealed class SampleRoutingFailureSink : IUIPresentationFailureSink
        {
            public readonly List<UIPresentationFailureReport> Reports =
                new List<UIPresentationFailureReport>();

            public void Report(in UIPresentationFailureReport report)
            {
                Reports.Add(report);
            }
        }
    }
}
