using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Project-level diagnostics and explicit recovery UI for durable build workspace state.
    /// </summary>
    public sealed class BuildWorkspaceHealthWindow : EditorWindow
    {
        private const int MaximumDisplayedIssues = 64;

        private static readonly GUIContent RefreshContent =
            new GUIContent(
                "Refresh",
                "Inspect durable transaction evidence again without changing the workspace.");
        private static readonly GUIContent RefreshRunningContent =
            new GUIContent(
                "Refreshing...",
                "A workspace recovery operation is already running.");
        private static readonly GUIContent RecoverContent =
            new GUIContent(
                "Recover",
                "Recover the current recovery-required snapshot using its captured token.");
        private static readonly GUIContent RecoverRunningContent =
            new GUIContent(
                "Recovering...",
                "Workspace recovery is already running.");
        private static readonly GUIContent RecoverUnavailableContent =
            new GUIContent(
                "Recover",
                "Recovery is unavailable for the current snapshot.");
        private static readonly BuildInspectorCommand[]
            RecoverableCommands =
            {
                new BuildInspectorCommand(0, RefreshContent),
                new BuildInspectorCommand(
                    1,
                    RecoverContent,
                    role: BuildInspectorActionRole.Destructive)
            };
        private static readonly BuildInspectorCommand[]
            UnavailableCommands =
            {
                new BuildInspectorCommand(0, RefreshContent),
                new BuildInspectorCommand(
                    1,
                    RecoverUnavailableContent,
                    enabled: false,
                    role: BuildInspectorActionRole.Destructive)
            };
        private static readonly BuildInspectorCommand[]
            RunningCommands =
            {
                new BuildInspectorCommand(
                    0,
                    RefreshRunningContent,
                    enabled: false),
                new BuildInspectorCommand(
                    1,
                    RecoverRunningContent,
                    enabled: false,
                    role: BuildInspectorActionRole.Destructive)
            };

        private BuildWorkspaceSnapshot snapshot;
        private Vector2 windowScrollPosition;
        private string inspectionError;
        private string recoveryError;
        private bool snapshotIsStale;
        private bool recoveryIsRunning;
        private bool showStatus = true;
        private bool showIssues = true;
        private bool showActions = true;

        [MenuItem("Build/Pipeline/Workspace Health", priority = 5)]
        public static void ShowWindow()
        {
            BuildWorkspaceHealthWindow window = GetWindow<BuildWorkspaceHealthWindow>();
            window.titleContent = new GUIContent(
                "Build Workspace",
                "Inspect and recover durable build pipeline state.");
            window.minSize = new Vector2(520f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(
                "Build Workspace",
                "Inspect and recover durable build pipeline state.");
            minSize = new Vector2(520f, 360f);
            EditorApplication.projectChanged += HandleProjectChanged;
            RefreshSnapshot();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= HandleProjectChanged;
        }

        private void OnGUI()
        {
            using (BuildInspectorUi.BeginOuterContent())
            using (BuildInspectorUi.BeginResponsiveLabelWidth())
            {
                BuildInspectorUi.DrawInspectorTitle(
                    "Build Workspace Health",
                    "Inspect durable transaction evidence and recover interrupted build-owned state.",
                    BuildInspectorUi.SafetyColor,
                    GetOverallStatus());
                windowScrollPosition = EditorGUILayout.BeginScrollView(
                    windowScrollPosition);
                DrawStatusSection();
                EditorGUILayout.Space(6f);
                DrawIssuesSection();
                EditorGUILayout.Space(6f);
                DrawActionsSection();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawStatusSection()
        {
            BuildInspectorStatus status = GetOverallStatus();
            showStatus = BuildInspectorUi.DrawFoldoutHeader(
                "Workspace Status",
                showStatus,
                BuildInspectorUi.SafetyColor,
                status,
                "Current durable transaction evidence and recovery eligibility.");
            if (!showStatus)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (snapshot == null)
            {
                BuildInspectorUi.DrawNotice(
                    GetUnavailableSnapshotMessage(),
                    BuildInspectorTone.Error);
                BuildInspectorUi.EndPanel();
                return;
            }

            BuildInspectorUi.DrawStatusRow(
                "Health",
                GetStatusDisplayName(snapshot.Status),
                GetStatusTone(snapshot.Status),
                GetSnapshotSummary(snapshot));
            if (snapshotIsStale)
            {
                BuildInspectorUi.DrawNotice(
                    "Project state changed after this snapshot was captured. Refresh before recovery.",
                    BuildInspectorTone.Warning);
            }

            BuildInspectorUi.DrawMutedText(GetSnapshotSummary(snapshot));
            DrawReadOnlyValue("Snapshot Token", snapshot.Token);
            BuildInspectorUi.DrawStatusRow(
                "Can Recover",
                snapshot.CanRecover ? "Yes" : "No",
                snapshot.CanRecover
                    ? BuildInspectorTone.Info
                    : snapshot.Status == BuildWorkspaceHealthStatus.RecoveryRequired
                        ? BuildInspectorTone.Error
                        : BuildInspectorTone.Neutral);

            if (!string.IsNullOrWhiteSpace(inspectionError))
            {
                BuildInspectorUi.DrawNotice(
                    inspectionError,
                    BuildInspectorTone.Error);
            }

            if (!string.IsNullOrWhiteSpace(recoveryError))
            {
                BuildInspectorUi.DrawNotice(
                    recoveryError,
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawIssuesSection()
        {
            IReadOnlyList<BuildWorkspaceIssue> issues = snapshot?.Issues;
            int issueCount = issues?.Count ?? 0;
            showIssues = BuildInspectorUi.DrawFoldoutHeader(
                "Workspace Issues",
                showIssues,
                BuildInspectorUi.GetToneColor(GetIssuesTone(issues)),
                new BuildInspectorStatus(
                    GetIssuesTone(issues),
                    issueCount == 0
                        ? snapshot == null
                            ? "UNAVAILABLE"
                            : "CLEAR"
                        : issueCount + (issueCount == 1 ? " ISSUE" : " ISSUES")),
                "Blocking transaction evidence and bounded recovery diagnostics.");
            if (!showIssues)
            {
                return;
            }

            if (issues == null || issues.Count == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    snapshot == null
                        ? "Refresh the workspace snapshot to inspect transaction evidence."
                        : "No workspace issues were reported.");
                return;
            }

            int displayCount = Math.Min(issues.Count, MaximumDisplayedIssues);
            for (int index = 0; index < displayCount; index++)
            {
                BuildWorkspaceIssue issue = issues[index];
                if (issue == null)
                {
                    continue;
                }

                DrawIssue(issue);
                if (index + 1 < displayCount)
                {
                    EditorGUILayout.Space(4f);
                }
            }

            if (issues.Count > displayCount)
            {
                BuildInspectorUi.DrawNotice(
                    $"Only the first {MaximumDisplayedIssues} of {issues.Count} issues are displayed. "
                    + "Resolve the visible issues or inspect the build log for the complete bounded report.",
                    BuildInspectorTone.Warning);
            }
        }

        private void DrawIssue(BuildWorkspaceIssue issue)
        {
            string participant = string.IsNullOrWhiteSpace(issue.ParticipantId)
                ? "Workspace"
                : issue.ParticipantId;
            string title = string.IsNullOrWhiteSpace(issue.Title)
                ? "Build workspace issue"
                : issue.Title;
            BuildInspectorTone tone = GetIssueTone(issue.Severity);
            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                title,
                GetSeverityLabel(issue.Severity),
                tone);
            BuildInspectorUi.DrawStatusRow(
                "Participant",
                participant,
                BuildInspectorTone.Neutral);

            if (!string.IsNullOrWhiteSpace(issue.Message))
            {
                BuildInspectorUi.DrawMutedText(issue.Message);
            }

            DrawOptionalMetadata("Transaction", issue.TransactionId);
            DrawOptionalMetadata("Phase", issue.Phase);
            DrawOptionalMetadata("Required Target", issue.RequiredBuildTarget);
            if (!string.IsNullOrWhiteSpace(issue.EvidencePath))
            {
                DrawReadOnlyValue("Evidence", issue.EvidencePath);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawActionsSection()
        {
            bool editorIsBusy = IsEditorBusy();
            bool canRecover = snapshot != null
                && snapshot.Status == BuildWorkspaceHealthStatus.RecoveryRequired
                && snapshot.CanRecover
                && !snapshotIsStale
                && !editorIsBusy
                && !recoveryIsRunning
                && !string.IsNullOrWhiteSpace(snapshot.Token);
            showActions = BuildInspectorUi.DrawFoldoutHeader(
                "Recovery Actions",
                showActions,
                BuildInspectorUi.ActionColor,
                new BuildInspectorStatus(
                    canRecover
                        ? BuildInspectorTone.Warning
                        : BuildInspectorTone.Neutral,
                    canRecover ? "RECOVERY AVAILABLE" : "MAINTENANCE"),
                "Refresh evidence or explicitly recover the current recovery-required snapshot.");
            if (!showActions)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (editorIsBusy)
            {
                BuildInspectorUi.DrawNotice(
                    "Recovery is disabled while Unity is compiling, updating assets, entering Play Mode, "
                    + "or building a Player.",
                    BuildInspectorTone.Warning);
            }

            IReadOnlyList<BuildInspectorCommand> commands =
                recoveryIsRunning
                    ? RunningCommands
                    : canRecover
                        ? RecoverableCommands
                        : UnavailableCommands;
            int clicked = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (clicked == 0)
            {
                RefreshSnapshot();
            }
            else if (clicked == 1)
            {
                ConfirmAndRecover();
            }

            if (snapshot != null
                && snapshot.Status == BuildWorkspaceHealthStatus.RecoveryRequired
                && !snapshot.CanRecover)
            {
                BuildInspectorUi.DrawNotice(
                    "Automatic recovery is not authorized for this snapshot. Preserve the evidence and resolve "
                    + "the reported blocking issue; this window does not provide force recovery.",
                    BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private void ConfirmAndRecover()
        {
            if (snapshot == null || snapshotIsStale || string.IsNullOrWhiteSpace(snapshot.Token))
            {
                RefreshSnapshot();
                return;
            }

            string expectedToken = snapshot.Token;
            bool confirmed = EditorUtility.DisplayDialog(
                "Recover Build Workspace",
                "Recovery will use the durable transaction journals shown in this snapshot to restore or "
                + "finalize build-owned state. Unknown or changed evidence will remain untouched and cause "
                + "recovery to fail closed.\n\n"
                + $"Expected snapshot token:\n{expectedToken}\n\n"
                + "Continue with recovery?",
                "Recover",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            recoveryIsRunning = true;
            recoveryError = null;
            try
            {
                snapshot = BuildWorkspaceService.Recover(expectedToken);
                snapshotIsStale = false;
                inspectionError = null;
                if (snapshot == null)
                {
                    inspectionError =
                        "Recovery completed without returning a workspace health snapshot. Refresh before building.";
                }
            }
            catch (Exception exception)
            {
                recoveryError = "Build workspace recovery failed:\n" + exception.Message;
                Debug.LogException(exception);
                RefreshAfterRecoveryFailure();
            }
            finally
            {
                recoveryIsRunning = false;
                Repaint();
            }
        }

        private void RefreshSnapshot()
        {
            inspectionError = null;
            recoveryError = null;
            try
            {
                snapshot = BuildWorkspaceService.Inspect();
                snapshotIsStale = false;
                if (snapshot == null)
                {
                    inspectionError = "Workspace inspection returned no snapshot.";
                }
            }
            catch (Exception exception)
            {
                snapshot = null;
                snapshotIsStale = false;
                inspectionError = "Build workspace inspection failed:\n" + exception.Message;
                Debug.LogException(exception);
            }

            Repaint();
        }

        private void RefreshAfterRecoveryFailure()
        {
            try
            {
                snapshot = BuildWorkspaceService.Inspect();
                snapshotIsStale = false;
                if (snapshot == null)
                {
                    inspectionError = "Workspace inspection returned no snapshot after recovery failed.";
                }
            }
            catch (Exception exception)
            {
                snapshot = null;
                snapshotIsStale = false;
                inspectionError =
                    "Workspace inspection also failed after recovery failed:\n" + exception.Message;
                Debug.LogException(exception);
            }
        }

        private void HandleProjectChanged()
        {
            if (snapshot != null && !recoveryIsRunning)
            {
                snapshotIsStale = true;
                Repaint();
            }
        }

        private static string GetSnapshotSummary(BuildWorkspaceSnapshot value)
        {
            if (!string.IsNullOrWhiteSpace(value.Summary))
            {
                return value.Summary;
            }

            switch (value.Status)
            {
                case BuildWorkspaceHealthStatus.Clean:
                    return "The build workspace is clean.";
                case BuildWorkspaceHealthStatus.RecoveryRequired:
                    return "Durable build transaction state requires recovery before another build.";
                case BuildWorkspaceHealthStatus.Blocked:
                    return "The build workspace is blocked. Preserve the reported evidence and resolve the issue.";
                case BuildWorkspaceHealthStatus.Busy:
                    return "The build workspace is currently busy.";
                default:
                    return "The build workspace returned an unknown health status.";
            }
        }

        private BuildInspectorStatus GetOverallStatus()
        {
            if (snapshotIsStale)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Warning,
                    "STALE");
            }

            if (snapshot == null)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "UNAVAILABLE",
                    GetUnavailableSnapshotMessage());
            }

            switch (snapshot.Status)
            {
                case BuildWorkspaceHealthStatus.Clean:
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Ready,
                        "CLEAN");
                case BuildWorkspaceHealthStatus.RecoveryRequired:
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        "RECOVERY");
                case BuildWorkspaceHealthStatus.Busy:
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Busy,
                        "BUSY");
                default:
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Error,
                        "BLOCKED");
            }
        }

        private static BuildInspectorTone GetStatusTone(
            BuildWorkspaceHealthStatus status)
        {
            switch (status)
            {
                case BuildWorkspaceHealthStatus.Clean:
                    return BuildInspectorTone.Ready;
                case BuildWorkspaceHealthStatus.RecoveryRequired:
                case BuildWorkspaceHealthStatus.Busy:
                    return BuildInspectorTone.Warning;
                default:
                    return BuildInspectorTone.Error;
            }
        }

        private static string GetStatusDisplayName(
            BuildWorkspaceHealthStatus status)
        {
            switch (status)
            {
                case BuildWorkspaceHealthStatus.Clean:
                    return "Clean";
                case BuildWorkspaceHealthStatus.RecoveryRequired:
                    return "Recovery Required";
                case BuildWorkspaceHealthStatus.Busy:
                    return "Busy";
                default:
                    return "Blocked";
            }
        }

        private static BuildInspectorTone GetIssuesTone(
            IReadOnlyList<BuildWorkspaceIssue> issues)
        {
            if (issues == null)
            {
                return BuildInspectorTone.Error;
            }

            if (issues.Count == 0)
            {
                return BuildInspectorTone.Ready;
            }

            BuildInspectorTone tone = BuildInspectorTone.Info;
            for (int index = 0; index < issues.Count; index++)
            {
                BuildWorkspaceIssue issue = issues[index];
                if (issue == null)
                {
                    continue;
                }

                BuildInspectorTone issueTone =
                    GetIssueTone(issue.Severity);
                if (issueTone == BuildInspectorTone.Error)
                {
                    return BuildInspectorTone.Error;
                }

                if (issueTone == BuildInspectorTone.Warning)
                {
                    tone = BuildInspectorTone.Warning;
                }
            }

            return tone;
        }

        private static BuildInspectorTone GetIssueTone(
            BuildWorkspaceIssueSeverity severity)
        {
            switch (severity)
            {
                case BuildWorkspaceIssueSeverity.Info:
                    return BuildInspectorTone.Info;
                case BuildWorkspaceIssueSeverity.Warning:
                    return BuildInspectorTone.Warning;
                default:
                    return BuildInspectorTone.Error;
            }
        }

        private string GetUnavailableSnapshotMessage()
        {
            if (!string.IsNullOrWhiteSpace(recoveryError)
                && !string.IsNullOrWhiteSpace(inspectionError))
            {
                return recoveryError + "\n\n" + inspectionError;
            }

            if (!string.IsNullOrWhiteSpace(recoveryError))
            {
                return recoveryError;
            }

            return string.IsNullOrWhiteSpace(inspectionError)
                ? "No workspace health snapshot is available."
                : inspectionError;
        }

        private static string GetSeverityLabel(BuildWorkspaceIssueSeverity severity)
        {
            switch (severity)
            {
                case BuildWorkspaceIssueSeverity.Info:
                    return "INFO";
                case BuildWorkspaceIssueSeverity.Warning:
                    return "WARNING";
                case BuildWorkspaceIssueSeverity.Error:
                default:
                    return "ERROR";
            }
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isCompiling
                || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode
                || UnityEditor.BuildPipeline.isBuildingPlayer;
        }

        private static void DrawOptionalMetadata(string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                BuildInspectorUi.DrawStatusRow(
                    label,
                    value,
                    BuildInspectorTone.Neutral);
            }
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(label);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.textField,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
            EditorGUILayout.EndHorizontal();
        }

    }
}
