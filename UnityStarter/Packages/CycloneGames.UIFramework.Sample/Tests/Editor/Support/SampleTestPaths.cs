using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.UIFramework.Tests.Editor
{
    internal static class SampleTestPaths
    {
        internal const string SamplePackagePath =
            "Packages/com.cyclone-games.ui-framework.sample/package.json";
        internal const string FrameworkPackagePath =
            "Packages/com.cyclone-games.ui-framework/package.json";
        internal const string SamplePackageRoot =
            "Packages/com.cyclone-games.ui-framework.sample";

        internal static string ResolvePackageRoot()
        {
            UnityEditor.PackageManager.PackageInfo info =
                UnityEditor.PackageManager.PackageInfo.FindForAssetPath(
                    SamplePackagePath);
            if (info == null)
            {
                Assert.Fail("Sample package info is missing.");
            }

            return info.assetPath;
        }

        internal static string PhysicalRoot()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(SamplePackagePath);
            Assert.IsNotNull(info);
            return info.resolvedPath;
        }

        internal static T LoadAsset<T>(string relativePath)
            where T : UnityEngine.Object
        {
            string path = ResolvePackageRoot() + "/" + relativePath;
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                Assert.Fail("Missing sample asset: " + path);
            }

            return asset;
        }

        internal static T FindSceneComponent<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                T[] found = roots[index].GetComponentsInChildren<T>(true);
                if (found.Length > 0)
                {
                    if (found.Length != 1)
                    {
                        Assert.Fail(
                            "Expected one component of type "
                            + typeof(T).Name
                            + " but found "
                            + found.Length
                            + ".");
                    }

                    return found[0];
                }
            }

            return null;
        }

        internal static MonoBehaviour FindSceneComponentByTypeName(
            Scene scene,
            string fullTypeName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                MonoBehaviour[] behaviours =
                    roots[index].GetComponentsInChildren<MonoBehaviour>(true);
                for (int behaviourIndex = 0;
                     behaviourIndex < behaviours.Length;
                     behaviourIndex++)
                {
                    MonoBehaviour behaviour = behaviours[behaviourIndex];
                    if (behaviour != null
                        && string.Equals(
                            behaviour.GetType().FullName,
                            fullTypeName,
                            StringComparison.Ordinal))
                    {
                        return behaviour;
                    }
                }
            }

            return null;
        }

        internal static void AssertNoMissingScripts(GameObject root)
        {
            Transform[] transforms =
                root.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                int missing =
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                        transforms[index].gameObject);
                if (missing != 0)
                {
                    Assert.Fail(
                        "Missing scripts on '"
                        + transforms[index].name
                        + "': "
                        + missing);
                }
            }
        }
    }
}
