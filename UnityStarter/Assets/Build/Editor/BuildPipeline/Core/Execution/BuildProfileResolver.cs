using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace Build.Pipeline.Editor
{
    public static class BuildProfileResolver
    {
        public static BuildProfile ResolveInteractive()
        {
            if (Selection.activeObject is BuildProfile selected)
            {
                return selected;
            }

            return ResolveSingleProfile(
                "Select a Build Profile before running the command when the project contains multiple profiles.");
        }

        public static BuildProfile ResolveCommandLine(string profilePath)
        {
            if (string.IsNullOrWhiteSpace(profilePath))
            {
                return ResolveSingleProfile(
                    $"Pass {BuildCommandLineOptionNames.Profile} Assets/<path>/<profile>.asset " +
                    "when the project contains multiple build profiles.");
            }

            string normalized = profilePath.Replace('\\', '/').Trim();
            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal)
                || !normalized.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                throw new BuildFailedException(
                    $"Build profile must be a project-relative .asset path below Assets: '{profilePath}'.");
            }

            try
            {
                BuildPathPolicy.ValidatePortableProjectRelativePath(normalized, "Build profile");
            }
            catch (ArgumentException exception)
            {
                throw new BuildFailedException(
                    $"Build profile must be a portable project-relative .asset path below Assets: '{profilePath}'. " +
                    exception.Message);
            }

            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(normalized);
            if (profile == null)
            {
                throw new BuildFailedException($"Build Profile was not found at '{normalized}'.");
            }

            return profile;
        }

        private static BuildProfile ResolveSingleProfile(string multipleProfilesInstruction)
        {
            string[] paths = AssetDatabase.FindAssets("t:BuildProfile")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !string.IsNullOrEmpty(path))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            if (paths.Length == 0)
            {
                throw new BuildFailedException(
                    "No Build Profile was found. Create one with Assets/Create/CycloneGames/Build/Build Profile.");
            }

            if (paths.Length != 1)
            {
                throw new BuildFailedException(
                    $"Found {paths.Length} Build Profiles. {multipleProfilesInstruction}\n" +
                    string.Join("\n", paths.Select(path => "  - " + path)));
            }

            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(paths[0]);
            if (profile == null)
            {
                throw new BuildFailedException($"Failed to load Build Profile at '{paths[0]}'.");
            }

            return profile;
        }
    }
}
