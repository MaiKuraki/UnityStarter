using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(DataTableValidationConfiguration))]
    public sealed class DataTableValidationConfigurationEditor : UnityEditor.Editor
    {
        private const string WindowsExtension = ".bat";
        private const string UnixExtension = ".sh";
        private const string DefaultProfile = "client";
        private const int DefaultTimeoutSeconds = 600;

        private SerializedProperty profile;
        private SerializedProperty launcherRelativePath;
        private SerializedProperty timeoutSeconds;

        private bool showLauncher = true;
        private bool showOptions = true;
        private bool showResolvedPaths;
        private bool showValidation = true;

        private string pendingRevealPath;
        private bool revealPending;

        private void OnEnable()
        {
            profile = serializedObject.FindProperty("profile");
            launcherRelativePath = serializedObject.FindProperty("launcherRelativePath");
            timeoutSeconds = serializedObject.FindProperty("timeoutSeconds");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            string projectRoot = GetProjectRoot();
            string relative = ResolveRelativePath();
            string effectiveProfile = ResolveProfile();
            int effectiveTimeout = ResolveTimeoutSeconds();
            LauncherResolution windows =
                ResolveLauncher(projectRoot, relative, WindowsExtension);
            LauncherResolution unix =
                ResolveLauncher(projectRoot, relative, UnixExtension);
            bool windowsHost = Path.DirectorySeparatorChar == '\\';
            LauncherResolution current = windowsHost ? windows : unix;
            LauncherResolution other = windowsHost ? unix : windows;

            var errors = new List<string>();
            var warnings = new List<string>();
            ValidateInputs(errors);
            if (!current.Found)
            {
                errors.Add("The current platform launcher cannot be resolved.");
            }

            if (!other.Found)
            {
                warnings.Add(
                    $"The {other.DisplayName} launcher is missing. Builds on that host will fail preflight.");
            }

            if (!string.IsNullOrEmpty(current.ResolveError))
            {
                errors.Add(current.ResolveError);
            }

            if (!string.IsNullOrEmpty(other.ResolveError)
                && !string.Equals(
                    other.ResolveError,
                    current.ResolveError,
                    StringComparison.Ordinal))
            {
                warnings.Add(other.ResolveError);
            }

            BuildInspectorStatus overallStatus = errors.Count > 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "BLOCKED")
                : warnings.Count > 0
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        "CURRENT READY")
                    : new BuildInspectorStatus(
                        BuildInspectorTone.Ready,
                        "READY");

            int foundCount = (windows.Found ? 1 : 0) + (unix.Found ? 1 : 0);
            BuildInspectorUi.DrawInspectorTitle(
                "DataTable Validation",
                $"Profile: {effectiveProfile}  •  {foundCount}/2 launchers resolved",
                BuildInspectorUi.ContentColor,
                overallStatus);

            DrawLauncherSection();
            DrawOptionsSection(effectiveProfile, effectiveTimeout);
            DrawResolvedPathsSection(windows, unix, windowsHost);
            DrawValidationSection(
                current,
                effectiveProfile,
                effectiveTimeout,
                errors,
                warnings);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawLauncherSection()
        {
            bool usesDefault =
                string.IsNullOrWhiteSpace(launcherRelativePath.stringValue);
            showLauncher = BuildInspectorUi.DrawFoldoutHeader(
                "Pipeline Launcher",
                showLauncher,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    usesDefault ? BuildInspectorTone.Info : BuildInspectorTone.Ready,
                    usesDefault ? "DEFAULT" : "OVERRIDE"),
                "Project-relative launcher without the .bat or .sh extension.");
            if (!showLauncher)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                launcherRelativePath,
                new GUIContent(
                    "Launcher Path",
                    "Relative to the Unity project root. Omit the platform extension."));

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Browse", "Select the DataTable pipeline launcher.")),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Reset Default", "Restore the repository default launcher."),
                    enabled: !usesDefault)
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (command == 0)
            {
                EditorApplication.delayCall += BrowseLauncher;
            }
            else if (command == 1)
            {
                launcherRelativePath.stringValue = string.Empty;
            }

            BuildInspectorUi.DrawMutedText(
                usesDefault
                    ? "Using the default launcher. An explicit path is only needed for a different repository layout."
                    : "The Build step appends .bat on Windows and .sh on macOS/Linux.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawOptionsSection(string effectiveProfile, int effectiveTimeout)
        {
            showOptions = BuildInspectorUi.DrawFoldoutHeader(
                "Validation Options",
                showOptions,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    effectiveProfile.ToUpperInvariant()));
            if (!showOptions)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawResponsivePropertyField(
                profile,
                new GUIContent(
                    "Pipeline Profile",
                    "Profile passed to pipeline check --profile. Empty uses client."));
            BuildInspectorUi.DrawResponsivePropertyField(
                timeoutSeconds,
                new GUIContent(
                    "Timeout Seconds",
                    "Maximum runtime for the DataTable check. Values below one use 600 seconds."));
            BuildInspectorUi.DrawMutedText(
                $"Effective command: check --profile {effectiveProfile}  •  timeout {effectiveTimeout}s");
            BuildInspectorUi.EndPanel();
        }

        private void DrawResolvedPathsSection(
            LauncherResolution windows,
            LauncherResolution unix,
            bool windowsHost)
        {
            int foundCount = (windows.Found ? 1 : 0) + (unix.Found ? 1 : 0);
            showResolvedPaths = BuildInspectorUi.DrawFoldoutHeader(
                "Resolved Paths",
                showResolvedPaths,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    foundCount == 2
                        ? BuildInspectorTone.Ready
                        : foundCount == 1
                            ? BuildInspectorTone.Warning
                            : BuildInspectorTone.Error,
                    $"{foundCount}/2 FOUND"),
                "Read-only diagnostics. These absolute paths are never serialized.");
            if (!showResolvedPaths)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawLauncherResolution(
                windowsHost ? "Windows launcher (current)" : "Windows launcher",
                windows);
            DrawLauncherResolution(
                windowsHost ? "macOS / Linux launcher" : "macOS / Linux launcher (current)",
                unix);

            BuildInspectorUi.DrawSubsectionLabel("Execution Preview");
            LauncherResolution current = windowsHost ? windows : unix;
            string preview = current.AbsolutePath == null
                ? "<unresolved>"
                : $"\"{current.AbsolutePath}\" check --profile {ResolveProfile()}";
            DrawReadOnlyValue("Command", preview);
            BuildInspectorUi.EndPanel();
        }

        private void DrawLauncherResolution(
            string displayName,
            LauncherResolution resolution)
        {
            BuildInspectorUi.DrawSubsectionLabel(displayName);
            BuildInspectorUi.DrawStatusRow(
                "Executable",
                resolution.Found ? "FOUND" : "MISSING",
                resolution.Found
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Error);
            DrawReadOnlyValue("Project-relative", resolution.RelativePath);
            DrawReadOnlyValue("Absolute", resolution.AbsolutePath ?? "<unresolved>");

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Copy Relative", "Copy the platform-neutral project-relative path.")),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Copy Absolute", "Copy the resolved absolute diagnostic path."),
                    enabled: resolution.AbsolutePath != null),
                new BuildInspectorCommand(
                    2,
                    new GUIContent("Reveal", "Reveal the launcher in the file browser."),
                    enabled: resolution.Found)
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 3,
                minimumCellWidth: 92f);
            if (command == 0)
            {
                EditorGUIUtility.systemCopyBuffer = resolution.RelativePath;
            }
            else if (command == 1 && resolution.AbsolutePath != null)
            {
                EditorGUIUtility.systemCopyBuffer = resolution.AbsolutePath;
            }
            else if (command == 2 && resolution.Found)
            {
                QueueReveal(resolution.AbsolutePath);
            }

            if (!string.IsNullOrEmpty(resolution.ResolveError))
            {
                BuildInspectorUi.DrawNotice(
                    resolution.ResolveError,
                    BuildInspectorTone.Error);
            }
        }

        private void DrawValidationSection(
            LauncherResolution current,
            string effectiveProfile,
            int effectiveTimeout,
            IReadOnlyList<string> errors,
            IReadOnlyList<string> warnings)
        {
            int issueCount = errors.Count + warnings.Count;
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                errors.Count > 0
                    ? BuildInspectorUi.HotUpdateColor
                    : BuildInspectorUi.SafetyColor,
                new BuildInspectorStatus(
                    errors.Count > 0
                        ? BuildInspectorTone.Error
                        : warnings.Count > 0
                            ? BuildInspectorTone.Warning
                            : BuildInspectorTone.Ready,
                    issueCount == 0
                        ? "READY"
                        : $"{issueCount} ISSUE{(issueCount == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                "Current Host",
                current.DisplayName,
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawStatusRow(
                "Launcher",
                current.Found ? "Resolved" : "Missing",
                current.Found
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Error);
            BuildInspectorUi.DrawStatusRow(
                "Profile",
                effectiveProfile,
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawStatusRow(
                "Timeout",
                $"{effectiveTimeout}s",
                BuildInspectorTone.Info);

            for (int index = 0; index < errors.Count; index++)
            {
                BuildInspectorUi.DrawNotice(
                    errors[index],
                    BuildInspectorTone.Error);
            }

            for (int index = 0; index < warnings.Count; index++)
            {
                BuildInspectorUi.DrawNotice(
                    warnings[index],
                    BuildInspectorTone.Warning);
            }

            if (issueCount == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "The current platform launcher resolves and the cross-platform launcher is available. " +
                    "Build preflight will execute the pipeline check before dependent content and Player steps.");
            }

            BuildInspectorUi.EndPanel();
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private void ValidateInputs(ICollection<string> errors)
        {
            string configured = launcherRelativePath.stringValue?.Trim() ?? string.Empty;
            if (Path.IsPathRooted(configured))
            {
                errors.Add("Launcher Path must be project-relative, not an absolute path.");
            }

            string extension = Path.GetExtension(configured);
            if (!string.IsNullOrEmpty(extension)
                && (extension.Equals(WindowsExtension, StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(UnixExtension, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("Launcher Path must omit the .bat or .sh extension.");
            }

            if (timeoutSeconds.intValue > int.MaxValue / 1000)
            {
                errors.Add("Timeout Seconds is too large for the process timeout millisecond conversion.");
            }
        }

        private string ResolveProfile()
        {
            return string.IsNullOrWhiteSpace(profile.stringValue)
                ? DefaultProfile
                : profile.stringValue.Trim();
        }

        private int ResolveTimeoutSeconds()
        {
            return timeoutSeconds.intValue > 0
                ? timeoutSeconds.intValue
                : DefaultTimeoutSeconds;
        }

        private string ResolveRelativePath()
        {
            string configured = launcherRelativePath.stringValue?.Trim();
            return (string.IsNullOrEmpty(configured)
                    ? DataTableValidationConfiguration.DefaultLauncherRelativePath
                    : configured)
                .Replace('\\', '/');
        }

        private static LauncherResolution ResolveLauncher(
            string projectRoot,
            string relative,
            string extension)
        {
            string platform = extension == WindowsExtension
                ? "Windows launcher"
                : "macOS / Linux launcher";
            string relativeWithExtension = relative + extension;
            try
            {
                string absolute = Path.GetFullPath(
                    Path.Combine(projectRoot, relativeWithExtension));
                return new LauncherResolution(
                    platform,
                    relativeWithExtension,
                    absolute,
                    File.Exists(absolute),
                    null);
            }
            catch (Exception exception)
            {
                return new LauncherResolution(
                    platform,
                    relativeWithExtension,
                    null,
                    false,
                    $"{platform} path is invalid: {exception.Message}");
            }
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        private void BrowseLauncher()
        {
            string projectRoot = GetProjectRoot();
            LauncherResolution current = ResolveLauncher(
                projectRoot,
                ResolveRelativePath(),
                CurrentPlatformExtension());
            string directory = current.AbsolutePath == null
                ? null
                : Path.GetDirectoryName(current.AbsolutePath);
            string initial = !string.IsNullOrEmpty(directory) && Directory.Exists(directory)
                ? directory
                : projectRoot;

            string picked = EditorUtility.OpenFilePanel(
                "Select DataTable pipeline launcher",
                initial,
                "bat,sh");
            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            string extension = Path.GetExtension(picked);
            if (!extension.Equals(WindowsExtension, StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(UnixExtension, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Launcher",
                    "Select gen_code_bin_to_project_lazyload.bat or .sh.",
                    "OK");
                return;
            }

            string relative = Path.GetRelativePath(
                    projectRoot,
                    Path.GetFullPath(picked))
                .Replace('\\', '/');
            if (Path.IsPathRooted(relative))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Launcher",
                    "The selected launcher must be reachable through a project-relative path.",
                    "OK");
                return;
            }

            launcherRelativePath.stringValue = relative.Substring(
                0,
                relative.Length - extension.Length);
        }

        private void QueueReveal(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
            {
                return;
            }

            pendingRevealPath = absolutePath;
            if (!revealPending)
            {
                revealPending = true;
                EditorApplication.delayCall += RevealPendingPath;
            }
        }

        private void RevealPendingPath()
        {
            revealPending = false;
            string path = pendingRevealPath;
            pendingRevealPath = null;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                EditorUtility.RevealInFinder(path);
            }
        }

        private static string CurrentPlatformExtension()
        {
            return Path.DirectorySeparatorChar == '\\'
                ? WindowsExtension
                : UnixExtension;
        }

        private readonly struct LauncherResolution
        {
            internal LauncherResolution(
                string displayName,
                string relativePath,
                string absolutePath,
                bool found,
                string resolveError)
            {
                DisplayName = displayName;
                RelativePath = relativePath;
                AbsolutePath = absolutePath;
                Found = found;
                ResolveError = resolveError;
            }

            internal string DisplayName { get; }
            internal string RelativePath { get; }
            internal string AbsolutePath { get; }
            internal bool Found { get; }
            internal string ResolveError { get; }
        }
    }
}
