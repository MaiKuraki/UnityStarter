using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Handles = UnityEditor.Handles;

namespace Build.Pipeline.Editor
{
    public sealed partial class BuildProfileEditor
    {
        private static readonly BuildRecipePreset[] RecipePresetOrder =
        {
            BuildRecipePreset.PlayerOnly,
            BuildRecipePreset.PlayerWithContent,
            BuildRecipePreset.PlayerWithDependencies,
            BuildRecipePreset.ContentOnly,
            BuildRecipePreset.ContentWithHotUpdate,
            BuildRecipePreset.HotUpdateOnly
        };

        private static readonly BuildRecipePreset[] FocusedPresetOrder =
        {
            BuildRecipePreset.HotUpdateOnly,
            BuildRecipePreset.ContentOnly,
            BuildRecipePreset.ContentWithHotUpdate
        };

        private static GUIStyle executionStepIndexStyle;
        private static GUIStyle executionStepRoleStyle;
        private static readonly Vector3[] ExecutionArrowPoints =
            new Vector3[3];

        private bool TryGetRecipeBudgetViolation(out string violation)
        {
            if (recipeInvocations == null)
            {
                violation = "Build Profile is missing its serialized recipe collection.";
                return true;
            }

            int invocationCount = recipeInvocations.arraySize;
            if (invocationCount > BuildPipelineBudgets.MaximumInvocationCount)
            {
                violation =
                    $"Build Recipe contains {invocationCount} invocations and exceeds the " +
                    $"{BuildPipelineBudgets.MaximumInvocationCount}-invocation safety budget.";
                return true;
            }

            int dependencyCount = 0;
            for (int invocationIndex = 0;
                 invocationIndex < invocationCount;
                 invocationIndex++)
            {
                SerializedProperty invocation =
                    recipeInvocations.GetArrayElementAtIndex(invocationIndex);
                SerializedProperty dependencies =
                    invocation.FindPropertyRelative("dependencies");
                if (dependencies == null)
                {
                    violation =
                        $"Build Recipe invocation at index {invocationIndex} is missing its dependency collection.";
                    return true;
                }

                int invocationDependencyCount = dependencies.arraySize;
                if (invocationDependencyCount
                    > BuildPipelineBudgets.MaximumDependencyEdgeCount - dependencyCount)
                {
                    violation =
                        $"Build Recipe exceeds the {BuildPipelineBudgets.MaximumDependencyEdgeCount}-edge dependency safety budget.";
                    return true;
                }

                dependencyCount += invocationDependencyCount;
            }

            violation = string.Empty;
            return false;
        }

        private void DrawRecipeBudgetRecovery(string violation)
        {
            BuildInspectorUi.DrawInspectorTitle(
                "Build Profile Recovery",
                "The serialized recipe exceeds the bounded Inspector contract.",
                BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(BuildInspectorTone.Error, "BLOCKED"));
            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawNotice(
                violation +
                " The Inspector will not materialize, analyze, or draw an unbounded graph. " +
                "Restore a valid version-controlled profile or explicitly replace this recipe.",
                BuildInspectorTone.Error);

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent(
                        "Replace Recipe with Player Only",
                        "Discard the oversized recipe graph after explicit confirmation. Configuration assets are not deleted."),
                    role: BuildInspectorActionRole.Destructive)
            };
            if (BuildInspectorUi.DrawCommandGrid(commands, maximumColumns: 1) != 0)
            {
                BuildInspectorUi.EndPanel();
                return;
            }

            BuildInspectorUi.EndPanel();

            bool confirmed = EditorUtility.DisplayDialog(
                "Replace Oversized Build Recipe",
                "This removes every current recipe invocation and dependency from this Build Profile, " +
                "then creates one enabled Player invocation. Configuration assets are not deleted. " +
                "This operation supports Undo.",
                "Replace Recipe",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            Undo.RecordObject(target, "Replace Oversized Build Recipe");
            recipeInvocations.arraySize = 1;
            SerializedProperty invocation =
                recipeInvocations.GetArrayElementAtIndex(0);
            invocation.FindPropertyRelative("enabled").boolValue = true;
            invocation.FindPropertyRelative("invocationId").stringValue =
                BuildStepTypeIds.Player;
            invocation.FindPropertyRelative("stepTypeId").stringValue =
                BuildStepTypeIds.Player;
            invocation.FindPropertyRelative("configuration").objectReferenceValue = null;
            invocation.FindPropertyRelative("incrementality").enumValueIndex =
                (int)BuildIncrementality.Clean;
            invocation.FindPropertyRelative("dependencies").arraySize = 0;
            serializedObject.ApplyModifiedProperties();
            InvalidateRecipeGraphSnapshot();
            GUIUtility.ExitGUI();
        }

        private BuildRecipeAnalysis DrawPipelineRecipe()
        {
            BuildRecipeAnalysis analysis = BuildRecipePresetCatalog.Analyze(
                GetSerializedRecipeInvocations());
            showRecipe = BuildInspectorUi.DrawFoldoutHeader(
                "Build Recipe",
                showRecipe,
                BuildInspectorUi.RecipeColor,
                new BuildInspectorStatus(
                    analysis.BlockingIssues.Count == 0
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Error,
                    GetRecipeDisplayName(analysis).ToUpperInvariant()));
            if (!showRecipe)
            {
                return analysis;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Quick Setup can create a standard graph. Build Steps & Routing is the only " +
                "invocation editing surface; the compiled plan below is a read-only result.");

            DrawQuickSetup(analysis);
            DrawBuildSteps();

            analysis = BuildRecipePresetCatalog.Analyze(
                GetSerializedRecipeInvocations());
            DrawRecipeSummary(analysis);
            BuildInspectorUi.EndPanel();
            return analysis;
        }

        private void DrawBuildSteps()
        {
            using (BuildInspectorFoldoutScope foldout =
                   BuildInspectorUi.BeginNestedFoldout(
                       new GUIContent(
                           "Build Steps & Routing",
                           "Edit every invocation's configuration, incrementality, identity, step type, and dependency edges."),
                       showBuildSteps,
                       new BuildInspectorStatus(
                           BuildInspectorTone.Neutral,
                           $"{recipeInvocations.arraySize} STEP{(recipeInvocations.arraySize == 1 ? string.Empty : "S")}"),
                       "Single source of truth for the invocation graph and CI profile."))
            {
                showBuildSteps = foldout.Expanded;
                if (foldout.Expanded)
                {
                    BuildInspectorUi.DrawNotice(
                        "Dependencies are the only sequencing contract. Required also selects a producer; If Selected only orders two invocations already selected for the run. " +
                        "Each invocation executes at most once even when several edges reference it. " +
                        "The list is not execution order: independent ready invocations are compiled by stable Invocation ID.",
                        BuildInspectorTone.Info);
                    stepList?.DoLayoutList();
                    DrawCiProfileArguments();
                }
            }
        }

        private void DrawQuickSetup(BuildRecipeAnalysis analysis)
        {
            using (BuildInspectorFoldoutScope foldout =
                   BuildInspectorUi.BeginNestedFoldout(
                       new GUIContent(
                           "Quick Setup",
                           "Apply a standard recipe preset. Presets retain non-standard invocations but may disable them."),
                       showQuickSetup,
                       new BuildInspectorStatus(
                           analysis.MatchedPreset.HasValue
                               ? BuildInspectorTone.Info
                               : BuildInspectorTone.Neutral,
                           analysis.MatchedPreset.HasValue
                               ? "MATCHED"
                               : "CUSTOM"),
                       "Preset actions replace the enabled recipe graph. Expand only when intentionally changing the standard flow."))
            {
                showQuickSetup = foldout.Expanded;
                if (foldout.Expanded)
                {
                    DrawRecipePresets(analysis);
                }
            }
        }

        private void DrawRecipePresets(BuildRecipeAnalysis analysis)
        {
            BuildProfile profile = (BuildProfile)target;
            bool narrow = BuildInspectorUi.IsNarrowInspector();
            IReadOnlyList<string> disabledByPreset =
                BuildRecipePresetCatalog.GetNonStandardInvocationIds(profile);
            if (disabledByPreset.Count > 0)
            {
                BuildInspectorUi.DrawNotice(
                    "Applying a preset keeps these invocations but sets enabled = false: " +
                    string.Join(", ", disabledByPreset),
                    BuildInspectorTone.Warning);
            }

            var commands = new BuildInspectorCommand[RecipePresetOrder.Length];
            for (int index = 0; index < RecipePresetOrder.Length; index++)
            {
                BuildRecipePreset preset = RecipePresetOrder[index];
                bool enabled = BuildRecipePresetCatalog.CanApply(
                    profile,
                    preset,
                    out string unavailableReason);
                string tooltip = BuildRecipePresetCatalog.GetDescription(preset);
                if (!enabled && !string.IsNullOrWhiteSpace(unavailableReason))
                {
                    tooltip += "\n\n" + unavailableReason;
                }

                if (disabledByPreset.Count > 0)
                {
                    tooltip += "\n\nApplying this preset disables: " +
                               string.Join(", ", disabledByPreset);
                }

                commands[index] = new BuildInspectorCommand(
                    index,
                    new GUIContent(
                        narrow
                            ? GetCompactRecipePresetDisplayName(preset)
                            : BuildRecipePresetCatalog.GetDisplayName(preset),
                        tooltip),
                    enabled,
                    analysis.MatchedPreset == preset
                        ? BuildInspectorActionRole.Selected
                        : BuildInspectorActionRole.Secondary);
            }

            int clicked = DrawResponsiveCommandGrid(commands);
            if (clicked >= 0 && clicked < RecipePresetOrder.Length)
            {
                ApplyRecipePreset(RecipePresetOrder[clicked]);
            }
        }

        private void ApplyRecipePreset(BuildRecipePreset preset)
        {
            serializedObject.ApplyModifiedProperties();
            bool changed = BuildRecipePresetAuthoring.Apply((BuildProfile)target, preset);
            serializedObject.Update();
            GUI.FocusControl(null);
            Repaint();
            if (changed)
            {
                GUIUtility.ExitGUI();
            }
        }

        private static string GetCompactRecipePresetDisplayName(
            BuildRecipePreset preset)
        {
            switch (preset)
            {
                case BuildRecipePreset.PlayerOnly:
                    return "Player";
                case BuildRecipePreset.PlayerWithContent:
                    return "Player + Content";
                case BuildRecipePreset.PlayerWithDependencies:
                    return "Full Player";
                case BuildRecipePreset.ContentOnly:
                    return "Content";
                case BuildRecipePreset.ContentWithHotUpdate:
                    return "Content + Hot";
                case BuildRecipePreset.HotUpdateOnly:
                    return "Hot Update";
                default:
                    return BuildRecipePresetCatalog.GetDisplayName(preset);
            }
        }

        private static int DrawResponsiveCommandGrid(
            IReadOnlyList<BuildInspectorCommand> commands,
            int maximumColumns = 3,
            bool expandIncompleteRow = false)
        {
            return BuildInspectorUi.IsNarrowInspector()
                ? BuildInspectorUi.DrawCommandGrid(
                    commands,
                    maximumColumns,
                    BuildInspectorUi.CompactGridCellWidth,
                    expandIncompleteRow)
                : BuildInspectorUi.DrawCommandGrid(
                    commands,
                    maximumColumns,
                    expandIncompleteRow: expandIncompleteRow);
        }

        private int FindSerializedInvocationIndex(string invocationId)
        {
            int found = -1;
            for (int index = 0; index < recipeInvocations.arraySize; index++)
            {
                string candidate = recipeInvocations.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("invocationId")
                    .stringValue?.Trim();
                if (!string.Equals(
                        candidate,
                        invocationId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (found >= 0)
                {
                    return -1;
                }

                found = index;
            }

            return found;
        }

        private void DrawRecipeSummary(BuildRecipeAnalysis analysis)
        {
            IReadOnlyList<string> executionOrder =
                analysis.ExecutionOrderInvocationIds;
            bool hasExecutionPlan = executionOrder.Count > 0;

            BuildInspectorUi.DrawSubsectionLabel(
                "Compiled Execution Plan · READ ONLY");
            BuildInspectorUi.DrawMutedText(
                "Derived result. Edit Build Steps & Routing; " +
                "this plan recompiles automatically and cannot be edited directly.");
            BuildInspectorUi.DrawStatusRow(
                "Plan Status",
                analysis.IsReady && hasExecutionPlan
                    ? "READY"
                    : "BLOCKED",
                analysis.IsReady && hasExecutionPlan
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Error,
                "The compiled plan is executable only when the recipe analysis has no blocking issues.");
            BuildInspectorUi.DrawStatusRow(
                "Recipe",
                GetRecipeDisplayName(analysis),
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawStatusRow(
                "Expected Outputs",
                DescribeExpectedOutputs(analysis),
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawStatusRow(
                "Execution Steps",
                hasExecutionPlan
                    ? executionOrder.Count
                      + (executionOrder.Count == 1 ? " step" : " steps")
                    : "Unavailable",
                hasExecutionPlan
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning,
                "Compiled topological schedule. Independent ready invocations are ordered by stable Invocation ID; dependency edges remain authoritative.");

            if (!analysis.IsReady)
            {
                string firstIssue = analysis.BlockingIssues.Count == 0
                    ? "The recipe cannot be compiled."
                    : analysis.BlockingIssues[0];
                BuildInspectorUi.DrawNotice(
                    analysis.BlockingIssues.Count
                    + (analysis.BlockingIssues.Count == 1
                        ? " blocking issue: "
                        : " blocking issues: ")
                    + firstIssue,
                    BuildInspectorTone.Error);
            }
            else if (hasExecutionPlan)
            {
                DrawCompiledExecutionFlow(executionOrder);
            }
        }

        private void DrawCompiledExecutionFlow(
            IReadOnlyList<string> executionOrder)
        {
            EnsureExecutionStepStyles();
            for (int index = 0; index < executionOrder.Count; index++)
            {
                DrawCompiledExecutionStep(executionOrder[index], index);
                if (index < executionOrder.Count - 1)
                {
                    DrawCompiledExecutionConnector();
                }
            }

            BuildInspectorUi.DrawMutedText(
                "Arrows show the compiled topological execution order. Dependency edges remain " +
                "visible in Build Steps & Routing.");
        }

        private void DrawCompiledExecutionStep(
            string invocationId,
            int index)
        {
            int invocationIndex =
                FindSerializedInvocationIndex(invocationId);
            SerializedProperty invocation = invocationIndex >= 0
                ? recipeInvocations.GetArrayElementAtIndex(invocationIndex)
                : null;
            string stepTypeId = invocation
                ?.FindPropertyRelative("stepTypeId")
                ?.stringValue
                ?.Trim()
                ?? string.Empty;
            int dependencyCount = invocation
                ?.FindPropertyRelative("dependencies")
                ?.arraySize
                ?? 0;
            BuildIncrementality incrementality = invocation == null
                ? BuildIncrementality.Clean
                : (BuildIncrementality)invocation
                    .FindPropertyRelative("incrementality")
                    .enumValueIndex;
            BuildStepDescriptor descriptor =
                FindStepDescriptor(stepTypeId);
            string displayName = descriptor?.DisplayName
                ?? (string.IsNullOrWhiteSpace(stepTypeId)
                    ? "Unknown Step"
                    : stepTypeId);
            Color accent = GetExecutionStepColor(stepTypeId);

            Rect rowRect = EditorGUILayout.GetControlRect(false, 44f);
            float cardWidth = rowRect.width > 460f
                ? Mathf.Min(520f, rowRect.width - 112f)
                : rowRect.width;
            Rect rect = new Rect(
                rowRect.center.x - cardWidth * 0.5f,
                rowRect.y,
                cardWidth,
                rowRect.height);
            Color background = EditorGUIUtility.isProSkin
                ? new Color(
                    accent.r * 0.16f,
                    accent.g * 0.16f,
                    accent.b * 0.16f,
                    0.88f)
                : new Color(
                    Mathf.Lerp(1f, accent.r, 0.10f),
                    Mathf.Lerp(1f, accent.g, 0.10f),
                    Mathf.Lerp(1f, accent.b, 0.10f),
                    1f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, 4f, rect.height),
                accent);
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, rect.width, 1f),
                new Color(1f, 1f, 1f, 0.08f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                new Color(0f, 0f, 0f, 0.24f));

            Rect indexRect = new Rect(
                rect.x + 10f,
                rect.y + 10f,
                30f,
                22f);
            EditorGUI.DrawRect(indexRect, accent);
            GUI.Label(
                indexRect,
                (index + 1).ToString("00"),
                executionStepIndexStyle);

            string role = GetExecutionStepRole(
                stepTypeId,
                displayName);
            var roleContent = new GUIContent(role, displayName);
            float desiredRoleWidth =
                executionStepRoleStyle.CalcSize(roleContent).x + 10f;
            float maximumRoleWidth = rect.width * 0.36f;
            bool showRole = rect.width >= 360f
                && maximumRoleWidth >= 84f;
            float roleWidth = showRole
                ? Mathf.Clamp(
                    desiredRoleWidth,
                    84f,
                    maximumRoleWidth)
                : 0f;
            Rect roleRect = new Rect(
                rect.xMax - roleWidth - 8f,
                rect.y + 4f,
                roleWidth,
                15f);
            Rect titleRect = new Rect(
                indexRect.xMax + 9f,
                rect.y + 3f,
                Mathf.Max(
                    1f,
                    rect.xMax
                    - indexRect.xMax
                    - 17f
                    - (roleWidth > 0f ? roleWidth + 8f : 0f)),
                19f);
            EditorGUI.LabelField(
                titleRect,
                new GUIContent(
                    invocationId,
                    "Compiled invocation identity."),
                EditorStyles.boldLabel);
            if (roleWidth > 0f)
            {
                Color previousColor = GUI.color;
                GUI.color = accent;
                EditorGUI.LabelField(
                    roleRect,
                    roleContent,
                    executionStepRoleStyle);
                GUI.color = previousColor;
            }

            Rect detailRect = new Rect(
                titleRect.x,
                rect.y + 22f,
                Mathf.Max(
                    1f,
                    rect.xMax - titleRect.x - 8f),
                16f);
            string dependencyLabel = dependencyCount
                + (dependencyCount == 1
                    ? " dependency"
                    : " dependencies");
            EditorGUI.LabelField(
                detailRect,
                displayName
                + " · " + incrementality
                + " · " + dependencyLabel,
                EditorStyles.miniLabel);
        }

        private static void DrawCompiledExecutionConnector()
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 20f);
            float centerX = rect.center.x;
            Color connectorColor =
                BuildInspectorUi.GetToneColor(BuildInspectorTone.Neutral);
            EditorGUI.DrawRect(
                new Rect(
                    centerX - 1.5f,
                    rect.y + 1f,
                    3f,
                    rect.height - 10f),
                connectorColor);

            ExecutionArrowPoints[0] = new Vector3(
                centerX - 6f,
                rect.yMax - 11f);
            ExecutionArrowPoints[1] = new Vector3(
                centerX + 6f,
                rect.yMax - 11f);
            ExecutionArrowPoints[2] = new Vector3(
                centerX,
                rect.yMax - 1f);
            Handles.BeginGUI();
            Color previousColor = Handles.color;
            Handles.color = connectorColor;
            Handles.DrawAAConvexPolygon(ExecutionArrowPoints);
            Handles.color = previousColor;
            Handles.EndGUI();
        }

        private static Color GetExecutionStepColor(string stepTypeId)
        {
            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.HotUpdate,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BuildInspectorUi.HotUpdateColor;
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.AssetContent,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BuildInspectorUi.ContentColor;
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.Player,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BuildInspectorUi.PlayerColor;
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.AtlasPipeline,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BuildInspectorUi.RecipeColor;
            }

            return BuildInspectorUi.SafetyColor;
        }

        internal static string GetExecutionStepRole(
            string stepTypeId,
            string displayName)
        {
            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.HotUpdate,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "HOT UPDATE";
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.AssetContent,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "ASSET CONTENT";
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.Player,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "PLAYER";
            }

            if (string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.AtlasPipeline,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "ATLAS";
            }

            string normalized = displayName ?? "CUSTOM";
            int lastSpace = normalized.LastIndexOf(' ');
            if (lastSpace >= 0 && lastSpace < normalized.Length - 1)
            {
                return normalized.Substring(lastSpace + 1)
                    .ToUpperInvariant();
            }

            return normalized.ToUpperInvariant();
        }

        private static void EnsureExecutionStepStyles()
        {
            if (executionStepIndexStyle != null)
            {
                return;
            }

            executionStepIndexStyle =
                new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip,
                    normal = { textColor = Color.white }
                };
            executionStepRoleStyle =
                new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleRight,
                    clipping = TextClipping.Clip,
                    normal = { textColor = Color.white }
                };
        }

        private void DrawCiProfileArguments()
        {
            string ciArguments = CreateCiProfileArguments();
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(
                    new GUIContent(
                        "CI Profile",
                        "Version-controlled profile selection. CI reads the same typed configs and DAG as the Inspector without expanding the graph into command-line arguments."),
                    ciArguments);
            }

            if (BuildInspectorUi.DrawAccessoryButton(new GUIContent(
                    "Copy",
                    "Copy the short, version-controlled CI profile argument.")))
            {
                EditorGUIUtility.systemCopyBuffer = ciArguments;
            }

            EditorGUILayout.EndHorizontal();
        }

        private static string GetRecipeDisplayName(BuildRecipeAnalysis analysis)
        {
            return analysis.MatchedPreset.HasValue
                ? BuildRecipePresetCatalog.GetDisplayName(analysis.MatchedPreset.Value)
                : "Custom";
        }

        private string CreateCiProfileArguments()
        {
            string path = AssetDatabase.GetAssetPath(target)?.Replace('\\', '/');
            return string.IsNullOrWhiteSpace(path)
                ? "Save this Build Profile asset to generate CI arguments."
                : BuildCommandLineOptionNames.Profile + " " + QuoteCommandLineToken(path);
        }

        private static string QuoteCommandLineToken(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value ?? string.Empty;
            }

            bool requiresQuotes = false;
            for (int index = 0; index < value.Length; index++)
            {
                if (char.IsWhiteSpace(value[index]) || value[index] == '"')
                {
                    requiresQuotes = true;
                    break;
                }
            }

            if (!requiresQuotes)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private void DrawRunActions(
            IReadOnlyList<string> errors,
            BuildRecipeAnalysis analysis,
            bool workspaceIsReady,
            IReadOnlyList<UnityEngine.Object> dirtyAssets,
            bool editorBusy)
        {
            var profile = (BuildProfile)target;
            string profilePath = AssetDatabase.GetAssetPath(profile);
            bool canRunBase = string.IsNullOrEmpty(catalogError)
                && workspaceIsReady
                && !editorBusy
                && dirtyAssets.Count == 0;
            bool savedRecipeBaseReady = canRunBase && errors.Count == 0;
            bool localPreviewSelectionValid =
                BuildRequestFactory.TryResolveLocalReleasePreviewSelection(
                    profile,
                    out IReadOnlyList<string> localPreviewSelection,
                    out string localPreviewSelectionError);
            bool localUpdatePreviewSelectionValid =
                BuildRequestFactory.TryResolveLocalUpdatePreviewSelection(
                    profile,
                    out IReadOnlyList<string> localUpdatePreviewSelection,
                    out string localUpdatePreviewSelectionError);
            BuildInteractiveReleaseRoute releaseRoute =
                GetInteractiveReleaseRoute(localPreviewSelectionValid);
            bool savedRecipeReady = savedRecipeBaseReady
                && releaseRoute != BuildInteractiveReleaseRoute.Blocked;
            bool qualifiedReleaseReady = savedRecipeBaseReady
                && releaseRoute ==
                BuildInteractiveReleaseRoute.QualifiedRelease;
            bool developmentReady = savedRecipeBaseReady
                && IsSourceWorkspacePreviewAllowed(debugBuild: true);
            bool localPreviewReady = savedRecipeBaseReady
                && localPreviewSelectionValid;
            bool localUpdatePreviewReady = savedRecipeBaseReady
                && localUpdatePreviewSelectionValid;
            string localPreviewBaseDisabledReason =
                GetBuildActionBaseDisabledReason(
                    errors,
                    workspaceIsReady,
                    dirtyAssets,
                    editorBusy);
            string localPreviewDisabledReason =
                !string.IsNullOrEmpty(localPreviewBaseDisabledReason)
                    ? localPreviewBaseDisabledReason
                    : localPreviewSelectionError;
            string localUpdatePreviewDisabledReason =
                !string.IsNullOrEmpty(localPreviewBaseDisabledReason)
                    ? localPreviewBaseDisabledReason
                    : localUpdatePreviewSelectionError;
            string releaseDisabledReason = GetBuildActionDisabledReason(
                errors,
                workspaceIsReady,
                dirtyAssets,
                editorBusy,
                debugBuild: false);
            string developmentDisabledReason = GetBuildActionDisabledReason(
                errors,
                workspaceIsReady,
                dirtyAssets,
                editorBusy,
                debugBuild: true);

            BuildInspectorStatus status = GetBuildActionStatus(
                errors,
                analysis,
                workspaceIsReady,
                dirtyAssets,
                editorBusy,
                releaseRoute,
                localPreviewSelectionValid,
                localUpdatePreviewSelectionValid);
            showBuildActions = BuildInspectorUi.DrawFoldoutHeader(
                "Build Actions",
                showBuildActions,
                BuildInspectorUi.ActionColor,
                status,
                "Run the saved recipe or a focused immutable selection without modifying this profile.");
            if (!showBuildActions)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                "Profile",
                string.IsNullOrWhiteSpace(profilePath) ? target.name : profilePath,
                dirtyAssets.Count == 0
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning);
            BuildInspectorUi.DrawStatusRow(
                "Active Target",
                EditorUserBuildSettings.activeBuildTarget.ToString(),
                editorBusy ? BuildInspectorTone.Busy : BuildInspectorTone.Info);

            if (dirtyAssets.Count > 0)
            {
                BuildInspectorUi.DrawNotice(
                    "The profile or one of its configuration assets has unsaved changes. " +
                    "Builds are disabled until those assets are explicitly saved.",
                    BuildInspectorTone.Warning);
                var saveCommands = new[]
                {
                    new BuildInspectorCommand(
                        0,
                        new GUIContent(
                            "Save Build Authoring Assets",
                            "Save only this profile and its referenced dirty configuration assets."),
                        role: BuildInspectorActionRole.Primary)
                };
                if (BuildInspectorUi.DrawCommandGrid(saveCommands, maximumColumns: 1) == 0)
                {
                    SaveBuildAuthoringAssets(dirtyAssets);
                    GUIUtility.ExitGUI();
                }

                BuildInspectorUi.DrawMutedText(
                    "Build actions become available after the profile and referenced " +
                    "configuration assets are saved.");
                BuildInspectorUi.EndPanel();
                return;
            }

            DrawBuildActionAvailability(
                analysis,
                qualifiedReleaseReady,
                releaseDisabledReason,
                developmentReady,
                developmentDisabledReason,
                localPreviewReady,
                localPreviewDisabledReason,
                localUpdatePreviewReady,
                localUpdatePreviewDisabledReason);

            BuildInspectorUi.DrawSubsectionLabel("Run Saved Recipe");
            DrawSavedRecipeButtons(
                analysis,
                savedRecipeReady,
                qualifiedReleaseReady,
                releaseDisabledReason,
                developmentReady,
                developmentDisabledReason,
                localPreviewReady,
                localPreviewDisabledReason,
                localPreviewSelection,
                localUpdatePreviewReady,
                localUpdatePreviewDisabledReason,
                localUpdatePreviewSelection);

            EditorGUILayout.Space(4f);
            DrawFocusedBuildActions(
                profile,
                canRunBase && IsSourceWorkspacePreviewAllowed(debugBuild: false),
                GetBuildActionDisabledReason(
                    errors,
                    workspaceIsReady,
                    dirtyAssets,
                    editorBusy,
                    debugBuild: false));

            if (editorBusy)
            {
                BuildInspectorUi.DrawNotice(
                    "Build actions are disabled while Unity is compiling, updating assets, or building a Player.",
                    BuildInspectorTone.Busy);
            }
            else if (!workspaceIsReady)
            {
                BuildInspectorUi.DrawNotice(
                    "Build actions are disabled until Build Transaction Safety reports Clean. " +
                    "Open Workspace Health to inspect or explicitly recover durable transaction evidence.",
                    BuildInspectorTone.Warning);
            }
            else if (sourceWorkspaceCaptureTask != null)
            {
                BuildInspectorUi.DrawNotice(
                    "Source workspace inspection is running. Release and focused non-Development actions " +
                    "remain disabled until verified-clean evidence is available." +
                    (localPreviewSelectionValid
                        || localUpdatePreviewSelectionValid
                        ? " Local preview actions remain available because they are isolated and non-distributable."
                        : string.Empty),
                    BuildInspectorTone.Busy);
            }
            else if (!IsSourceWorkspacePreviewAllowed(debugBuild: false))
            {
                bool developmentAvailable = analysis.ProducesPlayer
                    && IsSourceWorkspacePreviewAllowed(debugBuild: true);
                bool previewAvailable =
                    localPreviewSelectionValid
                    || localUpdatePreviewSelectionValid;
                BuildInspectorUi.DrawNotice(
                    "Qualified Release requires verified-clean source. "
                    + (developmentAvailable || previewAvailable
                        ? "Only explicitly allowed local validation actions remain available."
                        : "No build action is currently allowed for this source state."),
                    developmentAvailable || previewAvailable
                        ? BuildInspectorTone.Warning
                        : BuildInspectorTone.Error);
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawBuildActionAvailability(
            BuildRecipeAnalysis analysis,
            bool qualifiedReleaseReady,
            string releaseDisabledReason,
            bool developmentReady,
            string developmentDisabledReason,
            bool localPreviewReady,
            string localPreviewDisabledReason,
            bool localUpdatePreviewReady,
            string localUpdatePreviewDisabledReason)
        {
            if (!analysis.ProducesPlayer)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Source",
                    GetSourceWorkspaceStatusLabel(),
                    GetSourceWorkspaceTone(),
                    releaseSourceWorkspaceDecision.Summary);
                BuildInspectorUi.DrawStatusRow(
                    "Local Update",
                    localUpdatePreviewReady ? "Available" : "Blocked",
                    localUpdatePreviewReady
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    localUpdatePreviewReady
                        ? "Build the saved Update or Content recipe without a Player invocation."
                        : localUpdatePreviewDisabledReason);
                return;
            }

            BuildInspectorUi.DrawStatusRow(
                "Qualified Release",
                qualifiedReleaseReady ? "Available" : "Blocked",
                qualifiedReleaseReady
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning,
                qualifiedReleaseReady
                    ? "The saved recipe may produce a distributable Release build."
                    : releaseDisabledReason);
            bool localAvailable = developmentReady || localPreviewReady;
            BuildInspectorUi.DrawStatusRow(
                "Local Builds",
                localAvailable ? "Available" : "Blocked",
                localAvailable
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Warning,
                localAvailable
                    ? "At least one local validation action is available."
                    : FirstNonEmpty(
                        developmentDisabledReason,
                        localPreviewDisabledReason,
                        "No local validation action is available."));
        }

        private void DrawFocusedBuildActions(
            BuildProfile profile,
            bool canRunBase,
            string baseDisabledReason)
        {
            using (BuildInspectorFoldoutScope foldout =
                   BuildInspectorUi.BeginNestedFoldout(
                       new GUIContent(
                           "Focused Builds",
                           "Build a bounded subset of the saved recipe without modifying this profile."),
                       showFocusedBuilds,
                       new BuildInspectorStatus(
                           BuildInspectorTone.Neutral,
                           "PROFILE UNCHANGED"),
                       "Common focused outputs and exact invocation selection."))
            {
                showFocusedBuilds = foldout.Expanded;
                if (!foldout.Expanded)
                {
                    return;
                }

                BuildInspectorUi.DrawMutedText(
                    "Focused builds do not modify the saved recipe. Required dependencies " +
                    "are included automatically; If Selected dependencies remain optional.");
                DrawFocusedBuildButtons(
                    profile,
                    canRunBase,
                    baseDisabledReason);
            }
        }

        private void DrawSavedRecipeButtons(
            BuildRecipeAnalysis analysis,
            bool savedRecipeReady,
            bool qualifiedReleaseReady,
            string releaseDisabledReason,
            bool developmentEnabled,
            string developmentDisabledReason,
            bool localPreviewEnabled,
            string localPreviewDisabledReason,
            IReadOnlyList<string> localPreviewSelection,
            bool localUpdatePreviewEnabled,
            string localUpdatePreviewDisabledReason,
            IReadOnlyList<string> localUpdatePreviewSelection)
        {
            if (analysis.ProducesPlayer)
            {
                BuildInspectorUi.DrawSubsectionLabel("Distributable");
                int distributionCommandCount =
                    EditorUserBuildSettings.activeBuildTarget ==
                    BuildTarget.Android
                        ? 2
                        : 1;
                var distributionCommands =
                    new BuildInspectorCommand[distributionCommandCount];
                distributionCommands[0] = new BuildInspectorCommand(
                    0,
                    new GUIContent(
                        "Qualified Release",
                        AppendDisabledReason(
                            "Run the saved recipe as a qualified Release build that may be distributed.",
                            qualifiedReleaseReady,
                            releaseDisabledReason)),
                    qualifiedReleaseReady,
                    BuildInspectorActionRole.Primary);
                if (distributionCommandCount == 2)
                {
                    distributionCommands[1] = new BuildInspectorCommand(
                        1,
                        new GUIContent(
                            "Export Android Project",
                            AppendDisabledReason(
                                "Run a Release recipe and export an Android Gradle project.",
                                qualifiedReleaseReady,
                                releaseDisabledReason)),
                        qualifiedReleaseReady);
                }

                int distributionClicked = DrawResponsiveCommandGrid(
                    distributionCommands,
                    maximumColumns: 2,
                    expandIncompleteRow: false);
                if (distributionClicked == 0)
                {
                    ScheduleRun(false);
                }
                else if (distributionClicked == 1)
                {
                    ScheduleRun(
                        false,
                        exportAndroidProject: true);
                }

                EditorGUILayout.Space(5f);
                BuildInspectorUi.DrawSubsectionLabel("Local Validation");
                var localCommands = new[]
                {
                    new BuildInspectorCommand(
                        10,
                        new GUIContent(
                            "Development",
                            AppendDisabledReason(
                                "Run the saved recipe as a local Development build.",
                                developmentEnabled,
                                developmentDisabledReason)),
                        developmentEnabled),
                    new BuildInspectorCommand(
                        11,
                        new GUIContent(
                            "Local Release Preview",
                            AppendDisabledReason(
                                "Build an isolated, non-distributable Player with Release optimization settings. " +
                                "Source changes are recorded but do not block this local preview.",
                                localPreviewEnabled,
                                localPreviewDisabledReason)),
                        localPreviewEnabled)
                };
                int localClicked = DrawResponsiveCommandGrid(
                    localCommands,
                    maximumColumns: 2,
                    expandIncompleteRow: false);
                if (localClicked == 10)
                {
                    ScheduleRun(true);
                }
                else if (localClicked == 11)
                {
                    ScheduleLocalReleasePreview(localPreviewSelection);
                }
            }
            else
            {
                BuildInspectorUi.DrawSubsectionLabel("Local Validation");
                var commands = new[]
                {
                    new BuildInspectorCommand(
                        10,
                        new GUIContent(
                            "Local Update Preview",
                            AppendDisabledReason(
                                "Build the saved Update or Content recipe without a Player invocation.",
                                localUpdatePreviewEnabled,
                                localUpdatePreviewDisabledReason)),
                        localUpdatePreviewEnabled,
                        BuildInspectorActionRole.Primary),
                    new BuildInspectorCommand(
                        0,
                        new GUIContent(
                            "Build Saved Recipe",
                            AppendDisabledReason(
                                "Run every enabled invocation in the saved recipe.",
                                savedRecipeReady,
                                releaseDisabledReason)),
                        savedRecipeReady)
                };
                int clicked = DrawResponsiveCommandGrid(
                    commands,
                    maximumColumns: 2,
                    expandIncompleteRow: false);
                if (clicked == 10)
                {
                    ScheduleLocalUpdatePreview(localUpdatePreviewSelection);
                }
                else if (clicked == 0)
                {
                    ScheduleRun(false);
                }
            }
        }

        private static string FirstNonEmpty(
            string first,
            string second,
            string fallback)
        {
            if (!string.IsNullOrWhiteSpace(first))
            {
                return first;
            }

            return string.IsNullOrWhiteSpace(second)
                ? fallback
                : second;
        }

        private void DrawFocusedBuildButtons(
            BuildProfile profile,
            bool canRunBase,
            string baseDisabledReason)
        {
            IReadOnlyList<BuildRecipeInvocation> authored =
                GetSerializedRecipeInvocations();
            var selections = new IReadOnlyList<string>[FocusedPresetOrder.Length];
            var commands = new BuildInspectorCommand[FocusedPresetOrder.Length];
            for (int index = 0; index < FocusedPresetOrder.Length; index++)
            {
                BuildRecipePreset preset = FocusedPresetOrder[index];
                IReadOnlyList<BuildRecipeTemplate> templates =
                    BuildRecipePresetCatalog.GetTemplates(preset);
                bool available = TryResolveFocusedInvocationIds(
                    authored,
                    templates,
                    out IReadOnlyList<string> selectedInvocationIds,
                    out string reason);
                selections[index] = selectedInvocationIds;
                BuildRecipeAnalysis focusedAnalysis = BuildRecipePresetCatalog.Analyze(
                    authored,
                    selectedInvocationIds);
                IReadOnlyList<string> focusedErrors = ValidateSerializedProfile(
                    focusedAnalysis,
                    selectedInvocationIds);
                if (focusedErrors.Count > 0)
                {
                    available = false;
                    reason = string.Join("\n", focusedErrors);
                }

                IReadOnlyList<UnityEngine.Object> focusedDirtyAssets =
                    BuildAuthoringAssetGuard.GetDirtyAssets(profile, selectedInvocationIds);
                if (focusedDirtyAssets.Count > 0)
                {
                    available = false;
                    reason = "Save the profile and selected step configuration assets before building.";
                }

                available &= canRunBase;
                if (!canRunBase && !string.IsNullOrWhiteSpace(baseDisabledReason))
                {
                    reason = baseDisabledReason;
                }

                string tooltip = BuildRecipePresetCatalog.GetDescription(preset);
                if (!available && !string.IsNullOrWhiteSpace(reason))
                {
                    tooltip += "\n\n" + reason;
                }

                commands[index] = new BuildInspectorCommand(
                    index,
                    new GUIContent(
                        BuildRecipePresetCatalog.GetDisplayName(preset),
                        tooltip),
                    available);
            }

            int clicked = DrawResponsiveCommandGrid(
                commands,
                expandIncompleteRow: true);
            if (clicked >= 0 && clicked < selections.Length)
            {
                ScheduleRun(
                    debug: false,
                    invocationIdsOverride: selections[clicked]);
            }
            DrawFocusedInvocationSelector(
                profile,
                authored,
                canRunBase,
                baseDisabledReason);
        }

        private void DrawFocusedInvocationSelector(
            BuildProfile profile,
            IReadOnlyList<BuildRecipeInvocation> authored,
            bool canRunBase,
            string baseDisabledReason)
        {
            BuildRecipeInvocation[] candidates = authored
                .Where(invocation => invocation != null
                    && !string.IsNullOrWhiteSpace(invocation.InvocationId)
                    && !string.Equals(
                        invocation.StepTypeId,
                        BuildStepTypeIds.Player,
                        StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (candidates.Length == 0)
            {
                return;
            }

            EditorGUILayout.Space(3f);
            BuildInspectorUi.DrawSubsectionLabel("Exact Invocation");
            string[] labels = candidates.Select(invocation =>
            {
                BuildStepDescriptor descriptor = FindStepDescriptor(invocation.StepTypeId);
                string stepName = descriptor?.DisplayName ?? invocation.StepTypeId;
                return invocation.InvocationId + " — " + stepName
                    + (invocation.Enabled ? string.Empty : " (retained)");
            }).ToArray();
            focusedInvocationIndex = Mathf.Clamp(
                focusedInvocationIndex,
                0,
                candidates.Length - 1);
            focusedInvocationIndex = EditorGUILayout.Popup(
                "Invocation",
                focusedInvocationIndex,
                labels);

            BuildRecipeInvocation selected = candidates[focusedInvocationIndex];
            bool available = BuildRecipeSelection.TryExpandRequiredClosure(
                authored,
                new[] { selected.InvocationId },
                out IReadOnlyList<string> selectedInvocationIds,
                out string reason);
            BuildRecipeAnalysis focusedAnalysis = BuildRecipePresetCatalog.Analyze(
                authored,
                selectedInvocationIds);
            IReadOnlyList<string> focusedErrors = ValidateSerializedProfile(
                focusedAnalysis,
                selectedInvocationIds);
            if (focusedErrors.Count > 0)
            {
                available = false;
                reason = string.Join("\n", focusedErrors);
            }

            if (BuildAuthoringAssetGuard.GetDirtyAssets(
                    profile,
                    selectedInvocationIds).Count > 0)
            {
                available = false;
                reason = "Save the profile and selected step configuration assets before building.";
            }

            available &= canRunBase;
            if (!canRunBase && !string.IsNullOrWhiteSpace(baseDisabledReason))
            {
                reason = baseDisabledReason;
            }

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent(
                        "Build Selected Invocation",
                        available
                            ? "Build exactly this invocation plus its transitive Required dependencies. If Selected dependencies remain optional."
                            : reason),
                    available,
                    BuildInspectorActionRole.Primary)
            };
            if (BuildInspectorUi.DrawCommandGrid(commands, maximumColumns: 1) == 0)
            {
                ScheduleRun(
                    debug: false,
                    invocationIdsOverride: selectedInvocationIds);
            }
        }

        private BuildInspectorStatus GetBuildActionStatus(
            IReadOnlyList<string> errors,
            BuildRecipeAnalysis analysis,
            bool workspaceIsReady,
            IReadOnlyList<UnityEngine.Object> dirtyAssets,
            bool editorBusy,
            BuildInteractiveReleaseRoute releaseRoute,
            bool localPreviewAvailable,
            bool localUpdatePreviewAvailable)
        {
            if (editorBusy)
            {
                return new BuildInspectorStatus(BuildInspectorTone.Busy, "BUSY");
            }

            if (!workspaceIsReady || !string.IsNullOrEmpty(catalogError))
            {
                return new BuildInspectorStatus(BuildInspectorTone.Error, "BLOCKED");
            }

            if (dirtyAssets.Count > 0)
            {
                return new BuildInspectorStatus(BuildInspectorTone.Warning, "SAVE REQUIRED");
            }

            if (errors.Count > 0)
            {
                return new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    $"{errors.Count} ISSUE{(errors.Count == 1 ? string.Empty : "S")}");
            }

            if (sourceWorkspaceCaptureTask != null)
            {
                if (!analysis.ProducesPlayer && localUpdatePreviewAvailable)
                {
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        "LOCAL UPDATE");
                }

                if (releaseRoute == BuildInteractiveReleaseRoute.LocalReleasePreview)
                {
                    return new BuildInspectorStatus(BuildInspectorTone.Warning, "LOCAL RELEASE");
                }

                return analysis.ProducesPlayer && localPreviewAvailable
                    ? new BuildInspectorStatus(BuildInspectorTone.Warning, "LOCAL PREVIEW")
                    : new BuildInspectorStatus(BuildInspectorTone.Busy, "CHECKING SOURCE");
            }

            if (!IsSourceWorkspacePreviewAllowed(debugBuild: false))
            {
                if (!analysis.ProducesPlayer && localUpdatePreviewAvailable)
                {
                    return new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        "LOCAL UPDATE");
                }

                if (releaseRoute == BuildInteractiveReleaseRoute.LocalReleasePreview)
                {
                    return new BuildInspectorStatus(BuildInspectorTone.Warning, "LOCAL RELEASE");
                }

                if (analysis.ProducesPlayer
                    && IsSourceWorkspacePreviewAllowed(debugBuild: true))
                {
                    return new BuildInspectorStatus(BuildInspectorTone.Warning, "DEV ONLY");
                }

                return analysis.ProducesPlayer && localPreviewAvailable
                    ? new BuildInspectorStatus(BuildInspectorTone.Warning, "LOCAL PREVIEW")
                    : new BuildInspectorStatus(BuildInspectorTone.Error, "SOURCE BLOCKED");
            }

            return new BuildInspectorStatus(BuildInspectorTone.Ready, "READY");
        }

        private string GetBuildActionDisabledReason(
            IReadOnlyList<string> errors,
            bool workspaceIsReady,
            IReadOnlyList<UnityEngine.Object> dirtyAssets,
            bool editorBusy,
            bool debugBuild)
        {
            string baseReason = GetBuildActionBaseDisabledReason(
                errors,
                workspaceIsReady,
                dirtyAssets,
                editorBusy);
            return string.IsNullOrEmpty(baseReason)
                ? GetSourceWorkspaceBlockedReason(debugBuild)
                : baseReason;
        }

        private string GetBuildActionBaseDisabledReason(
            IReadOnlyList<string> errors,
            bool workspaceIsReady,
            IReadOnlyList<UnityEngine.Object> dirtyAssets,
            bool editorBusy)
        {
            if (!string.IsNullOrEmpty(catalogError))
            {
                return catalogError;
            }

            if (editorBusy)
            {
                return "Unity is compiling, updating assets, or building a Player.";
            }

            if (!workspaceIsReady)
            {
                return "Build Transaction Safety must report Clean before starting another build.";
            }

            if (dirtyAssets.Count > 0)
            {
                return "Save the profile and referenced configuration assets before building.";
            }

            if (errors.Count > 0)
            {
                return string.Join("\n", errors);
            }

            return string.Empty;
        }

        private static string AppendDisabledReason(
            string tooltip,
            bool enabled,
            string disabledReason)
        {
            return enabled || string.IsNullOrWhiteSpace(disabledReason)
                ? tooltip
                : tooltip + "\n\n" + disabledReason;
        }

        private static bool TryResolveFocusedInvocationIds(
            IReadOnlyList<BuildRecipeInvocation> authored,
            IReadOnlyList<BuildRecipeTemplate> templates,
            out IReadOnlyList<string> selectedInvocationIds,
            out string reason)
        {
            var roots = new List<string>(templates.Count);
            foreach (BuildRecipeTemplate template in templates)
            {
                BuildRecipeInvocation[] canonical = authored
                    .Where(invocation => string.Equals(
                        invocation.InvocationId,
                        template.InvocationId,
                        StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                if (canonical.Length > 1)
                {
                    selectedInvocationIds = Array.Empty<string>();
                    reason = $"Invocation ID '{template.InvocationId}' is duplicated.";
                    return false;
                }

                BuildRecipeInvocation selected = canonical.SingleOrDefault();
                if (selected != null
                    && !string.Equals(
                        selected.StepTypeId,
                        template.StepTypeId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    selectedInvocationIds = Array.Empty<string>();
                    reason =
                        $"Canonical invocation '{template.InvocationId}' is assigned to step type " +
                        $"'{selected.StepTypeId}' instead of '{template.StepTypeId}'. " +
                        "Fix it in Build Steps & Routing.";
                    return false;
                }

                if (selected == null)
                {
                    BuildRecipeInvocation[] typeMatches = authored
                        .Where(invocation => string.Equals(
                            invocation.StepTypeId,
                            template.StepTypeId,
                            StringComparison.OrdinalIgnoreCase))
                        .ToArray();
                    if (typeMatches.Length != 1)
                    {
                        selectedInvocationIds = Array.Empty<string>();
                        reason = typeMatches.Length == 0
                            ? $"No '{template.StepTypeId}' invocation is configured."
                            : $"More than one '{template.StepTypeId}' invocation is configured. Use Exact Invocation to choose one safely.";
                        return false;
                    }

                    selected = typeMatches[0];
                }

                roots.Add(selected.InvocationId);
            }

            return BuildRecipeSelection.TryExpandRequiredClosure(
                authored,
                roots,
                out selectedInvocationIds,
                out reason);
        }

        private void ScheduleRun(
            bool debug,
            bool exportAndroidProject = false,
            IReadOnlyList<string> invocationIdsOverride = null)
        {
            serializedObject.ApplyModifiedProperties();
            var profile = (BuildProfile)target;
            try
            {
                BuildAuthoringAssetGuard.EnsureSaved(profile, invocationIdsOverride);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Unsaved Build Configuration",
                    exception.Message,
                    "OK");
                return;
            }

            string[] selectedInvocations = null;
            if (invocationIdsOverride != null)
            {
                selectedInvocations = new string[invocationIdsOverride.Count];
                for (int index = 0; index < invocationIdsOverride.Count; index++)
                {
                    selectedInvocations[index] = invocationIdsOverride[index];
                }
            }

            BuildTarget buildTarget = exportAndroidProject
                ? BuildTarget.Android
                : EditorUserBuildSettings.activeBuildTarget;
            EditorApplication.delayCall += () =>
            {
                if (profile == null)
                {
                    return;
                }

                BuildEntryPoints.RunProfile(
                    profile,
                    buildTarget,
                    debug,
                    exportAndroidProject,
                    selectedInvocations);
            };

            GUIUtility.ExitGUI();
        }

        private void ScheduleLocalReleasePreview(
            IReadOnlyList<string> invocationIdsOverride)
        {
            serializedObject.ApplyModifiedProperties();
            var profile = (BuildProfile)target;
            try
            {
                BuildAuthoringAssetGuard.EnsureSaved(profile, invocationIdsOverride);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Unsaved Build Configuration",
                    exception.Message,
                    "OK");
                return;
            }

            BuildTarget buildTarget = EditorUserBuildSettings.activeBuildTarget;
            string[] selectedInvocations = new string[invocationIdsOverride.Count];
            for (int index = 0; index < invocationIdsOverride.Count; index++)
            {
                selectedInvocations[index] = invocationIdsOverride[index];
            }

            EditorApplication.delayCall += () =>
            {
                if (profile == null)
                {
                    return;
                }

                BuildEntryPoints.RunLocalReleasePreview(
                    profile,
                    buildTarget,
                    selectedInvocations);
            };

            GUIUtility.ExitGUI();
        }

        private void ScheduleLocalUpdatePreview(
            IReadOnlyList<string> invocationIdsOverride)
        {
            serializedObject.ApplyModifiedProperties();
            var profile = (BuildProfile)target;
            try
            {
                BuildAuthoringAssetGuard.EnsureSaved(profile, invocationIdsOverride);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Unsaved Build Configuration",
                    exception.Message,
                    "OK");
                return;
            }

            BuildTarget buildTarget = EditorUserBuildSettings.activeBuildTarget;
            string[] selectedInvocations =
                new string[invocationIdsOverride.Count];
            for (int index = 0; index < invocationIdsOverride.Count; index++)
            {
                selectedInvocations[index] = invocationIdsOverride[index];
            }

            EditorApplication.delayCall += () =>
            {
                if (profile == null)
                {
                    return;
                }

                BuildEntryPoints.RunLocalUpdatePreview(
                    profile,
                    buildTarget,
                    selectedInvocations);
            };

            GUIUtility.ExitGUI();
        }

        private static void SaveBuildAuthoringAssets(
            IReadOnlyList<UnityEngine.Object> dirtyAssets)
        {
            for (int index = 0; index < dirtyAssets.Count; index++)
            {
                UnityEngine.Object asset = dirtyAssets[index];
                if (asset != null)
                {
                    AssetDatabase.SaveAssetIfDirty(asset);
                }
            }
        }

        private IReadOnlyList<BuildRecipeInvocation> GetSerializedRecipeInvocations()
        {
            if (TryGetRecipeBudgetViolation(out string violation))
            {
                throw new InvalidOperationException(violation);
            }

            var invocations = new BuildRecipeInvocation[recipeInvocations.arraySize];
            for (int index = 0; index < recipeInvocations.arraySize; index++)
            {
                SerializedProperty entry = recipeInvocations.GetArrayElementAtIndex(index);
                SerializedProperty dependencies = entry.FindPropertyRelative("dependencies");
                var dependencyValues = new BuildInvocationDependency[dependencies.arraySize];
                for (int dependencyIndex = 0;
                     dependencyIndex < dependencies.arraySize;
                     dependencyIndex++)
                {
                    SerializedProperty dependency =
                        dependencies.GetArrayElementAtIndex(dependencyIndex);
                    dependencyValues[dependencyIndex] = new BuildInvocationDependency(
                        dependency.FindPropertyRelative("invocationId").stringValue,
                        (BuildDependencyMode)dependency.FindPropertyRelative("mode").enumValueIndex);
                }

                invocations[index] = new BuildRecipeInvocation(
                    entry.FindPropertyRelative("invocationId").stringValue,
                    entry.FindPropertyRelative("stepTypeId").stringValue,
                    entry.FindPropertyRelative("enabled").boolValue,
                    entry.FindPropertyRelative("configuration").objectReferenceValue
                        as ScriptableObject,
                    (BuildIncrementality)entry.FindPropertyRelative("incrementality").enumValueIndex,
                    dependencyValues);
            }

            return Array.AsReadOnly(invocations);
        }

        private static string DescribeExpectedOutputs(BuildRecipeAnalysis analysis)
        {
            var outputs = new List<string>(4);
            if (analysis.ProducesHotUpdate)
            {
                outputs.Add("Hot-update DLLs");
            }

            if (analysis.ProducesAssetContent)
            {
                outputs.Add("Asset Content");
            }

            if (analysis.ProducesPlayer)
            {
                outputs.Add("Player");
            }

            if (analysis.IncludesCustomSteps)
            {
                outputs.Add("Custom step outputs");
            }

            return outputs.Count == 0 ? "None" : string.Join(", ", outputs);
        }
    }
}
