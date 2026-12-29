using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace CycloneGames.SceneManagement.Sample.Editor
{
    /// <summary>
    /// Fails a Player build that would carry sample content. The sample assembly is Editor only, so a sample
    /// scene in the build settings or a scene that references a sample script cannot produce a working Player.
    /// </summary>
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
                "Sample package content must not be included in runtime Player builds. Remove the sample package " +
                "or disable its scenes:\n" + string.Join("\n", violations));
        }

        public static List<string> FindBuildViolations()
        {
            string root = ResolvePackageRootPath();
            var violations = new List<string>();
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            for (int index = 0; index < scenes.Length; index++)
            {
                if (scenes[index] == null || !scenes[index].enabled || string.IsNullOrEmpty(scenes[index].path))
                {
                    continue;
                }

                string scenePath = scenes[index].path.Replace('\\', '/');
                if (IsUnderRoot(scenePath, root))
                {
                    violations.Add("Scene is inside the sample package: " + scenePath);
                    continue;
                }

                string[] dependencies = AssetDatabase.GetDependencies(scenePath, true);
                for (int depIndex = 0; depIndex < dependencies.Length; depIndex++)
                {
                    string dependency = dependencies[depIndex].Replace('\\', '/');
                    if (dependency.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && IsUnderRoot(dependency, root))
                    {
                        violations.Add("Scene '" + scenePath + "' references sample script: " + dependency);
                        break;
                    }
                }
            }

            return violations;
        }

        public static string ResolvePackageRootPath()
        {
            UnityEditor.PackageManager.PackageInfo package =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SamplePlayerBuildGuard).Assembly);
            if (package == null || string.IsNullOrEmpty(package.assetPath))
            {
                throw new BuildFailedException(
                    "Could not resolve the scene management sample package for build validation.");
            }

            return package.assetPath.Replace('\\', '/').TrimEnd('/');
        }

        private static bool IsUnderRoot(string assetPath, string normalizedRoot)
        {
            return assetPath.StartsWith(normalizedRoot + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
