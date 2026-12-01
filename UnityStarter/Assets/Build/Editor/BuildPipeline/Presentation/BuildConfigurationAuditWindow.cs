using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Read-only project-wide audit of configuration asset ownership and wiring.</summary>
    public sealed class BuildConfigurationAuditWindow : EditorWindow
    {
        private sealed class Row
        {
            public ScriptableObject Asset;
            public BuildConfigurationUsage Usage;
            public bool Expanded;
        }

        private static readonly Comparison<Row> AssetPathComparison = CompareByAssetPath;

        private readonly List<Row> rows = new List<Row>();
        private readonly StringBuilder labelBuilder = new StringBuilder();
        private Vector2 scrollPosition;
        private string inspectionError;
        private bool issuesOnly;
        private GUIContent titleContentCache;

        private static int CompareByAssetPath(Row left, Row right)
        {
            return string.Compare(
                left.Usage.AssetPath,
                right.Usage.AssetPath,
                StringComparison.Ordinal);
        }

        [MenuItem("Build/Pipeline/Configuration Assets", priority = 7)]
        public static void ShowWindow()
        {
            BuildConfigurationAuditWindow window =
                GetWindow<BuildConfigurationAuditWindow>();
            window.titleContent = new GUIContent(
                "Build Configurations",
                "Inspect build configuration ownership, wiring and script references.");
            window.minSize = new Vector2(640f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContentCache = new GUIContent(
                "Build Configurations",
                "Inspect build configuration ownership, wiring and script references.");
            titleContent = titleContentCache;
            minSize = new Vector2(640f, 420f);
            Refresh();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Build configuration assets", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Lists each configuration asset's role, parameter source, script reference and "
                + "reachable BuildData profiles. The window is read-only.",
                MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh", GUILayout.Width(90f)))
                {
                    Refresh();
                }

                issuesOnly = GUILayout.Toggle(
                    issuesOnly,
                    "Only orphans and broken script references",
                    GUILayout.ExpandWidth(true));
            }

            if (!string.IsNullOrWhiteSpace(inspectionError))
            {
                EditorGUILayout.HelpBox(inspectionError, MessageType.Error);
            }

            int orphanCount = 0;
            int brokenCount = 0;
            for (int index = 0; index < rows.Count; index++)
            {
                Row row = rows[index];
                if (IsIssue(row))
                {
                    orphanCount++;
                }

                if (!row.Usage.ScriptReferenceValid)
                {
                    brokenCount++;
                }
            }

            EditorGUILayout.LabelField(
                $"{rows.Count} configuration asset(s)   |   {orphanCount} orphan(s)   |   "
                + $"{brokenCount} broken script reference(s)",
                EditorStyles.miniLabel);
            EditorGUILayout.Space(4f);

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            try
            {
                foreach (Row row in rows)
                {
                    if (issuesOnly && !IsIssue(row))
                    {
                        continue;
                    }

                    DrawRow(row);
                }
            }
            finally
            {
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawRow(Row row)
        {
            BuildConfigurationUsage usage = row.Usage;
            string status = !usage.ScriptReferenceValid
                ? "BROKEN"
                : usage.IsRoot ? "ROOT"
                : usage.IsWired ? "WIRED" : "ORPHAN";
            string label = $"[{status}]  {usage.Title}   ({usage.TypeName})";
            string detail = string.IsNullOrWhiteSpace(usage.OwnerLabel)
                ? usage.RoleLabel
                : usage.RoleLabel + "  ·  " + usage.OwnerLabel;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    row.Expanded = EditorGUILayout.Foldout(row.Expanded, label, true);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(64f))
                        && row.Asset != null)
                    {
                        Selection.activeObject = row.Asset;
                        EditorGUIUtility.PingObject(row.Asset);
                    }
                }

                EditorGUILayout.LabelField("    " + detail, EditorStyles.miniLabel);
                EditorGUILayout.LabelField("    " + usage.AssetPath, EditorStyles.miniLabel);

                if (!row.Expanded)
                {
                    return;
                }

                EditorGUILayout.Space(3f);
                if (!string.IsNullOrWhiteSpace(usage.Purpose))
                {
                    EditorGUILayout.LabelField(
                        "Purpose: " + usage.Purpose,
                        EditorStyles.wordWrappedMiniLabel);
                }

                if (!string.IsNullOrWhiteSpace(usage.ParameterSource))
                {
                    EditorGUILayout.LabelField(
                        "Real parameters: " + usage.ParameterSource,
                        EditorStyles.wordWrappedMiniLabel);
                }

                EditorGUILayout.LabelField(
                    "Containers: " + JoinLabels(usage.DirectReferences),
                    EditorStyles.wordWrappedMiniLabel);

                EditorGUILayout.LabelField(
                    "Reachable profiles: " + JoinLabels(usage.ProfileReferences),
                    EditorStyles.wordWrappedMiniLabel);

                if (!usage.ScriptReferenceValid)
                {
                    EditorGUILayout.HelpBox(
                        "Saved without a resolvable MonoScript GUID. Recreate the asset after "
                        + "moving its type into a same-named .cs file.",
                        MessageType.Error);
                }

                if (!string.IsNullOrWhiteSpace(usage.WiringHint))
                {
                    EditorGUILayout.HelpBox(usage.WiringHint, MessageType.Info);
                }
            }
        }

        private static bool IsIssue(Row row)
        {
            return !row.Usage.ScriptReferenceValid || !row.Usage.IsWired;
        }

        private string JoinLabels(IReadOnlyList<BuildConfigurationReference> references)
        {
            if (references == null || references.Count == 0)
            {
                return "none";
            }

            labelBuilder.Clear();
            for (int index = 0; index < references.Count; index++)
            {
                if (index > 0)
                {
                    labelBuilder.Append(" | ");
                }

                labelBuilder.Append(references[index].Label ?? string.Empty);
            }

            return labelBuilder.ToString();
        }

        private void Refresh()
        {
            rows.Clear();
            inspectionError = null;
            try
            {
                foreach (BuildConfigurationUsage usage in
                         BuildConfigurationAuthoringIndex.DescribeAll())
                {
                    rows.Add(new Row
                    {
                        Asset = string.IsNullOrWhiteSpace(usage.AssetPath)
                            ? null
                            : AssetDatabase.LoadAssetAtPath<ScriptableObject>(usage.AssetPath),
                        Usage = usage
                    });
                }

                rows.Sort(AssetPathComparison);
            }
            catch (Exception exception)
            {
                inspectionError = "Failed to inspect configuration assets: " + exception.Message;
            }
        }
    }
}
