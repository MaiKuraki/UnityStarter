using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Samples.ClassicWindow;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class ClassicWindowSceneSmokeTests
    {
        private const string SamplePackageFolderName = "CycloneGames.UIFramework.Sample";
        private const string SamplePackageId = "com.cyclone-games.ui-framework.sample";
        private const string SceneRelativePath = "Samples/ClassicWindow/Scenes/ClassicWindowSample.unity";
        private const string URPCameraDataTypeName =
            "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData";

        private static readonly string[] ExpectedLayerKeys =
        {
            "Layer_General",
            "Layer_Dialogue",
            "Layer_Menu",
            "Layer_Notification",
            "Layer_FullScreenMovieOverlay",
            "Layer_System",
        };

        [Test]
        public void SampleScene_UsesOverlayPrefabInstanceWithoutCameraStackOrMissingReferences()
        {
            Scene scene = EditorSceneManager.OpenScene(ResolveScenePath(), OpenSceneMode.Additive);
            try
            {
                ClassicWindowSampleBootstrap bootstrap = FindBootstrap(scene);
                UIRoot uiRoot = ReadReference<UIRoot>(bootstrap, "uiRoot");
                UIWindowConfiguration configuration =
                    ReadReference<UIWindowConfiguration>(
                        bootstrap,
                        "firstWindowConfiguration");
                Assert.IsNotNull(uiRoot);
                Assert.IsNotNull(configuration);
                Assert.AreEqual("SampleClassicWindow", configuration.WindowId);
                Assert.AreEqual("UIRoot", uiRoot.name);
                Assert.IsNotNull(uiRoot.transform.parent);
                Assert.AreEqual("UIFramework", uiRoot.transform.parent.name);

                GameObject frameworkRoot = uiRoot.transform.parent.gameObject;
                AssertNoMissingScripts(frameworkRoot);
                AssertNoMissingScripts(bootstrap.gameObject);

                RectTransform rootRect = uiRoot.GetComponent<RectTransform>();
                Assert.IsNotNull(rootRect);

                Canvas rootCanvas = uiRoot.GetComponent<Canvas>();
                Assert.IsNotNull(rootCanvas);
                Assert.IsTrue(rootCanvas.enabled);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, rootCanvas.renderMode);
                Assert.IsNull(rootCanvas.worldCamera);
                Assert.IsFalse(rootCanvas.overrideSorting);
                Assert.AreEqual(0, rootCanvas.sortingOrder);
                Assert.AreEqual(AdditionalCanvasShaderChannels.None, rootCanvas.additionalShaderChannels);
                Assert.IsNull(uiRoot.UICamera);
                Assert.AreSame(rootCanvas, uiRoot.RootCanvas);

                CanvasScaler scaler = uiRoot.GetComponent<CanvasScaler>();
                Assert.IsNotNull(scaler);
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
                Assert.AreEqual(1920f, scaler.referenceResolution.x, 0.01f);
                Assert.AreEqual(1080f, scaler.referenceResolution.y, 0.01f);
                Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 0.001f);

                Assert.AreEqual(0, frameworkRoot.GetComponentsInChildren<Camera>(true).Length);
                Assert.AreEqual(0, frameworkRoot.GetComponentsInChildren<EventSystem>(true).Length);
                Assert.AreEqual(0, frameworkRoot.GetComponentsInChildren<BaseInputModule>(true).Length);
                Component[] components = frameworkRoot.GetComponentsInChildren<Component>(true);
                for (int index = 0; index < components.Length; index++)
                {
                    Assert.IsNotNull(components[index], $"Missing script at index {index}.");
                    Assert.AreNotEqual(
                        URPCameraDataTypeName,
                        components[index].GetType().FullName,
                        "The default prefab instance must not carry URP camera data.");
                }

                Assert.AreEqual(
                    1 + ExpectedLayerKeys.Length,
                    frameworkRoot.GetComponentsInChildren<Canvas>(true).Length);
                for (int index = 0; index < ExpectedLayerKeys.Length; index++)
                {
                    string objectName = ExpectedLayerKeys[index];
                    Transform layerTransform = rootRect.Find(objectName);
                    Assert.IsNotNull(layerTransform, objectName);
                    Assert.AreSame(rootRect, layerTransform.parent, objectName);
                    Assert.AreEqual(index, layerTransform.GetSiblingIndex(), objectName);

                    Canvas layerCanvas = layerTransform.GetComponent<Canvas>();
                    Assert.IsNotNull(layerCanvas, objectName);
                    Assert.IsTrue(layerCanvas.enabled, objectName);
                    Assert.AreEqual(RenderMode.ScreenSpaceOverlay, layerCanvas.renderMode, objectName);
                    Assert.IsFalse(layerCanvas.overrideSorting, objectName);
                    Assert.AreEqual(0, layerCanvas.sortingOrder, objectName);
                    Assert.AreEqual(0, layerCanvas.sortingLayerID, objectName);
                    Assert.IsNull(layerCanvas.worldCamera, objectName);

                    GraphicRaycaster[] raycasters =
                        layerTransform.GetComponents<GraphicRaycaster>();
                    Assert.AreEqual(1, raycasters.Length, objectName);
                    Assert.IsTrue(raycasters[0].enabled, objectName);

                    UILayer layer = layerTransform.GetComponent<UILayer>();
                    Assert.IsNotNull(layer, objectName);
                    Assert.IsTrue(layer.enabled, objectName);
                    Assert.IsNotNull(layer.Configuration, objectName);
                    Assert.AreEqual(objectName, layer.LayerID, objectName);
                    Assert.AreEqual(objectName, layerTransform.name, objectName);
                }

                GameObject mainCameraObject = FindRootObject(scene, "MainCamera");
                Assert.IsNotNull(mainCameraObject);
                Assert.IsNotNull(mainCameraObject.GetComponent<Camera>());
                Component urpCameraData = FindComponentByTypeName(
                    mainCameraObject,
                    URPCameraDataTypeName);
                Assert.IsNotNull(
                    urpCameraData,
                    "SampleScene MainCamera must keep its URP camera data.");
                SerializedProperty cameraStack =
                    new SerializedObject(urpCameraData).FindProperty("m_Cameras");
                Assert.IsNotNull(cameraStack);
                Assert.AreEqual(
                    0,
                    cameraStack.arraySize,
                    "The sample scene must not keep a base-to-UI camera stack after the Overlay preset refactor.");
            }
            finally
            {
                if (scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public async Task SampleScene_StartupOpensSampleWindowOnOverlayRoot()
        {
            Scene scene = EditorSceneManager.OpenScene(ResolveScenePath(), OpenSceneMode.Additive);
            UIService service = null;
            try
            {
                ClassicWindowSampleBootstrap bootstrap = FindBootstrap(scene);
                UIRoot uiRoot = ReadReference<UIRoot>(bootstrap, "uiRoot");
                UIWindowConfiguration configuration =
                    ReadReference<UIWindowConfiguration>(
                        bootstrap,
                        "firstWindowConfiguration");
                Assert.IsNotNull(uiRoot);
                Assert.IsNotNull(configuration);

                var options = new UIServiceOptions
                {
                    InitialWindowCapacity = 4,
                    MaxActiveWindows = 8,
                    MaxInstantiatesPerFrame = 1,
                };
                service = new UIService(uiRoot, assetProvider: null, options: options);

                UIWindow window = await service.OpenAsync(
                    configuration,
                    cancellationToken: CancellationToken.None);
                Assert.IsNotNull(window);
                Assert.IsInstanceOf<SampleClassicWindow>(window);
                Assert.AreEqual("SampleClassicWindow", window.WindowId);
                Assert.IsNotNull(window.ParentLayer);
                Assert.AreEqual("Layer_General", window.ParentLayer.LayerID);
                Assert.AreSame(window.ParentLayer.transform, window.transform.parent);
                Assert.AreEqual(1, service.ActiveWindowCount);
                Assert.IsTrue(service.TryGetWindow("SampleClassicWindow", out UIWindow tracked));
                Assert.AreSame(window, tracked);

                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, uiRoot.RootCanvas.renderMode);
                Assert.IsNull(uiRoot.RootCanvas.worldCamera);
                Assert.IsNull(uiRoot.UICamera);

                await service.ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None);
                service.Dispose();
                service = null;
            }
            finally
            {
                service?.Dispose();
                if (scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void ClassicWindowScene_UsesSampleOwnedCopyWithoutPackageTemplateDependency()
        {
            string scenePath = ResolveScenePath();
            string sampleRoot = ResolveSamplePackageRoot();
            string copyPath =
                sampleRoot + "/Samples/ClassicWindow/Prefabs/SampleUIFramework.prefab";
            Assert.IsTrue(File.Exists(copyPath), copyPath);
            string copyGuid = AssetDatabase.AssetPathToGUID(copyPath);
            Assert.IsFalse(string.IsNullOrEmpty(copyGuid));
            string sceneText = File.ReadAllText(scenePath);
            StringAssert.Contains(copyGuid, sceneText);

            string[] dependencies = AssetDatabase.GetDependencies(scenePath, true);
            bool containsCopy = false;
            for (int index = 0; index < dependencies.Length; index++)
            {
                string dependency = dependencies[index].Replace('\\', '/');
                StringAssert.DoesNotContain("/Editor/Templates/", dependency);
                if (string.Equals(dependency, copyPath, StringComparison.Ordinal))
                {
                    containsCopy = true;
                }
            }

            Assert.IsTrue(
                containsCopy,
                "ClassicWindow scene must depend on the sample-owned SampleUIFramework.prefab copy.");
        }

        private static void AssertNoMissingScripts(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                Assert.AreEqual(
                    0,
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                        transforms[index].gameObject),
                    $"Missing script on '{transforms[index].name}'.");
            }
        }

        private static ClassicWindowSampleBootstrap FindBootstrap(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                ClassicWindowSampleBootstrap[] found =
                    roots[index].GetComponentsInChildren<ClassicWindowSampleBootstrap>(true);
                if (found.Length > 0)
                {
                    Assert.AreEqual(1, found.Length);
                    return found[0];
                }
            }

            Assert.Fail("SampleScene must contain one ClassicWindowSampleBootstrap.");
            return null;
        }

        private static GameObject FindRootObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                if (string.Equals(roots[index].name, name, StringComparison.Ordinal))
                {
                    return roots[index];
                }
            }

            return null;
        }

        private static Component FindComponentByTypeName(GameObject target, string fullTypeName)
        {
            Component[] components = target.GetComponents<Component>();
            for (int index = 0; index < components.Length; index++)
            {
                Component component = components[index];
                if (component != null
                    && string.Equals(
                        component.GetType().FullName,
                        fullTypeName,
                        StringComparison.Ordinal))
                {
                    return component;
                }
            }

            return null;
        }

        private static T ReadReference<T>(UnityEngine.Object target, string propertyName)
            where T : UnityEngine.Object
        {
            SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            return property.objectReferenceValue as T;
        }

        private static string ResolveScenePath()
        {
            return ResolveSamplePackageRoot() + "/" + SceneRelativePath;
        }

        private static string ResolveSamplePackageRoot()
        {
            foreach (string guid in AssetDatabase.FindAssets(
                         "t:MonoScript ClassicWindowSceneSmokeTests"))
            {
                string directory =
                    Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(guid))
                        ?.Replace('\\', '/');
                while (!string.IsNullOrEmpty(directory))
                {
                    string leaf = Path.GetFileName(directory);
                    if (string.Equals(leaf, SamplePackageFolderName, StringComparison.Ordinal)
                        || string.Equals(leaf, SamplePackageId, StringComparison.Ordinal))
                    {
                        return directory;
                    }

                    directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
                }
            }

            Assert.Fail(
                $"Could not locate the {SamplePackageFolderName} package root for this test.");
            return null;
        }
    }
}
