using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    // The usage snapshot is refreshed on demand; the graph walk reads serialized assets.
    internal sealed class BuildConfigurationInspectorState
    {
        private const float KeyColumnWidth = 88f;
        private const float KeyValueGap = 8f;
        private const float ReferenceIndent = 10f;
        private const float SlotIndent = 22f;
        private const float BadgeHeight = 18f;

        private static GUIStyle titleStyle;
        private static GUIStyle keyStyle;
        private static GUIStyle valueStyle;
        private static GUIStyle pathStyle;
        private static GUIStyle slotStyle;
        private static GUIStyle badgeStyle;
        private static bool stylesUseProSkin;

        // Reused across IMGUI repaints; no per-frame allocation.
        private readonly GUIContent valueContent = new GUIContent();
        private readonly GUIContent lineContent = new GUIContent();
        private ScriptableObject target;
        private BuildConfigurationUsage usage;
        private string failure;
        private string directDescription = string.Empty;

        public void Bind(ScriptableObject asset)
        {
            target = asset;
            Refresh();
        }

        public void Refresh()
        {
            failure = null;
            usage = null;
            if (target == null)
            {
                return;
            }

            try
            {
                usage = BuildConfigurationAuthoringIndex.Describe(target);
                directDescription = BuildDirectDescription(usage);
            }
            catch (Exception exception)
            {
                failure = exception.Message;
            }
        }

        public void Draw()
        {
            EnsureStyles();

            if (!string.IsNullOrWhiteSpace(failure))
            {
                EditorGUILayout.HelpBox(
                    "Could not inspect configuration wiring: " + failure,
                    MessageType.Warning);
                DrawFooter();
                return;
            }

            if (usage == null)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            DrawHeader(usage);
            DrawKeyValue("Role", usage.RoleLabel);

            if (!string.IsNullOrWhiteSpace(usage.OwnerLabel))
            {
                DrawKeyValue("Belongs to", usage.OwnerLabel);
            }

            if (!string.IsNullOrWhiteSpace(usage.Purpose))
            {
                DrawKeyValue("Purpose", usage.Purpose);
            }

            if (!string.IsNullOrWhiteSpace(usage.ParameterSource))
            {
                DrawKeyValue("Parameters", usage.ParameterSource);
            }

            DrawWiring(usage);

            if (!string.IsNullOrWhiteSpace(usage.WiringHint))
            {
                BuildInspectorUi.DrawSubsectionLabel("Hint");
                DrawWrappedLine(usage.WiringHint, slotStyle, 0f);
            }

            DrawFooter();
            BuildInspectorUi.EndPanel();
            EditorGUILayout.Space(6f);
        }

        private static void DrawHeader(BuildConfigurationUsage usage)
        {
            string status = !usage.ScriptReferenceValid
                ? "BROKEN"
                : usage.IsRoot ? "ROOT"
                : usage.IsWired ? "WIRED" : "ORPHAN";

            Rect rect = EditorGUILayout.GetControlRect(false, 22f);
            float badgeWidth = Mathf.Clamp(22f + status.Length * 7f, 58f, 96f);
            Rect titleRect = new Rect(
                rect.x,
                rect.y,
                Mathf.Max(1f, rect.width - badgeWidth - 8f),
                rect.height);
            Rect badgeRect = new Rect(
                rect.xMax - badgeWidth,
                rect.y + (rect.height - BadgeHeight) * 0.5f,
                badgeWidth,
                BadgeHeight);

            EditorGUI.LabelField(titleRect, usage.Title, titleStyle);
            Color tone = BuildInspectorUi.GetToneColor(ResolveTone(usage));
            EditorGUI.DrawRect(badgeRect, new Color(tone.r, tone.g, tone.b, 0.92f));
            EditorGUI.LabelField(badgeRect, status, badgeStyle);
            EditorGUILayout.Space(3f);
        }

        private static BuildInspectorTone ResolveTone(BuildConfigurationUsage usage)
        {
            if (!usage.ScriptReferenceValid)
            {
                return BuildInspectorTone.Error;
            }

            if (usage.IsRoot)
            {
                return BuildInspectorTone.Info;
            }

            return usage.IsWired
                ? BuildInspectorTone.Ready
                : BuildInspectorTone.Warning;
        }

        private void DrawKeyValue(string key, string value)
        {
            string safeValue = value ?? string.Empty;
            valueContent.text = safeValue;
            valueContent.tooltip = safeValue;

            if (BuildInspectorUi.IsNarrowInspector())
            {
                EditorGUILayout.LabelField(key, keyStyle);
                EditorGUILayout.LabelField(valueContent, valueStyle);
                EditorGUILayout.Space(2f);
                return;
            }

            float estimatedValueWidth = Mathf.Max(
                1f,
                EditorGUIUtility.currentViewWidth - 48f - KeyColumnWidth - KeyValueGap);
            float height = Mathf.Max(
                EditorGUIUtility.singleLineHeight,
                valueStyle.CalcHeight(valueContent, estimatedValueWidth));
            Rect rect = EditorGUILayout.GetControlRect(false, height);
            float valueWidth = Mathf.Max(1f, rect.width - KeyColumnWidth - KeyValueGap);

            EditorGUI.LabelField(
                new Rect(rect.x, rect.y, KeyColumnWidth, rect.height),
                key,
                keyStyle);
            EditorGUI.LabelField(
                new Rect(
                    rect.x + KeyColumnWidth + KeyValueGap,
                    rect.y,
                    valueWidth,
                    rect.height),
                valueContent,
                valueStyle);
        }

        private void DrawWiring(BuildConfigurationUsage usage)
        {
            BuildInspectorUi.DrawSubsectionLabel("Wiring");

            if (!usage.ScriptReferenceValid)
            {
                EditorGUILayout.HelpBox(
                    "This asset has no resolvable MonoScript reference (m_Script: {fileID: 0}). "
                    + "Recreate it after moving its type into a same-named .cs file.",
                    MessageType.Error);
            }

            if (usage.IsRoot)
            {
                DrawWrappedLine(
                    "Root build profile. Pass it to the Inspector or -pipelineProfile in CI.",
                    valueStyle,
                    0f);
            }
            else if (usage.IsWired)
            {
                DrawWrappedLine(
                    "Reachable from " + usage.ProfileReferences.Count + " build profile(s).",
                    valueStyle,
                    0f);
                DrawReferences(usage.ProfileReferences);
            }
            else
            {
                string detail = usage.DirectReferences.Count == 0
                    ? "No BuildData profile references this asset. It has no effect on builds."
                    : "Held by " + directDescription
                      + ", but that container is not assigned to any BuildData profile.";
                EditorGUILayout.HelpBox(detail, MessageType.Warning);
            }

            if (usage.DirectReferences.Count > 0)
            {
                DrawWrappedLine(
                    "Referenced by " + usage.DirectReferences.Count + " container(s).",
                    valueStyle,
                    0f);
                DrawReferences(usage.DirectReferences);
            }
        }

        private void DrawReferences(
            IReadOnlyList<BuildConfigurationReference> references)
        {
            for (int index = 0; index < references.Count; index++)
            {
                BuildConfigurationReference reference = references[index];
                string path = reference.ContainerAssetPath;
                DrawWrappedLine("·  " + path, pathStyle, ReferenceIndent, path);

                if (!string.IsNullOrWhiteSpace(reference.Slot))
                {
                    DrawWrappedLine(
                        "slot  " + reference.Slot,
                        slotStyle,
                        SlotIndent,
                        reference.Slot);
                }
            }
        }

        private void DrawWrappedLine(
            string text,
            GUIStyle style,
            float indent,
            string tooltip = null)
        {
            lineContent.text = text ?? string.Empty;
            lineContent.tooltip = tooltip ?? string.Empty;
            GUIContent content = lineContent;
            float estimatedWidth = Mathf.Max(
                1f,
                EditorGUIUtility.currentViewWidth - 48f - indent);
            float height = Mathf.Max(
                EditorGUIUtility.singleLineHeight,
                style.CalcHeight(content, estimatedWidth));
            Rect rect = EditorGUILayout.GetControlRect(false, height);
            EditorGUI.LabelField(
                new Rect(
                    rect.x + indent,
                    rect.y,
                    Mathf.Max(1f, rect.width - indent),
                    rect.height),
                content,
                style);
        }

        private void DrawFooter()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(
                        "Refresh wiring",
                        EditorStyles.miniButton,
                        GUILayout.Width(104f)))
                {
                    Refresh();
                }
            }
        }

        private static string BuildDirectDescription(BuildConfigurationUsage usage)
        {
            if (usage == null || usage.DirectReferences.Count == 0)
            {
                return string.Empty;
            }

            var labels = new string[usage.DirectReferences.Count];
            for (int index = 0; index < usage.DirectReferences.Count; index++)
            {
                labels[index] = usage.DirectReferences[index].ContainerAssetPath;
            }

            return string.Join(", ", labels);
        }

        private static void EnsureStyles()
        {
            bool proSkin = EditorGUIUtility.isProSkin;
            if (titleStyle != null && stylesUseProSkin == proSkin)
            {
                return;
            }

            stylesUseProSkin = proSkin;
            titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            keyStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Clip
            };
            valueStyle = new GUIStyle(EditorStyles.label)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            pathStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            slotStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            slotStyle.normal.textColor = proSkin
                ? new Color(0.64f, 0.67f, 0.72f)
                : new Color(0.42f, 0.45f, 0.50f);
            badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };
        }
    }
}
