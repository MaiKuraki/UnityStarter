using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace CycloneGames.UIFramework.Sample.Editor
{
    public sealed class SamplePlayerBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            List<string> violations = FindBuildViolations();
            if (violations.Count == 0)
            {
                return;
            }

            throw new BuildFailedException(
                "Sample package content must not be included in runtime Player builds. Remove the sample package or disable its scenes:\n" +
                string.Join("\n", violations));
        }

        public static List<string> FindBuildViolations()
        {
            string packageRoot = ResolvePackageRootPath();
            var violations = FindBuildSceneViolations(packageRoot);
            violations.AddRange(FindResourceAssetViolations(packageRoot));
            return violations;
        }

        public static List<string> FindBuildSceneViolations(string packageRootPath)
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            var scenePaths = new List<string>(scenes.Length);
            for (int index = 0; index < scenes.Length; index++)
            {
                if (scenes[index] != null && scenes[index].enabled &&
                    !string.IsNullOrEmpty(scenes[index].path))
                {
                    scenePaths.Add(scenes[index].path);
                }
            }

            return FindSceneViolations(scenePaths, packageRootPath);
        }

        public static List<string> FindSceneViolations(
            IReadOnlyList<string> sceneAssetPaths,
            string packageRootPath)
        {
            var violations = new List<string>();
            if (sceneAssetPaths == null || string.IsNullOrEmpty(packageRootPath))
            {
                return violations;
            }

            string normalizedRoot = packageRootPath.Replace('\\', '/').TrimEnd('/');
            for (int index = 0; index < sceneAssetPaths.Count; index++)
            {
                string scenePath = sceneAssetPaths[index];
                if (string.IsNullOrEmpty(scenePath))
                {
                    continue;
                }

                string normalizedScene = scenePath.Replace('\\', '/');
                if (IsUnderRoot(normalizedScene, normalizedRoot))
                {
                    violations.Add("Scene is inside the sample package: " + normalizedScene);
                    continue;
                }

                string[] dependencies = AssetDatabase.GetDependencies(normalizedScene, true);
                for (int depIndex = 0; depIndex < dependencies.Length; depIndex++)
                {
                    string dependency = dependencies[depIndex].Replace('\\', '/');
                    if (dependency.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                        IsUnderRoot(dependency, normalizedRoot))
                    {
                        violations.Add(
                            "Scene '" + normalizedScene +
                            "' references sample script: " + dependency);
                        break;
                    }
                }
            }

            return violations;
        }

        public static List<string> FindResourceAssetViolations(string packageRootPath)
        {
            var violations = new List<string>();
            if (string.IsNullOrEmpty(packageRootPath))
            {
                return violations;
            }

            string normalizedRoot = packageRootPath.Replace('\\', '/').TrimEnd('/');
            string[] allPaths = AssetDatabase.GetAllAssetPaths();
            for (int index = 0; index < allPaths.Length; index++)
            {
                string path = allPaths[index];
                if (!IsUnderRoot(path, normalizedRoot) ||
                    path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase) ||
                    AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                if (path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    violations.Add("Sample package contains Resources asset that would be bundled into Player builds: " + path);
                }
            }

            return violations;
        }

        public static string ResolvePackageRootPath()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SamplePlayerBuildGuard).Assembly);
            if (package == null || string.IsNullOrEmpty(package.assetPath))
            {
                throw new BuildFailedException("Could not resolve the UIFramework sample package for build validation.");
            }

            return package.assetPath.Replace('\\', '/').TrimEnd('/');
        }

        private static bool IsUnderRoot(string assetPath, string normalizedRoot)
        {
            return assetPath.StartsWith(normalizedRoot + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
