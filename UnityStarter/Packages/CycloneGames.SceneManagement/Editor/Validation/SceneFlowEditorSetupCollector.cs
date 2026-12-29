using System;
using System.Collections.Generic;
using CycloneGames.Logging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Reads the editor scene setup and turns it into a validation snapshot. It never writes to a scene or an
    /// asset: the only state it touches is the active scene, which it restores before returning, because the
    /// engine exposes scene level render settings through the active scene only.
    /// </summary>
    public static class SceneFlowEditorSetupCollector
    {
        private static readonly LogChannel Log = SceneManagementEditorLog.Channel;

        public static SceneFlowEditorSetupSnapshot Collect(SceneFlowEditorValidationProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            string persistentPath = ResolvePath(profile.persistentScene);

            SceneFlowEditorStreamingSceneEntry[] entries =
                profile.streamingScenes ?? Array.Empty<SceneFlowEditorStreamingSceneEntry>();
            var declared = new SceneFlowEditorStreamingSceneDeclaration[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                declared[i] = new SceneFlowEditorStreamingSceneDeclaration(
                    ResolvePath(entries[i].scene),
                    entries[i].loadMode);
            }

            var openScenes = new List<SceneFlowEditorSceneState>();
            Scene activeScene = SceneManager.GetActiveScene();
            Scene persistentScene = default;
            bool persistentLoaded = false;

            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                // A prefab stage or any other preview scene is editor tooling state, not part of the setup.
                if (EditorSceneManager.IsPreviewScene(scene))
                {
                    continue;
                }

                openScenes.Add(new SceneFlowEditorSceneState(scene.path, scene.isLoaded, scene == activeScene));

                if (scene.isLoaded && string.Equals(scene.path, persistentPath, StringComparison.Ordinal))
                {
                    persistentScene = scene;
                    persistentLoaded = true;
                }
            }

            SceneFlowEditorSceneLighting lighting = persistentLoaded
                ? InspectLighting(persistentScene)
                : default;

            return new SceneFlowEditorSetupSnapshot(
                persistentPath,
                declared,
                openScenes,
                lighting);
        }

        private static string ResolvePath(SceneAsset scene)
        {
            return scene == null ? string.Empty : AssetDatabase.GetAssetPath(scene);
        }

        private static SceneFlowEditorSceneLighting InspectLighting(Scene scene)
        {
            int lightCount = 0;
            int lightProbeGroupCount = 0;
            int reflectionProbeCount = 0;
            int rendererCount = 0;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                lightCount += root.GetComponentsInChildren<Light>(true).Length;
                lightProbeGroupCount += root.GetComponentsInChildren<LightProbeGroup>(true).Length;
                reflectionProbeCount += root.GetComponentsInChildren<ReflectionProbe>(true).Length;
                rendererCount += root.GetComponentsInChildren<Renderer>(true).Length;
            }

            Scene previousActive = SceneManager.GetActiveScene();
            bool switched = false;
            bool verified;
            bool hasSkybox = false;
            bool hasBakedLightingData = false;

            if (previousActive == scene)
            {
                verified = true;
            }
            else
            {
                // Skybox and baked lighting data are read through the active scene, so the inspected scene is
                // activated for the duration of the read and the previous active scene is restored afterwards.
                switched = SceneManager.SetActiveScene(scene);
                verified = switched;
            }

            try
            {
                if (verified)
                {
                    hasSkybox = RenderSettings.skybox != null;
                    LightmapData[] lightmaps = LightmapSettings.lightmaps;
                    hasBakedLightingData = Lightmapping.lightingDataAsset != null ||
                        (lightmaps != null && lightmaps.Length > 0);
                }
            }
            finally
            {
                if (switched && previousActive.IsValid() && previousActive.isLoaded &&
                    !SceneManager.SetActiveScene(previousActive))
                {
                    Log.Error(
                        "The editor validator could not restore the previously active scene '" +
                        previousActive.name + "'.");
                }
            }

            return new SceneFlowEditorSceneLighting(
                lightCount,
                lightProbeGroupCount,
                reflectionProbeCount,
                rendererCount,
                hasSkybox,
                hasBakedLightingData,
                verified);
        }
    }
}
