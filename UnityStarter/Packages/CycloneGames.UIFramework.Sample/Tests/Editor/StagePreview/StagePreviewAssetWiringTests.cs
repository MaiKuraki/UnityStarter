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
    public sealed class StagePreviewAssetWiringTests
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
        public void DemoSceneAndAssets_AreWiredWithoutMissingReferences()
        {
            string packageRoot = SampleTestPaths.ResolvePackageRoot();
            StagePreviewProfile profile =
                SampleTestPaths.LoadAsset<StagePreviewProfile>(
                    "Samples/StagePreview/Config/StagePreviewProfile.asset");
            StagePreviewConfig config =
                SampleTestPaths.LoadAsset<StagePreviewConfig>(
                    "Samples/StagePreview/Config/StagePreviewConfig.asset");
            StagePreviewResourceProvider resources =
                SampleTestPaths.LoadAsset<StagePreviewResourceProvider>(
                    "Samples/StagePreview/Config/StagePreviewResources.asset");
            StagePreviewContentProvider content =
                SampleTestPaths.LoadAsset<StagePreviewContentProvider>(
                    "Samples/StagePreview/Config/StagePreviewContent.asset");
            Shader shader = SampleTestPaths.LoadAsset<Shader>(
                "Samples/StagePreview/Materials/StagePreviewUnlit.shader");
            Material material = SampleTestPaths.LoadAsset<Material>(
                "Samples/StagePreview/Materials/StagePreviewMaterial.mat");
            GameObject prefab = SampleTestPaths.LoadAsset<GameObject>(
                "Samples/StagePreview/Prefabs/StagePreviewVisual.prefab");

            Assert.IsTrue(profile.Validate().Succeeded);
            Assert.AreEqual(
                "sample.ui.profile.stage-preview",
                profile.ProfileId);
            Assert.AreEqual(
                "cyclone-games.ui.sample.backend.stage-preview",
                profile.BackendKey);
            Assert.AreEqual(0, profile.OptInCapabilityKeys.Length);
            CollectionAssert.Contains(
                profile.RequiredCapabilityKeys,
                "cyclone-games.ui.sample.capability.stage-preview");
            CollectionAssert.Contains(
                profile.RequiredCapabilityKeys,
                "cyclone-games.ui.sample.capability.spin-control");
            Assert.AreSame(config, profile.BackendConfig);
            Assert.AreEqual("sample-stage", config.ResourceBindingId);
            Assert.AreEqual(35f, config.FieldOfView, 0.001f);
            Assert.AreEqual(
                "CycloneGames/UIFramework/Samples/StagePreviewUnlit",
                shader.name);
            Assert.AreSame(shader, material.shader);
            Assert.IsTrue(resources.IsAvailable);
            Assert.AreEqual("sample-stage", resources.BindingId);
            Assert.AreSame(material, resources.StageMaterial);
            Assert.IsTrue(content.IsAvailable);
            Assert.AreSame(prefab, content.StageVisualPrefab);
            Renderer[] prefabRenderers =
                prefab.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(2, prefabRenderers.Length);
            for (int index = 0; index < prefabRenderers.Length; index++)
            {
                Assert.AreSame(
                    material,
                    prefabRenderers[index].sharedMaterial);
            }

            UIPresentationProfile urpProfile =
                SampleTestPaths.LoadAsset<UIPresentationProfile>(
                    "Samples/UniversalRenderPipelineComposition/Config/URPCompositionSampleProfile.asset");
            Assert.IsTrue(urpProfile.Validate().Succeeded);
            Assert.AreEqual(
                "cyclone-games.ui.presentation.backend.fullscreen-composition",
                urpProfile.BackendKey);
            CollectionAssert.Contains(
                urpProfile.RequiredCapabilityKeys,
                "cyclone-games.ui.presentation.capability.fullscreen-composition");
            CollectionAssert.Contains(
                urpProfile.OptInCapabilityKeys,
                "cyclone-games.ui.presentation.capability.shared-post-processing");
            CollectionAssert.Contains(
                urpProfile.OptInCapabilityKeys,
                "cyclone-games.ui.presentation.capability.scoped-styling");
            UIPresentationCompositionConfig urpConfigBase =
                urpProfile.BackendConfig as UIPresentationCompositionConfig;
            Assert.IsNotNull(urpConfigBase);
            Assert.IsTrue(urpConfigBase.Validate().Succeeded);
            Assert.AreEqual(string.Empty, urpConfigBase.ResourceBindingId);
            UIPresentationParameterSet urpParameters =
                urpConfigBase.CollectParameters();
            UIPresentationKey outputFormatKey = UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.output-format");
            Assert.IsTrue(urpParameters.TryGetInt64(
                outputFormatKey,
                out long outputFormat));
            Assert.AreEqual(1L, outputFormat);

            UnityEngine.Object urpResourcesObject =
                AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                    packageRoot
                    + "/Samples/UniversalRenderPipelineComposition/Config/URPCompositionSampleResources.asset");
            Assert.IsNotNull(urpResourcesObject);
            var urpResources =
                urpResourcesObject as IUIPresentationResourceProvider;
            Assert.IsNotNull(urpResources);
            Assert.IsTrue(urpResources.IsAvailable);
            var stylizeRequest = new UIPresentationResourceRequest(
                string.Empty,
                UIPresentationKey.Create(
                    "cyclone-games.ui.presentation.resource.stylize-material"));
            UIPresentationResourceLeaseResult stylize =
                urpResources.Resolve(in stylizeRequest);
            Assert.IsTrue(stylize.Succeeded);
            Assert.IsInstanceOf<Material>(stylize.Lease.Resource);
            stylize.Lease.Release();

            Scene scene = EditorSceneManager.OpenScene(
                packageRoot
                + "/Samples/StagePreview/Scenes/StagePreviewSample.unity",
                OpenSceneMode.Additive);
            try
            {
                StagePreviewSampleController controller =
                    SampleTestPaths.FindSceneComponent<StagePreviewSampleController>(scene);
                Assert.IsNotNull(controller);
                SampleTestPaths.AssertNoMissingScripts(controller.gameObject);
                SerializedObject serialized =
                    new SerializedObject(controller);
                RectTransform host =
                    serialized.FindProperty("hostRoot").objectReferenceValue
                    as RectTransform;
                Assert.IsNotNull(host);
                Canvas canvas = host.GetComponent<Canvas>();
                Assert.IsNotNull(canvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
                Assert.AreSame(
                    profile,
                    serialized.FindProperty("profile")
                        .objectReferenceValue as StagePreviewProfile);
                Assert.AreSame(
                    resources,
                    serialized.FindProperty("resources")
                        .objectReferenceValue as StagePreviewResourceProvider);
                Assert.AreSame(
                    content,
                    serialized.FindProperty("content")
                        .objectReferenceValue as StagePreviewContentProvider);
                SampleTestPaths.AssertNoMissingScripts(host.gameObject);
            }
            finally
            {
                if (scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            Scene urpScene = EditorSceneManager.OpenScene(
                packageRoot
                + "/Samples/UniversalRenderPipelineComposition/Scenes/URPCompositionSample.unity",
                OpenSceneMode.Additive);
            try
            {
                MonoBehaviour urpController =
                    SampleTestPaths.FindSceneComponentByTypeName(
                        urpScene,
                        "CycloneGames.UIFramework.Samples.URPComposition.URPCompositionSampleController");
                Assert.IsNotNull(urpController);
                SampleTestPaths.AssertNoMissingScripts(urpController.gameObject);
                SerializedObject serialized =
                    new SerializedObject(urpController);
                Assert.IsNotNull(
                    serialized.FindProperty("hostRoot")
                        .objectReferenceValue as RectTransform);
                Assert.AreSame(
                    urpProfile,
                    serialized.FindProperty("profile")
                        .objectReferenceValue as UIPresentationProfile);
                Assert.IsNotNull(
                    serialized.FindProperty("resources")
                        .objectReferenceValue);
                Assert.AreSame(
                    prefab,
                    serialized.FindProperty("visualPrefab")
                        .objectReferenceValue as GameObject);
            }
            finally
            {
                if (urpScene.IsValid())
                {
                    EditorSceneManager.CloseScene(urpScene, true);
                }
            }
        }
    }
}
