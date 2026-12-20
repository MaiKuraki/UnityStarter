using System;
using System.IO;
using CycloneGames.GameplayFramework.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayFramework.Sample.Tests.Editor
{
    public sealed class SampleWorldSettingsTests
    {
        private static string SampleWorldSettingsPath => FindSampleAsset("UnitySampleWorldSettings.asset");
        private static string SampleGameModePrefabPath => FindSampleAsset("UnitySampleGameMode.prefab");
        private static string SampleCameraManagerPrefabPath => FindSampleAsset("UnitySampleCameraManager.prefab");
        private static string SampleScenePath => FindSampleAsset("UnitySampleScene.unity");

        // Resolve samples by asset name so the tests do not depend on the package install location.
        private static string FindSampleAsset(string fileName)
        {
            string filter = Path.GetFileNameWithoutExtension(fileName);
            string[] guids = AssetDatabase.FindAssets(filter);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.EndsWith("/" + fileName, StringComparison.Ordinal))
                {
                    return path;
                }
            }

            Assert.Fail($"Sample asset '{fileName}' was not found in the sample package.");
            return null;
        }

        [Test]
        public void SampleWorldSettings_GameModeDirectReference_ResolvesPersistedPrefabComponent()
        {
            WorldSettings sampleSettings = AssetDatabase.LoadAssetAtPath<WorldSettings>(SampleWorldSettingsPath);
            GameObject gameModePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SampleGameModePrefabPath);

            Assert.IsNotNull(sampleSettings);
            Assert.IsNotNull(gameModePrefab);

            GameMode expectedGameMode = gameModePrefab.GetComponent<GameMode>();
            Assert.IsNotNull(expectedGameMode);
            Assert.AreEqual(
                "CycloneGames.GameplayFramework.Runtime.Sample.PureUnity.UnitySampleGameMode",
                expectedGameMode.GetType().FullName);

            var serializedSettings = new SerializedObject(sampleSettings);
            serializedSettings.Update();
            SerializedProperty gameModeProperty = serializedSettings.FindProperty("gameModeClass");

            Assert.AreSame(expectedGameMode, gameModeProperty.objectReferenceValue);
            Assert.AreEqual(WorldSettingsReferenceSource.DirectReference, sampleSettings.GameModeSource);
            Assert.AreSame(expectedGameMode, sampleSettings.GameModeClass);
            Assert.IsTrue(sampleSettings.HasConfiguredGameMode);
            Assert.IsTrue(sampleSettings.Validate(logWarnings: false));

            using WorldDefinition definition = sampleSettings
                .ResolveDefinitionAsync()
                .GetAwaiter()
                .GetResult();
            Assert.AreSame(expectedGameMode, definition.GameModeClass);

            GameMode instance = null;
            try
            {
                instance = new UnityActorLifetime().Create(definition.GameModeClass);
                Assert.AreEqual(expectedGameMode.GetType(), instance.GetType());
                Assert.AreNotSame(expectedGameMode, instance);
            }
            finally
            {
                if (instance != null)
                {
                    Object.DestroyImmediate(instance.gameObject);
                }
            }
        }

        [Test]
        public void PureUnitySample_HasNoCinemachineOrUniversalRenderPipelineDependencies()
        {
            GameObject cameraManagerPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(SampleCameraManagerPrefabPath);
            Assert.IsNotNull(cameraManagerPrefab);
            AssertNoOptionalRenderingComponents(cameraManagerPrefab);

            Scene scene = EditorSceneManager.OpenScene(
                SampleScenePath,
                OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    AssertNoOptionalRenderingComponents(roots[i]);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static void AssertNoOptionalRenderingComponents(GameObject root)
        {
            Assert.Zero(
                GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root),
                $"'{root.name}' contains a missing MonoBehaviour reference.");

            Component[] components = root.GetComponentsInChildren<Component>(includeInactive: true);
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                Assert.IsNotNull(component, $"'{root.name}' contains a missing component.");
                Type componentType = component.GetType();

                // URP auto-attaches these companion components to every Light and Camera when
                // the pipeline is active. They are not authored sample dependencies and must not
                // fail the PureUnity check.
                string componentName = componentType.Name;
                if (componentName == "UniversalAdditionalLightData" ||
                    componentName == "UniversalAdditionalCameraData")
                {
                    continue;
                }

                string componentNamespace = componentType.Namespace ?? string.Empty;
                Assert.IsFalse(
                    componentNamespace.StartsWith("Unity.Cinemachine", StringComparison.Ordinal),
                    componentType.FullName);
                Assert.IsFalse(
                    componentNamespace.StartsWith("UnityEngine.Rendering.Universal", StringComparison.Ordinal),
                    componentType.FullName);
            }
        }

        [Test]
        public void PureUnitySample_LeavesCameraOwnershipToSpawnedCameraManager()
        {
            Scene scene = EditorSceneManager.OpenScene(
                SampleScenePath,
                OpenSceneMode.Additive);
            try
            {
                int sceneCameraCount = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    sceneCameraCount += roots[i]
                        .GetComponentsInChildren<Camera>(includeInactive: true)
                        .Length;
                }

                Assert.AreEqual(0, sceneCameraCount,
                    "The World-spawned CameraManager prefab is the sample's only camera owner.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void PureUnitySample_HasIndependentTerminalCleanupOwnerReferencedByHost()
        {
            Scene scene = EditorSceneManager.OpenScene(
                SampleScenePath,
                OpenSceneMode.Additive);
            try
            {
                GameplayWorldHost host = null;
                GameplayWorldTerminalCleanupOwner cleanupOwner = null;
                int hostCount = 0;
                int cleanupOwnerCount = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    GameplayWorldHost[] hosts = roots[i]
                        .GetComponentsInChildren<GameplayWorldHost>(includeInactive: true);
                    GameplayWorldTerminalCleanupOwner[] cleanupOwners = roots[i]
                        .GetComponentsInChildren<GameplayWorldTerminalCleanupOwner>(includeInactive: true);

                    hostCount += hosts.Length;
                    cleanupOwnerCount += cleanupOwners.Length;
                    if (hosts.Length > 0)
                    {
                        host = hosts[0];
                    }

                    if (cleanupOwners.Length > 0)
                    {
                        cleanupOwner = cleanupOwners[0];
                    }
                }

                Assert.AreEqual(1, hostCount, "The sample must contain exactly one gameplay world host.");
                Assert.AreEqual(
                    1,
                    cleanupOwnerCount,
                    "The sample must contain exactly one application-lifetime cleanup owner.");
                Assert.IsNotNull(host);
                Assert.IsNotNull(cleanupOwner);
                Assert.IsNull(
                    cleanupOwner.transform.parent,
                    "The cleanup owner must be an independent scene root so Host destruction cannot destroy it.");
                Assert.AreNotSame(host.gameObject, cleanupOwner.gameObject);

                var serializedHost = new SerializedObject(host);
                serializedHost.Update();
                SerializedProperty cleanupOwnerProperty =
                    serializedHost.FindProperty("terminalCleanupOwner");
                Assert.IsNotNull(cleanupOwnerProperty);
                Assert.AreSame(cleanupOwner, cleanupOwnerProperty.objectReferenceValue);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
