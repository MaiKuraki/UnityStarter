using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor.Integrations.AtlasPipeline
{
    [CustomEditor(typeof(CycloneGamesAtlasPipelineBuildConfiguration))]
    public sealed class CycloneGamesAtlasPipelineBuildConfigurationEditor :
        UnityEditor.Editor
    {
        private SerializedProperty mode;
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();
        private bool showConfiguration = true;

        private void OnEnable()
        {
            mode = serializedObject.FindProperty("mode");
            wiring.Bind((ScriptableObject)target);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            string projectRoot = GetProjectRoot();
            bool contractResolved =
                AtlasPipelineBuildApi.Instance.TryGetProjectPaths(
                    out string settingsAssetPath,
                    out string manifestAssetPath,
                    out string contractFailure);
            string settingsPath = string.IsNullOrWhiteSpace(settingsAssetPath)
                ? string.Empty
                : ResolveProjectPath(projectRoot, settingsAssetPath);
            string manifestPath = string.IsNullOrWhiteSpace(manifestAssetPath)
                ? string.Empty
                : ResolveProjectPath(projectRoot, manifestAssetPath);
            bool settingsExist =
                settingsPath.Length > 0 && File.Exists(settingsPath);
            bool manifestExists =
                manifestPath.Length > 0 && File.Exists(manifestPath);
            AtlasPipelineBuildMode buildMode =
                (AtlasPipelineBuildMode)mode.enumValueIndex;

            BuildInspectorStatus status = ResolveStatus(
                buildMode,
                contractResolved,
                settingsExist,
                manifestExists);
            BuildInspectorUi.DrawInspectorTitle(
                "CycloneGames Atlas Pipeline",
                $"{FormatMode(buildMode)}  •  "
                + (!contractResolved
                    ? "Package resolution required"
                    : manifestExists
                        ? "Manifest available"
                        : settingsExist
                            ? "Manifest required"
                            : "Settings required"),
                BuildInspectorUi.ContentColor,
                status);
            wiring.Draw();

            DrawConfigurationSection(buildMode);
            DrawProjectAssetsSection(
                buildMode,
                contractResolved,
                contractFailure,
                settingsExist,
                manifestExists,
                settingsAssetPath,
                manifestAssetPath);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawConfigurationSection(AtlasPipelineBuildMode buildMode)
        {
            showConfiguration = BuildInspectorUi.DrawFoldoutHeader(
                "Processing Mode",
                showConfiguration,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    buildMode == AtlasPipelineBuildMode.Disabled
                        ? BuildInspectorTone.Disabled
                        : BuildInspectorTone.Info,
                    FormatMode(buildMode)),
                "Controls whether this invocation validates only, generates atlases, or remains inactive.");
            if (!showConfiguration)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                mode,
                new GUIContent(
                    "Mode",
                    "Disabled is a no-op. ValidateOnly never writes files. Generate validates the committed manifest, then regenerates atlases before content."));

            switch (buildMode)
            {
                case AtlasPipelineBuildMode.Disabled:
                    BuildInspectorUi.DrawNotice(
                        "The invocation is intentionally inactive. Enable ValidateOnly after committing a generated manifest, or Generate when this build must create atlas outputs.",
                        BuildInspectorTone.Info);
                    break;
                case AtlasPipelineBuildMode.ValidateOnly:
                    BuildInspectorUi.DrawNotice(
                        "The step validates Atlas rules and manifest drift. It never generates or changes files, so the atlas outputs must already exist on the build agent.",
                        BuildInspectorTone.Info);
                    break;
                case AtlasPipelineBuildMode.Generate:
                    BuildInspectorUi.DrawNotice(
                        "The step requires a committed manifest that matches the project, then regenerates missing or stale atlas outputs before asset-content.",
                        BuildInspectorTone.Ready);
                    break;
            }

            BuildInspectorUi.EndPanel();
        }

        private static void DrawProjectAssetsSection(
            AtlasPipelineBuildMode buildMode,
            bool contractResolved,
            string contractFailure,
            bool settingsExist,
            bool manifestExists,
            string settingsAssetPath,
            string manifestAssetPath)
        {
            BuildInspectorUi.DrawSubsectionLabel("Atlas Project Assets");
            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                "API",
                contractResolved ? "RESOLVED" : "UNAVAILABLE",
                contractResolved
                    ? BuildInspectorTone.Ready
                    : buildMode == AtlasPipelineBuildMode.Disabled
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Error);
            if (!contractResolved)
            {
                DrawReadOnlyValue("<reflection contract unavailable>", false);
                if (buildMode != AtlasPipelineBuildMode.Disabled)
                {
                    BuildInspectorUi.DrawNotice(
                        contractFailure,
                        BuildInspectorTone.Error);
                }
            }

            BuildInspectorUi.DrawStatusRow(
                "Settings",
                settingsExist ? "FOUND" : "MISSING",
                settingsExist
                    ? BuildInspectorTone.Ready
                    : buildMode == AtlasPipelineBuildMode.Disabled
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Error);
            DrawReadOnlyValue(
                settingsAssetPath,
                settingsExist);
            BuildInspectorUi.DrawStatusRow(
                "Manifest",
                manifestExists ? "FOUND" : "MISSING",
                manifestExists
                    ? BuildInspectorTone.Ready
                    : buildMode == AtlasPipelineBuildMode.Disabled
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Error);
            DrawReadOnlyValue(
                manifestAssetPath,
                manifestExists);

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Copy Settings", "Copy the project-relative settings asset path."),
                    enabled: !string.IsNullOrWhiteSpace(settingsAssetPath)),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Copy Manifest", "Copy the project-relative manifest path."),
                    enabled: !string.IsNullOrWhiteSpace(manifestAssetPath))
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (command == 0)
            {
                EditorGUIUtility.systemCopyBuffer = settingsAssetPath;
            }
            else if (command == 1)
            {
                EditorGUIUtility.systemCopyBuffer = manifestAssetPath;
            }

            if (contractResolved
                && buildMode != AtlasPipelineBuildMode.Disabled
                && !settingsExist
                && !manifestExists)
            {
                BuildInspectorUi.DrawNotice(
                    "Create and commit Atlas Pipeline settings before enabling this step.",
                    BuildInspectorTone.Error);
            }
            else if (contractResolved
                     && buildMode != AtlasPipelineBuildMode.Disabled
                     && manifestExists == false)
            {
                BuildInspectorUi.DrawNotice(
                    "Regenerate atlases locally and commit the manifest before running Generate or ValidateOnly in CI.",
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private static BuildInspectorStatus ResolveStatus(
            AtlasPipelineBuildMode buildMode,
            bool contractResolved,
            bool settingsExist,
            bool manifestExists)
        {
            if (buildMode == AtlasPipelineBuildMode.Disabled)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Disabled,
                    "DISABLED");
            }

            if (!contractResolved)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "NO PACKAGE");
            }

            if (!settingsExist)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "NO SETTINGS");
            }

            if (!manifestExists)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "NO MANIFEST");
            }

            return new BuildInspectorStatus(
                BuildInspectorTone.Ready,
                buildMode == AtlasPipelineBuildMode.Generate
                    ? "GENERATE"
                    : "VALIDATE");
        }

        private static string FormatMode(AtlasPipelineBuildMode buildMode)
        {
            switch (buildMode)
            {
                case AtlasPipelineBuildMode.Disabled:
                    return "Disabled";
                case AtlasPipelineBuildMode.ValidateOnly:
                    return "Validate Only";
                case AtlasPipelineBuildMode.Generate:
                    return "Generate";
                default:
                    return "<invalid>";
            }
        }

        private static void DrawReadOnlyValue(string value, bool exists)
        {
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                exists ? EditorStyles.label : EditorStyles.miniLabel,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private static string ResolveProjectPath(
            string projectRoot,
            string projectRelativePath)
        {
            return Path.GetFullPath(Path.Combine(
                projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }
    }
}
