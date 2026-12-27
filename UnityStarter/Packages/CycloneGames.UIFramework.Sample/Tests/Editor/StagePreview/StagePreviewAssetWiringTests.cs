using CycloneGames.UIFramework.Sample.Editor;
using System.Collections.Generic;
using CycloneGames.UIFramework.Samples.StagePreview;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class StagePreviewAssetWiringTests
    {
        [Test]
        public void StageConfigAndVisualAssets_AreValidAndWired()
        {
            UI3DStageConfig config = SampleTestPaths.LoadAsset<UI3DStageConfig>(
                "Samples/StagePreview/Config/StagePreviewStageConfig.asset");
            Assert.IsTrue(config.IsValid, "StagePreviewStageConfig.IsValid must be true.");
            var errors = new List<string>();
            Assert.IsTrue(config.Validate(errors), string.Join("\n", errors.ToArray()));
            Assert.AreEqual(0, errors.Count);
            Assert.AreEqual("sample.stage3d.preview", config.StageId);
            Assert.AreEqual(35f, config.FieldOfView, 0.001f);
            int antiAliasing = config.AntiAliasing;
            Assert.IsTrue(
                antiAliasing == 1 || antiAliasing == 2 || antiAliasing == 4 || antiAliasing == 8);
            Assert.Greater(config.TextureTiers.Length, 0);
            Assert.AreEqual(UI3DStageRefreshMode.DirtyFrame, config.RefreshMode);

            GameObject prefab = SampleTestPaths.LoadAsset<GameObject>(
                "Samples/StagePreview/Prefabs/StagePreviewVisual.prefab");
            Assert.AreSame(prefab, config.StageModelPrefab);

            string packageRoot = SampleTestPaths.ResolvePackageRoot();
            string configFolder = packageRoot + "/Samples/StagePreview/Config";
            string fullConfigFolder = System.IO.Path.Combine(SampleTestPaths.PhysicalRoot(), "Samples/StagePreview/Config");
            string[] configAssets = System.IO.Directory.GetFiles(
                fullConfigFolder,
                "*.asset",
                System.IO.SearchOption.TopDirectoryOnly);
            Assert.AreEqual(1, configAssets.Length, "StagePreview Config folder must contain one asset.");
            Assert.AreEqual("StagePreviewStageConfig.asset", System.IO.Path.GetFileName(configAssets[0]));
            Assert.IsTrue(System.IO.File.Exists(configAssets[0] + ".meta"), "StagePreviewStageConfig.asset.meta must exist.");
            Assert.AreSame(
                config,
                AssetDatabase.LoadAssetAtPath<UI3DStageConfig>(
                    configFolder + "/StagePreviewStageConfig.asset"));

            Shader shader = SampleTestPaths.LoadAsset<Shader>(
                "Samples/StagePreview/Materials/StagePreviewUnlit.shader");
            Material material = SampleTestPaths.LoadAsset<Material>(
                "Samples/StagePreview/Materials/StagePreviewMaterial.mat");
            Assert.AreEqual(
                "CycloneGames/UIFramework/Samples/StagePreviewUnlit",
                shader.name);
            Assert.AreSame(shader, material.shader);

            Renderer[] prefabRenderers = prefab.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(2, prefabRenderers.Length);
            for (int index = 0; index < prefabRenderers.Length; index++)
            {
                Assert.AreSame(material, prefabRenderers[index].sharedMaterial);
            }

            Assert.GreaterOrEqual(prefab.GetComponentsInChildren<Collider>(true).Length, 1);
            SampleTestPaths.AssertNoMissingScripts(prefab);
        }

        [Test]
        public void DemoScene_WiresPanelBridgeOrbitAndHostWithoutMissingScripts()
        {
            string packageRoot = SampleTestPaths.ResolvePackageRoot();
            UI3DStageConfig config = SampleTestPaths.LoadAsset<UI3DStageConfig>(
                "Samples/StagePreview/Config/StagePreviewStageConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(
                packageRoot + "/Samples/StagePreview/Scenes/StagePreviewSample.unity",
                OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int index = 0; index < roots.Length; index++)
                {
                    SampleTestPaths.AssertNoMissingScripts(roots[index]);
                }

                StagePreviewSampleController controller =
                    SampleTestPaths.FindSceneComponent<StagePreviewSampleController>(scene);
                UIEmbedded3DPanel panel =
                    SampleTestPaths.FindSceneComponent<UIEmbedded3DPanel>(scene);
                UIEmbedded3DInputBridge bridge =
                    SampleTestPaths.FindSceneComponent<UIEmbedded3DInputBridge>(scene);
                UIStage3DOrbitController orbit =
                    SampleTestPaths.FindSceneComponent<UIStage3DOrbitController>(scene);
                UI3DStageHost host =
                    SampleTestPaths.FindSceneComponent<UI3DStageHost>(scene);

                Assert.IsNotNull(controller);
                Assert.IsNotNull(panel);
                Assert.IsNotNull(bridge);
                Assert.IsNotNull(orbit);
                Assert.IsNotNull(host);

                Assert.AreSame(config, panel.StageConfig);
                Assert.IsTrue(panel.TryValidateRig(out string rigError), rigError);
                Assert.IsTrue(panel.RenderLayer == -1 || (panel.RenderLayer >= 0 && panel.RenderLayer <= 31));
                Assert.AreSame(host, panel.StageHost);
                Assert.IsNotNull(panel.StageRoot.parent);
                Assert.IsTrue(panel.StageRoot.IsChildOf(panel.transform));
                Assert.IsTrue(panel.SubCanvas.transform.IsChildOf(panel.transform));
                Assert.IsTrue(panel.DisplaySurface.transform.IsChildOf(panel.SubCanvas.transform));
                Assert.IsTrue(panel.RenderCamera.transform.IsChildOf(panel.StageRoot));

                Assert.AreSame(panel, bridge.Panel);
                Assert.AreSame(panel.DisplaySurface.rectTransform, bridge.DisplayArea);
                SerializedObject bridgeSerialized = new SerializedObject(bridge);
                Assert.AreSame(
                    orbit,
                    bridgeSerialized.FindProperty("pointerHandler").objectReferenceValue);

                Assert.AreSame(panel, orbit.Panel);
                Assert.IsTrue(orbit.RotateOnClickTarget);

                SerializedObject controllerSerialized = new SerializedObject(controller);
                Assert.AreSame(panel, controllerSerialized.FindProperty("panel").objectReferenceValue);
                Assert.AreSame(bridge, controllerSerialized.FindProperty("inputBridge").objectReferenceValue);
                Assert.AreSame(orbit, controllerSerialized.FindProperty("orbitController").objectReferenceValue);
                Assert.AreSame(host, controllerSerialized.FindProperty("stageHost").objectReferenceValue);
                AssertSerializedFields(
                    controller,
                    new[] { "panel", "inputBridge", "orbitController", "stageHost" });
                AssertSerializedFields(
                    panel,
                    new[]
                    {
                        "subCanvas", "displaySurface", "renderCamera", "stageRoot", "renderLayer",
                        "stageConfig", "keyLight", "stageVolumeBehaviour", "stageHost", "preferredTierIndex",
                    });

                GraphicRaycaster surfaceRaycaster = panel.DisplaySurface.canvas.GetComponent<GraphicRaycaster>();
                Assert.IsNotNull(surfaceRaycaster);
                Assert.IsTrue(surfaceRaycaster.enabled);
                Assert.IsTrue(panel.DisplaySurface.raycastTarget);
                EventSystem eventSystem = FindEventSystem(scene);
                Assert.IsNotNull(eventSystem);
                StandaloneInputModule inputModule = eventSystem.GetComponent<StandaloneInputModule>();
                Assert.IsNotNull(inputModule);
                Assert.IsTrue(inputModule.enabled);
            }
            finally
            {
                if (scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void AssertSerializedFields(
            UnityEngine.Object target,
            string[] expectedNames)
        {
            var serialized = new SerializedObject(target);
            var names = new List<string>();
            SerializedProperty iterator = serialized.GetIterator();
            bool descend = true;
            while (iterator.NextVisible(descend))
            {
                descend = false;
                if (iterator.propertyPath != "m_Script" && !iterator.propertyPath.Contains("."))
                {
                    names.Add(iterator.propertyPath);
                }
            }

            CollectionAssert.AreEquivalent(expectedNames, names);
        }

        [Test]
        public void BuildGuardResolvesEmbeddedPackageAndRejectsSampleScenes()
        {
            string root = SampleTestPaths.ResolvePackageRoot();
            Assert.AreEqual(root, SamplePlayerBuildGuard.ResolvePackageRootPath());
            var paths = new[] { root + "/Samples/StagePreview/Scenes/StagePreviewSample.unity" };
            Assert.AreEqual(1, SamplePlayerBuildGuard.FindSceneViolations(paths, root).Count);
        }

        private static EventSystem FindEventSystem(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                EventSystem found = roots[index].GetComponentInChildren<EventSystem>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
