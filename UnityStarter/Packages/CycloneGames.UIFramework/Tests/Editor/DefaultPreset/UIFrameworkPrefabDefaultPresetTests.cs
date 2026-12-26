using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor.DefaultPreset
{
    public sealed class UIFrameworkPrefabDefaultPresetTests
    {
        private const string PackageFolderName = "CycloneGames.UIFramework";
        private const string PackageId = "com.cyclone-games.ui-framework";
        private const string PrefabRelativePath = "Editor/Templates/UI/UIFramework_TEMPLATED.prefab";
        private const string PrefabGuid = "f743a9e5598a5c34ab5f5d8a68ebc654";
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

        private readonly List<UnityEngine.Object> _ownedObjects =
            new List<UnityEngine.Object>(8);

        [TearDown]
        public void TearDown()
        {
            for (int i = _ownedObjects.Count - 1; i >= 0; i--)
            {
                if (_ownedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_ownedObjects[i]);
                }
            }

            _ownedObjects.Clear();
        }

        [Test]
        public void DefaultPrefab_PreservesGuidAndOverlayRootWithoutCameraOrEventSystem()
        {
            string prefabPath = ResolvePrefabPath();
            Assert.AreEqual(PrefabGuid, AssetDatabase.AssetPathToGUID(prefabPath));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);
            List<string> errors = ValidateDefaultPreset(prefab, prefabPath);
            Assert.IsEmpty(errors, string.Join(" | ", errors));

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            _ownedObjects.Add(instance);
            List<string> instanceErrors = ValidateDefaultPreset(instance, null);
            Assert.IsEmpty(instanceErrors, string.Join(" | ", instanceErrors));
        }

        [Test]
        public void DefaultPrefab_LayersAreOrderedOverlayCanvasesWithZeroSortingAndSingleRaycaster()
        {
            GameObject prefab = LoadPrefab();
            GameObject rootObject = GetUIRootObject(prefab);
            Assert.IsNotNull(rootObject, "UIFramework must contain a UIRoot child object.");
            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            Assert.IsNotNull(rootRect);
            Assert.AreEqual(
                1 + ExpectedLayerKeys.Length,
                prefab.GetComponentsInChildren<Canvas>(true).Length);

            UIRoot uiRoot = rootObject.GetComponent<UIRoot>();
            Assert.IsNotNull(uiRoot);
            SerializedProperty layerList =
                new SerializedObject(uiRoot).FindProperty("layerList");
            Assert.IsNotNull(layerList);
            Assert.AreEqual(ExpectedLayerKeys.Length, layerList.arraySize);

            for (int index = 0; index < ExpectedLayerKeys.Length; index++)
            {
                string objectName = ExpectedLayerKeys[index];
                Transform layerTransform = rootRect.Find(objectName);
                Assert.IsNotNull(layerTransform, objectName);
                Assert.AreSame(rootRect, layerTransform.parent, objectName);
                Assert.AreEqual(index, layerTransform.GetSiblingIndex(), objectName);

                Canvas canvas = layerTransform.GetComponent<Canvas>();
                Assert.IsNotNull(canvas, objectName);
                Assert.IsTrue(canvas.enabled, objectName);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode, objectName);
                Assert.IsFalse(canvas.overrideSorting, objectName);
                Assert.AreEqual(0, canvas.sortingOrder, objectName);
                Assert.AreEqual(0, canvas.sortingLayerID, objectName);
                Assert.IsNull(canvas.worldCamera, objectName);
                Assert.AreEqual(
                    AdditionalCanvasShaderChannels.None,
                    canvas.additionalShaderChannels,
                    objectName);

                GraphicRaycaster[] raycasters =
                    layerTransform.GetComponents<GraphicRaycaster>();
                Assert.AreEqual(1, raycasters.Length, objectName);
                Assert.IsTrue(raycasters[0].enabled, objectName);

                UILayer layer = layerTransform.GetComponent<UILayer>();
                Assert.IsNotNull(layer, objectName);
                Assert.IsTrue(layer.enabled, objectName);
                Assert.IsNotNull(layer.Configuration, objectName);
                Assert.AreEqual(objectName, layer.LayerID, objectName);
                Assert.AreEqual(objectName, layer.Configuration.LayerID, objectName);
                Assert.IsFalse(string.IsNullOrWhiteSpace(layer.DisplayName), objectName);
                Assert.AreEqual(objectName, layerTransform.name, objectName);
                Assert.AreSame(
                    layer,
                    layerList.GetArrayElementAtIndex(index).objectReferenceValue,
                    objectName);
            }
        }

        [Test]
        public void DefaultPrefab_ValidatorRejectsPresetDrift()
        {
            AssertMutationRejected(
                "Screen Space - Overlay",
                clone => SetSerializedInt(
                    GetUIRootObject(clone).GetComponent<Canvas>(),
                    "m_RenderMode",
                    (int)RenderMode.ScreenSpaceCamera));
            AssertMutationRejected(
                "match 0.5",
                clone => SetSerializedFloat(
                    GetUIRootObject(clone).GetComponent<CanvasScaler>(),
                    "m_MatchWidthOrHeight",
                    1f));
            AssertMutationRejected(
                "additionalShaderChannels",
                clone => SetSerializedInt(
                    GetUIRootObject(clone).GetComponent<Canvas>(),
                    "m_AdditionalShaderChannelsFlag",
                    25));
            AssertMutationRejected(
                "worldCamera must be null",
                clone =>
                {
                    Camera probeCamera = CreateProbeCamera();
                    SetSerializedReference(
                        GetUIRootObject(clone).GetComponent<Canvas>(),
                        "m_Camera",
                        probeCamera);
                });
            AssertMutationRejected(
                "uiCamera must be null",
                clone =>
                {
                    Camera probeCamera = CreateProbeCamera();
                    SetSerializedReference(
                        GetUIRootObject(clone).GetComponent<UIRoot>(),
                        "uiCamera",
                        probeCamera);
                });
            AssertMutationRejected(
                "must not own or nest a Camera",
                clone => clone.AddComponent<Camera>());
            AssertMutationRejected(
                "must not embed an EventSystem",
                clone => GetUIRootObject(clone).AddComponent<EventSystem>());
            AssertMutationRejected(
                "overrideSorting",
                clone => SetSerializedBool(
                    GetLayerTransform(clone, "Layer_General").GetComponent<Canvas>(),
                    "m_OverrideSorting",
                    true));
            AssertMutationRejected(
                "sortingOrder=0",
                clone => SetSerializedInt(
                    GetLayerTransform(clone, "Layer_Dialogue").GetComponent<Canvas>(),
                    "m_SortingOrder",
                    10));
            AssertMutationRejected(
                "must bind a UILayerConfiguration",
                clone => SetSerializedReference(
                    GetLayerTransform(clone, "Layer_General").GetComponent<UILayer>(),
                    "configuration",
                    null));
            AssertMutationRejected(
                "exactly one layer",
                clone =>
                {
                    UILayer general =
                        GetLayerTransform(clone, "Layer_General").GetComponent<UILayer>();
                    SetSerializedReference(
                        GetLayerTransform(clone, "Layer_Dialogue").GetComponent<UILayer>(),
                        "configuration",
                        general.Configuration);
                });
            AssertMutationRejected(
                "exactly one enabled GraphicRaycaster",
                clone => GetLayerTransform(clone, "Layer_Menu")
                    .gameObject.AddComponent<GraphicRaycaster>());
        }

        [Test]
        public void DefaultPrefab_LayersMatchPackageLayerConfigurationAssets()
        {
            GameObject prefab = LoadPrefab();
            RectTransform rootRect = GetUIRootObject(prefab).GetComponent<RectTransform>();
            Assert.IsNotNull(rootRect);

            string layerFolder = ResolvePackageRoot() + "/Runtime/ScriptableObject/UI/Layer";
            string[] guids = AssetDatabase.FindAssets(
                "t:UILayerConfiguration",
                new[] { layerFolder });
            Assert.AreEqual(
                ExpectedLayerKeys.Length,
                guids.Length,
                "Default layers must map one-to-one to UILayerConfiguration assets.");

            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < guids.Length; index++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[index]);
                UILayerConfiguration configuration =
                    AssetDatabase.LoadAssetAtPath<UILayerConfiguration>(assetPath);
                Assert.IsNotNull(configuration, assetPath);
                string fileName = Path.GetFileNameWithoutExtension(assetPath);
                string key = configuration.LayerID;
                Assert.AreEqual(fileName, configuration.name, assetPath);
                Assert.IsFalse(string.IsNullOrWhiteSpace(configuration.DisplayName), assetPath);
                StringAssert.StartsWith("UILayer_", fileName, assetPath);
                StringAssert.DoesNotMatch(
                    @"_\d+$",
                    key,
                    "Layer keys must be semantic names, not numeric sort slots: " + key);
                StringAssert.StartsWith("Layer_", key, assetPath);
                Assert.AreEqual(
                    "UILayer_" + key.Substring("Layer_".Length),
                    fileName,
                    assetPath);
                Assert.IsTrue(keys.Add(key), "Duplicate layer configuration key: " + key);
                Transform layerTransform = rootRect.Find(key);
                Assert.IsNotNull(
                    layerTransform,
                    "Layer configuration asset has no default prefab layer: " + key);
                Assert.AreEqual(key, layerTransform.name, key);
                UILayer layer = layerTransform.GetComponent<UILayer>();
                Assert.IsNotNull(layer, key);
                Assert.AreSame(configuration, layer.Configuration, key);
            }

            CollectionAssert.AreEquivalent(ExpectedLayerKeys, new List<string>(keys));
            for (int index = 0; index < ExpectedLayerKeys.Length; index++)
            {
                string key = ExpectedLayerKeys[index];
                StringAssert.DoesNotMatch(
                    @"_\d+$",
                    key,
                    "Default layer keys must not encode numeric sort slots: " + key);
                Transform layerTransform = rootRect.Find(key);
                Assert.IsNotNull(layerTransform, key);
                Assert.AreEqual(key, layerTransform.name, key);
            }
        }

        private static List<string> ValidateDefaultPreset(
            GameObject prefab,
            string prefabPath)
        {
            var errors = new List<string>();
            if (prefab == null)
            {
                errors.Add("Default UIFramework prefab is missing.");
                return errors;
            }

            GameObject rootObject = GetUIRootObject(prefab);
            if (rootObject == null)
            {
                errors.Add("UIFramework prefab must contain a UIRoot child object.");
                return errors;
            }

            if (!ReferenceEquals(rootObject.transform.parent, prefab.transform))
            {
                errors.Add("UIRoot must be a direct child of the UIFramework prefab root.");
            }

            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            if (rootRect == null)
            {
                errors.Add("UIRoot object must own a RectTransform.");
            }
            else if (!string.IsNullOrEmpty(prefabPath)
                     && !IsSerializedScaleOne(rootRect))
            {
                // Active CanvasScaler components drive a scene instance's transform scale at runtime;
                // the authored scale requirement applies to the prefab asset itself.
                errors.Add(
                    $"UIFramework root RectTransform scale must be normalized; found {rootRect.localScale}.");
            }

            Canvas rootCanvas = rootObject.GetComponent<Canvas>();
            UIRoot uiRoot = rootObject.GetComponent<UIRoot>();
            if (rootCanvas == null)
            {
                errors.Add("UIFramework root object must own a Canvas.");
            }
            else
            {
                if (!rootCanvas.enabled)
                {
                    errors.Add("UIFramework root Canvas must be enabled.");
                }

                if (rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    || ReadSerializedInt(rootCanvas, "m_RenderMode")
                        != (int)RenderMode.ScreenSpaceOverlay)
                {
                    errors.Add(
                        $"UIFramework root Canvas must use Screen Space - Overlay; found '{rootCanvas.renderMode}'.");
                }

                if (rootCanvas.worldCamera != null)
                {
                    errors.Add("UIFramework root Canvas worldCamera must be null.");
                }

                if (rootCanvas.overrideSorting)
                {
                    errors.Add("UIFramework root Canvas overrideSorting must be false.");
                }

                if (rootCanvas.sortingOrder != 0 || rootCanvas.sortingLayerID != 0)
                {
                    errors.Add(
                        "UIFramework root Canvas sortingLayerID and sortingOrder must be 0.");
                }

                if (rootCanvas.additionalShaderChannels != AdditionalCanvasShaderChannels.None)
                {
                    errors.Add(
                        $"UIFramework root Canvas additionalShaderChannels must default to None; found '{rootCanvas.additionalShaderChannels}'.");
                }
            }

            if (uiRoot == null)
            {
                errors.Add("UIFramework root object must own a UIRoot component.");
            }
            else
            {
                if (!ReferenceEquals(uiRoot.RootCanvas, rootCanvas))
                {
                    errors.Add("UIRoot.rootCanvas must reference the root Canvas.");
                }

                if (uiRoot.UICamera != null)
                {
                    errors.Add("UIRoot.uiCamera must be null for the Overlay preset.");
                }
            }

            CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
            if (scaler == null || !scaler.enabled)
            {
                errors.Add("UIFramework root object must own one enabled CanvasScaler.");
            }
            else if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize
                     || Mathf.Abs(scaler.referenceResolution.x - 1920f) > 0.01f
                     || Mathf.Abs(scaler.referenceResolution.y - 1080f) > 0.01f
                     || Mathf.Abs(scaler.matchWidthOrHeight - 0.5f) > 0.001f)
            {
                errors.Add(
                    "UIFramework CanvasScaler must use Scale With Screen Size 1920x1080 with match 0.5.");
            }

            if (prefab.GetComponentsInChildren<Camera>(true).Length != 0)
            {
                errors.Add("Default UIFramework prefab must not own or nest a Camera.");
            }

            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            for (int index = 0; index < components.Length; index++)
            {
                Component component = components[index];
                if (component == null)
                {
                    errors.Add(
                        $"Default UIFramework prefab contains a missing script at component index {index}.");
                    continue;
                }

                if (string.Equals(
                        component.GetType().FullName,
                        URPCameraDataTypeName,
                        StringComparison.Ordinal))
                {
                    errors.Add(
                        "Default UIFramework prefab must not include UniversalAdditionalCameraData.");
                }
            }

            Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                if (string.Equals(transforms[index].name, "UICamera", StringComparison.Ordinal))
                {
                    errors.Add("Default UIFramework prefab must not contain a UICamera object.");
                }
            }

            if (prefab.GetComponentsInChildren<EventSystem>(true).Length != 0)
            {
                errors.Add(
                    "Default UIFramework prefab must not embed an EventSystem; the application or sample scene owns it.");
            }

            if (prefab.GetComponentsInChildren<BaseInputModule>(true).Length != 0)
            {
                errors.Add("Default UIFramework prefab must not embed an input module.");
            }

            Canvas[] canvases = prefab.GetComponentsInChildren<Canvas>(true);
            if (canvases.Length != 1 + ExpectedLayerKeys.Length)
            {
                errors.Add(
                    $"Default UIFramework prefab must contain one root Canvas plus {ExpectedLayerKeys.Length} layer canvases; found {canvases.Length}.");
            }

            ValidateLayerContract(rootRect, uiRoot, errors);

            if (!string.IsNullOrEmpty(prefabPath))
            {
                ValidateSerializedScripts(prefabPath, errors);
            }

            return errors;
        }

        private static void ValidateLayerContract(
            RectTransform rootRect,
            UIRoot uiRoot,
            ICollection<string> errors)
        {
            SerializedProperty layerList = null;
            if (uiRoot != null)
            {
                layerList = new SerializedObject(uiRoot).FindProperty("layerList");
            }

            if (rootRect == null)
            {
                return;
            }

            var boundConfigurations = new HashSet<UILayerConfiguration>();
            if (rootRect.childCount != ExpectedLayerKeys.Length)
            {
                errors.Add(
                    $"Default UIFramework prefab must contain exactly {ExpectedLayerKeys.Length} layer children; found {rootRect.childCount}.");
            }

            for (int index = 0; index < ExpectedLayerKeys.Length; index++)
            {
                string objectName = ExpectedLayerKeys[index];
                Transform layerTransform = rootRect.Find(objectName);
                if (layerTransform == null)
                {
                    errors.Add($"Default UIFramework prefab is missing layer '{objectName}'.");
                    continue;
                }

                if (!ReferenceEquals(layerTransform.parent, rootRect))
                {
                    errors.Add($"Layer '{objectName}' must be a direct child of UIRoot.");
                }

                if (layerTransform.GetSiblingIndex() != index)
                {
                    errors.Add(
                        $"Layer '{objectName}' must keep sibling index {index}; found {layerTransform.GetSiblingIndex()}.");
                }

                Canvas canvas = layerTransform.GetComponent<Canvas>();
                if (canvas == null
                    || !canvas.enabled
                    || canvas.renderMode != RenderMode.ScreenSpaceOverlay
                    || ReadSerializedInt(canvas, "m_RenderMode")
                        != (int)RenderMode.ScreenSpaceOverlay
                    || canvas.overrideSorting
                    || ReadSerializedBool(canvas, "m_OverrideSorting")
                    || canvas.sortingOrder != 0
                    || ReadSerializedInt(canvas, "m_SortingOrder") != 0
                    || canvas.sortingLayerID != 0
                    || canvas.worldCamera != null
                    || canvas.additionalShaderChannels != AdditionalCanvasShaderChannels.None)
                {
                    errors.Add(
                        $"Layer '{objectName}' must own an enabled Screen Space - Overlay Canvas with overrideSorting=false, sortingOrder=0 and additionalShaderChannels=None.");
                }

                GraphicRaycaster[] raycasters =
                    layerTransform.GetComponents<GraphicRaycaster>();
                if (raycasters.Length != 1 || !raycasters[0].enabled)
                {
                    errors.Add(
                        $"Layer '{objectName}' must own exactly one enabled GraphicRaycaster.");
                }

                UILayer layer = layerTransform.GetComponent<UILayer>();
                string expectedLayerID = ExpectedLayerKeys[index];
                if (layer == null || !layer.enabled || layer.Configuration == null)
                {
                    errors.Add(
                        $"Layer '{objectName}' must own an enabled UILayer and must bind a UILayerConfiguration.");
                }
                else
                {
                    if (!boundConfigurations.Add(layer.Configuration))
                    {
                        errors.Add(
                            $"Layer '{objectName}' reuses a UILayerConfiguration already bound by another layer; each configuration must map to exactly one layer.");
                    }

                    if (!string.Equals(layer.LayerID, expectedLayerID, StringComparison.Ordinal))
                    {
                        errors.Add(
                            $"Layer '{objectName}' must bind a UILayerConfiguration with layer id '{expectedLayerID}'.");
                    }
                }

                if (!string.Equals(layerTransform.name, expectedLayerID, StringComparison.Ordinal))
                {
                    errors.Add(
                        $"Layer object '{objectName}' must be named by its stable layer id '{expectedLayerID}'.");
                }

                if (layerList == null
                    || !layerList.isArray
                    || index >= layerList.arraySize
                    || !ReferenceEquals(
                        layerList.GetArrayElementAtIndex(index).objectReferenceValue,
                        layer))
                {
                    errors.Add(
                        $"UIRoot.layerList[{index}] must reference layer '{objectName}' in authored order.");
                }
            }
        }

        private static void ValidateSerializedScripts(
            string prefabPath,
            ICollection<string> errors)
        {
            string text = File.ReadAllText(prefabPath);
            MatchCollection matches = Regex.Matches(
                text,
                @"m_Script:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-f]{32})\s*,\s*type:\s*3\}");
            if (matches.Count == 0)
            {
                errors.Add("Default UIFramework prefab contains no serialized script references.");
                return;
            }

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < matches.Count; index++)
            {
                string guid = matches[index].Groups[1].Value;
                if (!seenGuids.Add(guid))
                {
                    continue;
                }

                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = string.IsNullOrEmpty(assetPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<MonoScript>(assetPath);
                if (string.IsNullOrEmpty(assetPath) || script == null)
                {
                    errors.Add(
                        $"Default UIFramework prefab script GUID '{guid}' does not resolve to a MonoScript.");
                }
            }
        }

        private void AssertMutationRejected(string expectedError, Action<GameObject> mutate)
        {
            GameObject clone = UnityEngine.Object.Instantiate(LoadPrefab());
            _ownedObjects.Add(clone);
            mutate(clone);
            List<string> errors = ValidateDefaultPreset(clone, null);
            Assert.IsNotEmpty(errors, expectedError);
            Assert.IsTrue(
                errors.Exists(error => error.Contains(expectedError)),
                $"Expected error containing '{expectedError}', got: {string.Join(" | ", errors)}");
        }

        private Camera CreateProbeCamera()
        {
            var cameraObject = new GameObject("__PresetMutationCamera", typeof(Camera));
            _ownedObjects.Add(cameraObject);
            return cameraObject.GetComponent<Camera>();
        }

        private static bool IsSerializedScaleOne(RectTransform rectTransform)
        {
            SerializedProperty scale =
                new SerializedObject(rectTransform).FindProperty("m_LocalScale");
            if (scale == null)
            {
                return false;
            }

            SerializedProperty x = scale.FindPropertyRelative("x");
            SerializedProperty y = scale.FindPropertyRelative("y");
            SerializedProperty z = scale.FindPropertyRelative("z");
            return x != null && y != null && z != null
                && Mathf.Abs(x.floatValue - 1f) <= 1e-5f
                && Mathf.Abs(y.floatValue - 1f) <= 1e-5f
                && Mathf.Abs(z.floatValue - 1f) <= 1e-5f;
        }

        private static int ReadSerializedInt(
            UnityEngine.Object target,
            string propertyName)
        {
            SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
            return property != null ? property.intValue : int.MinValue;
        }

        private static bool ReadSerializedBool(
            UnityEngine.Object target,
            string propertyName)
        {
            SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
            return property != null && property.boolValue;
        }

        private static void SetSerializedBool(
            UnityEngine.Object target,
            string propertyName,
            bool value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedInt(
            UnityEngine.Object target,
            string propertyName,
            int value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedFloat(
            UnityEngine.Object target,
            string propertyName,
            float value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedString(
            UnityEngine.Object target,
            string propertyName,
            string value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, propertyName);
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform GetLayerTransform(GameObject root, string objectName)
        {
            RectTransform rootRect = GetUIRootObject(root).GetComponent<RectTransform>();
            Transform layer = rootRect.Find(objectName);
            Assert.IsNotNull(layer, objectName);
            return layer;
        }

        private static GameObject GetUIRootObject(GameObject prefabRoot)
        {
            Transform child = prefabRoot.transform.Find("UIRoot");
            return child != null ? child.gameObject : null;
        }

        private static GameObject LoadPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResolvePrefabPath());
            Assert.IsNotNull(prefab);
            return prefab;
        }

        private static string ResolvePrefabPath()
        {
            return ResolvePackageRoot() + "/" + PrefabRelativePath;
        }

        private static string ResolvePackageRoot()
        {
            foreach (string guid in AssetDatabase.FindAssets(
                         "t:MonoScript UIFrameworkPrefabDefaultPresetTests"))
            {
                string directory =
                    Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(guid))
                        ?.Replace('\\', '/');
                while (!string.IsNullOrEmpty(directory))
                {
                    string leaf = Path.GetFileName(directory);
                    if (string.Equals(leaf, PackageFolderName, StringComparison.Ordinal)
                        || string.Equals(leaf, PackageId, StringComparison.Ordinal))
                    {
                        return directory;
                    }

                    directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
                }
            }

            Assert.Fail($"Could not locate the {PackageFolderName} package root for this test.");
            return null;
        }
    }
}
