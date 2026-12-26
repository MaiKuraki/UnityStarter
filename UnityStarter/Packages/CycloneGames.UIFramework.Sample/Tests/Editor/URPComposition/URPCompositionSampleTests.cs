using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using CycloneGames.UIFramework.Samples.URPComposition;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor.URPComposition
{
    [TestFixture]
    public sealed class URPCompositionSampleTests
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
        public async Task CompositionSample_ActivatesRotatesAndReleases()
        {
            string packageRoot = ResolvePackageRoot();
            UIPresentationProfile profile =
                AssetDatabase.LoadAssetAtPath<UIPresentationProfile>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCompositionSampleProfile.asset");
            URPCompositionResources resources =
                AssetDatabase.LoadAssetAtPath<URPCompositionResources>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCompositionSampleResources.asset");
            GameObject visualPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    packageRoot
                    + "/Samples/StagePreview/Prefabs/StagePreviewVisual.prefab");
            Assert.IsNotNull(profile);
            Assert.IsNotNull(resources);
            Assert.IsNotNull(visualPrefab);
            Assert.IsTrue(profile.Validate().Succeeded);
            Assert.IsTrue(resources.IsAvailable);

            var host = new GameObject(
                "SampleURPHost",
                typeof(RectTransform),
                typeof(Canvas));
            host.GetComponent<Canvas>().renderMode =
                RenderMode.ScreenSpaceOverlay;
            host.GetComponent<RectTransform>().sizeDelta =
                new Vector2(512f, 288f);
            ownedObjects.Add(host);
            var controllerObject = new GameObject("SampleURPController");
            ownedObjects.Add(controllerObject);
            URPCompositionSampleController controller =
                controllerObject.AddComponent<URPCompositionSampleController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("hostRoot").objectReferenceValue =
                host.GetComponent<RectTransform>();
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.FindProperty("resources").objectReferenceValue =
                resources;
            serialized.FindProperty("visualPrefab").objectReferenceValue =
                visualPrefab;
            serialized.FindProperty("viewportWidth").intValue = 256;
            serialized.FindProperty("viewportHeight").intValue = 144;
            serialized.FindProperty("viewportDepth").intValue = 24;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bool initialized = await controller.InitializeAsync(
                CancellationToken.None);
            Assert.IsTrue(initialized);
            Assert.IsTrue(controller.IsActive);
            Assert.IsNotNull(controller.Surface);
            Assert.AreEqual(
                UIPresentationSurfaceStatus.Active,
                controller.Surface.Status);
            Assert.IsTrue(controller.Surface.Capabilities.Contains(
                UIPresentationCapabilityKeys.FullScreenComposition));
            Assert.IsTrue(controller.Surface.Capabilities.Contains(
                UIPresentationCapabilityKeys.SharedPostProcessing));
            Assert.IsTrue(controller.Surface.Capabilities.Contains(
                UIPresentationCapabilityKeys.ScopedStyling));
            Assert.IsNotNull(controller.Host);
            Assert.AreEqual(1, controller.Host.ActiveHandleCount);
            Assert.AreEqual(1, host.transform.childCount);
            RawImage image = host.GetComponentInChildren<RawImage>(true);
            Assert.IsNotNull(image);
            Assert.IsNotNull(image.texture);
            Assert.IsInstanceOf<RenderTexture>(image.texture);
            Assert.IsInstanceOf<Material>(image.material);
            Assert.IsNotNull(controller.VisualInstance);
            Renderer[] renderers =
                controller.VisualInstance.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0));
            Quaternion before =
                controller.VisualInstance.transform.localRotation;
            Assert.IsTrue(controller.RotateVisual(30f));
            Assert.AreNotEqual(
                before,
                controller.VisualInstance.transform.localRotation);

            IUIPresentationPointerSurface pointerSurface =
                controller.Surface as IUIPresentationPointerSurface;
            Assert.IsNotNull(pointerSurface);
            var click = new UIPresentationPointerEvent(
                0,
                UIPresentationPointerKeys.PhaseClick,
                UIPresentationPointerKeys.ButtonPrimary,
                new UIPresentationTargetToken(11UL),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                0f,
                false);
            Assert.IsTrue(pointerSurface.HandlePointerEvent(in click));
            IUIPresentationDiagnosticsSurface diagnosticsSurface =
                controller.Surface as IUIPresentationDiagnosticsSurface;
            Assert.IsNotNull(diagnosticsSurface);
            Assert.AreEqual(
                1,
                diagnosticsSurface.GetDiagnostics().ClickCount);

            controller.SetHostVisible(false);
            Assert.IsFalse(image.gameObject.activeSelf);
            controller.SetHostVisible(true);
            Assert.IsTrue(image.gameObject.activeSelf);
            controller.SetPaused(true);
            controller.SetPaused(false);

            GameObject visual = controller.VisualInstance;
            controller.Shutdown();
            Assert.IsFalse(controller.IsActive);
            Assert.IsNull(controller.Surface);
            Assert.IsTrue(visual == null);
            Assert.AreEqual(0, host.transform.childCount);
            Assert.IsNull(controller.Host);
            controller.Shutdown();
        }

        [Test]
        public async Task CompositionSample_FailsClosedWhenResourcesUnavailable()
        {
            string packageRoot = ResolvePackageRoot();
            UIPresentationProfile profile =
                AssetDatabase.LoadAssetAtPath<UIPresentationProfile>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCompositionSampleProfile.asset");
            GameObject visualPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    packageRoot
                    + "/Samples/StagePreview/Prefabs/StagePreviewVisual.prefab");
            URPCompositionResources emptyResources =
                ScriptableObject.CreateInstance<
                    URPCompositionResources>();
            ownedObjects.Add(emptyResources);
            Assert.IsFalse(emptyResources.IsAvailable);

            var host = new GameObject(
                "SampleURPHost",
                typeof(RectTransform),
                typeof(Canvas));
            host.GetComponent<Canvas>().renderMode =
                RenderMode.ScreenSpaceOverlay;
            host.GetComponent<RectTransform>().sizeDelta =
                new Vector2(512f, 288f);
            ownedObjects.Add(host);
            var controllerObject = new GameObject("SampleURPController");
            ownedObjects.Add(controllerObject);
            URPCompositionSampleController controller =
                controllerObject.AddComponent<URPCompositionSampleController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("hostRoot").objectReferenceValue =
                host.GetComponent<RectTransform>();
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.FindProperty("resources").objectReferenceValue =
                emptyResources;
            serialized.FindProperty("visualPrefab").objectReferenceValue =
                visualPrefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bool initialized = await controller.InitializeAsync(
                CancellationToken.None);
            Assert.IsFalse(initialized);
            Assert.IsFalse(controller.IsActive);
            Assert.IsNull(controller.Surface);
            Assert.IsNull(controller.Host);
            Assert.IsNull(controller.VisualInstance);
            Assert.AreEqual(0, host.transform.childCount);
            controller.Shutdown();
        }

        private static string ResolvePackageRoot()
        {
            PackageInfo info = PackageInfo.FindForAssetPath(
                SamplePackagePath);
            Assert.IsNotNull(info);
            return "Packages/com.cyclone-games.ui-framework.sample";
        }
    }
}
