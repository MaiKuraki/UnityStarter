// Copyright (c) CycloneGames
// Licensed under the MIT License.

using System;
using UnityEditor;
using UnityEngine;
using Handles = UnityEditor.Handles;

namespace CycloneGames.UIFramework.Editor
{
    public struct InspectorFoldoutScope : IDisposable
    {
        private bool disposed;

        internal InspectorFoldoutScope(bool expanded)
        {
            Expanded = expanded;
            disposed = false;
        }

        public bool Expanded { get; }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            EditorGUILayout.Space(2f);
            EditorGUILayout.EndVertical();
        }
    }

    public static class InspectorUiUtility
    {
        private const float HeaderHorizontalPadding = 6f;
        private const float HeaderArrowWidth = 13f;
        private const float BadgeHorizontalPadding = 7f;
        private const float NestedHeaderHorizontalPadding = 6f;
        private const float NestedHeaderHeight = 22f;
        private const float NestedTextGap = 6f;
        private const float NestedMinimumTitleWidth = 72f;
        private const float NestedMinimumSummaryWidth = 120f;
        private const float ResponsiveHorizontalInset = 48f;
        private const float NarrowViewWidth = 360f;

        private static readonly Vector3[] TrianglePoints = new Vector3[3];

        public static readonly Color SetupColor = new Color(0.16f, 0.48f, 0.78f);
        public static readonly Color AssetColor = new Color(0.10f, 0.58f, 0.76f);
        public static readonly Color RuntimeColor = new Color(0.42f, 0.36f, 0.68f);
        public static readonly Color KeyColor = new Color(0.46f, 0.39f, 0.72f);
        public static readonly Color SuccessColor = new Color(0.18f, 0.62f, 0.38f);
        public static readonly Color WarningColor = new Color(0.82f, 0.51f, 0.12f);
        public static readonly Color ErrorColor = new Color(0.78f, 0.26f, 0.24f);
        public static readonly Color NeutralColor = new Color(0.38f, 0.42f, 0.47f);

        private static GUIStyle _titleStyle;
        private static GUIStyle _subtitleStyle;
        private static GUIStyle _foldoutLabelStyle;
        private static GUIStyle _badgeStyle;
        private static GUIStyle _statusLabelStyle;
        private static GUIStyle _statusValueStyle;
        private static GUIStyle _mutedWrappedStyle;
        private static GUIStyle _noticeStyle;
        private static GUIStyle _nestedFoldoutLabelStyle;
        private static GUIStyle _nestedSummaryStyle;
        private static GUIStyle _emptyListStyle;
        private static bool _stylesUseProSkin;

        public static void DrawInspectorTitle(
            string title,
            string subtitle,
            Color accentColor,
            string badge = null,
            Color? badgeColor = null)
        {
            EnsureStyles();

            Rect rect = EditorGUILayout.GetControlRect(false, 46f);
            Color panelColor = EditorGUIUtility.isProSkin
                ? new Color(0.145f, 0.155f, 0.175f, 1f)
                : new Color(0.84f, 0.86f, 0.89f, 1f);
            EditorGUI.DrawRect(rect, panelColor);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), accentColor);
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                new Color(0f, 0f, 0f, 0.24f));

            float badgeWidth = GetBadgeWidth(badge, rect.width);
            Rect titleRect = new Rect(
                rect.x + 12f,
                rect.y + 4f,
                Mathf.Max(0f, rect.width - badgeWidth - 27f),
                20f);
            Rect subtitleRect = new Rect(
                rect.x + 12f,
                rect.y + 24f,
                Mathf.Max(0f, rect.width - 24f),
                17f);
            EditorGUI.LabelField(titleRect, title, _titleStyle);
            EditorGUI.LabelField(
                subtitleRect,
                new GUIContent(subtitle ?? string.Empty, subtitle ?? string.Empty),
                _subtitleStyle);

            if (badgeWidth > 0f)
            {
                Rect badgeRect = new Rect(
                    rect.xMax - badgeWidth - 7f,
                    rect.y + 6f,
                    badgeWidth,
                    18f);
                DrawStatusBadge(badgeRect, badge, badgeColor ?? accentColor);
            }

            EditorGUILayout.Space(4f);
        }

        public static bool DrawFoldoutHeader(
            string title,
            bool foldout,
            Color color,
            string badge = null,
            Color? badgeColor = null,
            string tooltip = null)
        {
            EnsureStyles();

            EditorGUILayout.Space(3f);
            Rect rect = EditorGUILayout.GetControlRect(false, 25f);
            float shade = foldout ? 1f : 0.74f;
            EditorGUI.DrawRect(
                rect,
                new Color(color.r * shade, color.g * shade, color.b * shade, 0.96f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, rect.width, 1f),
                new Color(1f, 1f, 1f, 0.10f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                new Color(0f, 0f, 0f, 0.24f));

            Rect arrowRect = new Rect(
                rect.x + HeaderHorizontalPadding,
                rect.y + 3f,
                HeaderArrowWidth,
                rect.height - 6f);
            float badgeWidth = GetBadgeWidth(badge, rect.width);
            Rect labelRect = new Rect(
                arrowRect.xMax + 3f,
                rect.y,
                Mathf.Max(
                    0f,
                    rect.width - (arrowRect.xMax - rect.x) - badgeWidth - 17f),
                rect.height);

            DrawFoldoutTriangle(arrowRect, foldout);
            EditorGUI.LabelField(
                labelRect,
                new GUIContent(title ?? string.Empty, tooltip ?? string.Empty),
                _foldoutLabelStyle);

            if (badgeWidth > 0f)
            {
                Rect badgeRect = new Rect(
                    rect.xMax - badgeWidth - 5f,
                    rect.y + 4f,
                    badgeWidth,
                    rect.height - 8f);
                DrawStatusBadge(badgeRect, badge, badgeColor ?? color);
            }

            Event current = Event.current;
            if (current != null
                && current.type == EventType.MouseDown
                && current.button == 0
                && rect.Contains(current.mousePosition))
            {
                foldout = !foldout;
                current.Use();
            }

            return foldout;
        }

        public static InspectorFoldoutScope BeginNestedFoldout(
            string title,
            ref bool foldout,
            string badge = null,
            Color? badgeColor = null,
            string summary = null,
            string tooltip = null)
        {
            EnsureStyles();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.Space(1f);
            Rect headerRect = EditorGUILayout.GetControlRect(false, NestedHeaderHeight);
            foldout = DrawNestedFoldoutHeader(
                headerRect,
                foldout,
                new GUIContent(title ?? string.Empty, tooltip ?? string.Empty),
                badge,
                badgeColor,
                summary);
            if (foldout)
            {
                EditorGUILayout.Space(3f);
            }

            return new InspectorFoldoutScope(foldout);
        }

        public static void DrawStringArrayProperty(
            SerializedProperty property,
            string emptyText = "List is Empty",
            string addTooltip = "Add entry")
        {
            if (property == null)
            {
                throw new ArgumentNullException(nameof(property));
            }

            EnsureStyles();

            if (!property.isArray)
            {
                EditorGUILayout.PropertyField(property, GUIContent.none, true);
                return;
            }

            int count = property.arraySize;
            if (count == 0)
            {
                DrawEmptyListPlaceholder(string.IsNullOrEmpty(emptyText) ? "List is Empty" : emptyText);
            }
            else
            {
                for (int index = 0; index < property.arraySize; index++)
                {
                    SerializedProperty element = property.GetArrayElementAtIndex(index);
                    bool remove = false;
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(element, GUIContent.none);
                    if (GUILayout.Button(
                            new GUIContent("-", "Remove entry"),
                            EditorStyles.miniButton,
                            GUILayout.Width(24f)))
                    {
                        remove = true;
                    }

                    EditorGUILayout.EndHorizontal();
                    if (remove)
                    {
                        property.DeleteArrayElementAtIndex(index);
                        index--;
                    }
                }
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(
                    new GUIContent("+", string.IsNullOrEmpty(addTooltip) ? "Add entry" : addTooltip),
                    EditorStyles.miniButton,
                    GUILayout.Width(44f)))
            {
                int index = property.arraySize;
                property.InsertArrayElementAtIndex(index);
                property.GetArrayElementAtIndex(index).stringValue = string.Empty;
            }

            EditorGUILayout.EndHorizontal();
        }

        public static void BeginPanel()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.Space(3f);
        }

        public static void EndPanel()
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.EndVertical();
        }

        public static void DrawStatusBadge(string label, Color color, float width)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 18f, GUILayout.Width(width));
            DrawStatusBadge(rect, label, color);
        }

        public static void DrawStatusBadge(Rect rect, string label, Color color)
        {
            EnsureStyles();

            if (rect.width <= 0f || rect.height <= 0f || string.IsNullOrEmpty(label))
            {
                return;
            }

            EditorGUI.DrawRect(rect, new Color(color.r, color.g, color.b, 0.94f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, rect.width, 1f),
                new Color(1f, 1f, 1f, 0.12f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                new Color(0f, 0f, 0f, 0.20f));

            Rect labelRect = new Rect(
                rect.x + BadgeHorizontalPadding,
                rect.y,
                Mathf.Max(0f, rect.width - BadgeHorizontalPadding * 2f),
                rect.height);
            EditorGUI.LabelField(labelRect, label, _badgeStyle);
        }

        public static void DrawStatusRow(
            string label,
            string value,
            Color valueColor,
            string tooltip = null)
        {
            EnsureStyles();

            GUIContent labelContent = new GUIContent(
                label ?? string.Empty,
                tooltip ?? string.Empty);
            GUIContent valueContent = new GUIContent(
                value ?? string.Empty,
                tooltip ?? string.Empty);
            float labelWidth = _statusLabelStyle.CalcSize(labelContent).x;
            float valueWidth = _statusValueStyle.CalcSize(valueContent).x;
            bool stacked = ShouldStackStatusRow(
                GetEstimatedContentWidth(),
                labelWidth,
                valueWidth);
            Rect rect = EditorGUILayout.GetControlRect(false, stacked ? 36f : 19f);
            Rect markerRect = new Rect(rect.x + 2f, rect.y + 5f, 8f, 8f);
            EditorGUI.DrawRect(markerRect, valueColor);

            if (!stacked)
            {
                float textX = markerRect.xMax + 7f;
                float textWidth = Mathf.Max(0f, rect.xMax - textX - 3f);
                float resolvedValueWidth = Mathf.Clamp(
                    valueWidth + 6f,
                    Mathf.Min(48f, textWidth),
                    textWidth * 0.68f);
                Rect labelRect = new Rect(
                    textX,
                    rect.y,
                    Mathf.Max(0f, textWidth - resolvedValueWidth),
                    19f);
                Rect valueRect = new Rect(
                    labelRect.xMax,
                    rect.y,
                    resolvedValueWidth,
                    19f);
                EditorGUI.LabelField(labelRect, labelContent, _statusLabelStyle);
                DrawColoredLabel(valueRect, valueContent, valueColor, _statusValueStyle);
                return;
            }

            Rect stackedLabelRect = new Rect(
                markerRect.xMax + 7f,
                rect.y,
                Mathf.Max(0f, rect.xMax - markerRect.xMax - 10f),
                18f);
            Rect stackedValueRect = new Rect(
                markerRect.xMax + 7f,
                rect.y + 17f,
                Mathf.Max(0f, rect.xMax - markerRect.xMax - 10f),
                18f);
            EditorGUI.LabelField(stackedLabelRect, labelContent, _statusLabelStyle);
            DrawColoredLabel(stackedValueRect, valueContent, valueColor, _statusValueStyle);
        }

        public static void DrawMutedText(string text)
        {
            EnsureStyles();

            GUIContent content = new GUIContent(
                text ?? string.Empty,
                text ?? string.Empty);
            float availableWidth = Mathf.Max(1f, GetEstimatedContentWidth() - 4f);
            float height = Mathf.Max(
                EditorGUIUtility.singleLineHeight,
                _mutedWrappedStyle.CalcHeight(content, availableWidth));
            Rect rect = EditorGUILayout.GetControlRect(false, height);
            EditorGUI.LabelField(rect, content, _mutedWrappedStyle);
        }

        public static void DrawNotice(string message, Color toneColor)
        {
            EnsureStyles();

            GUIContent content = new GUIContent(
                message ?? string.Empty,
                message ?? string.Empty);
            float availableWidth = Mathf.Max(1f, GetEstimatedContentWidth() - 4f);
            float textWidth = Mathf.Max(1f, availableWidth - 20f);
            float height = Mathf.Max(28f, _noticeStyle.CalcHeight(content, textWidth) + 10f);
            Rect rect = EditorGUILayout.GetControlRect(false, height);

            Color background = EditorGUIUtility.isProSkin
                ? new Color(toneColor.r * 0.20f, toneColor.g * 0.20f, toneColor.b * 0.20f, 0.48f)
                : new Color(
                    Mathf.Lerp(1f, toneColor.r, 0.12f),
                    Mathf.Lerp(1f, toneColor.g, 0.12f),
                    Mathf.Lerp(1f, toneColor.b, 0.12f),
                    1f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), toneColor);
            EditorGUI.LabelField(
                new Rect(
                    rect.x + 10f,
                    rect.y + 5f,
                    Mathf.Max(1f, rect.width - 20f),
                    rect.height - 10f),
                content,
                _noticeStyle);
            EditorGUILayout.Space(2f);
        }

        public static float GetEstimatedContentWidth()
        {
            return Mathf.Max(1f, EditorGUIUtility.currentViewWidth - ResponsiveHorizontalInset);
        }

        public static bool IsNarrowView()
        {
            return EditorGUIUtility.currentViewWidth < NarrowViewWidth;
        }

        public static bool ShouldStackStatusRow(
            float availableWidth,
            float labelWidth,
            float valueWidth)
        {
            const float markerAndSpacing = 30f;
            float required = markerAndSpacing
                + Mathf.Max(0f, labelWidth)
                + Mathf.Max(0f, valueWidth);
            return Mathf.Max(0f, availableWidth) < required;
        }

        private static bool DrawNestedFoldoutHeader(
            Rect headerRect,
            bool expanded,
            GUIContent title,
            string badge,
            Color? badgeColor,
            string summary)
        {
            Rect rect = NormalizeRect(headerRect);
            GUIContent safeTitle = title ?? GUIContent.none;
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.11f, 0.12f, 0.14f, expanded ? 0.72f : 0.52f)
                : new Color(0.76f, 0.78f, 0.81f, expanded ? 0.82f : 0.62f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, rect.width, Mathf.Min(1f, rect.height)),
                new Color(1f, 1f, 1f, 0.08f));
            EditorGUI.DrawRect(
                new Rect(
                    rect.x,
                    Mathf.Max(rect.y, rect.yMax - 1f),
                    rect.width,
                    Mathf.Min(1f, rect.height)),
                new Color(0f, 0f, 0f, 0.20f));

            float horizontalInset = Mathf.Min(
                NestedHeaderHorizontalPadding,
                rect.width * 0.5f);
            Rect arrowRect = new Rect(
                rect.x + horizontalInset,
                rect.y + Mathf.Min(3f, rect.height * 0.5f),
                Mathf.Min(HeaderArrowWidth, Mathf.Max(0f, rect.width - horizontalInset * 2f)),
                Mathf.Min(16f, Mathf.Max(0f, rect.height - 6f)));
            DrawFoldoutTriangle(arrowRect, expanded);

            float textLeft = Mathf.Min(rect.xMax, arrowRect.xMax + 4f);
            float textRight = Mathf.Max(
                textLeft,
                rect.xMax - NestedHeaderHorizontalPadding);
            float desiredTitleWidth = _nestedFoldoutLabelStyle.CalcSize(safeTitle).x;
            float badgeWidth = GetBadgeWidth(badge, rect.width);
            if (badgeWidth > 0f
                && textRight - badgeWidth - NestedTextGap - textLeft
                < Mathf.Max(NestedMinimumTitleWidth, desiredTitleWidth))
            {
                badgeWidth = 0f;
            }

            if (badgeWidth > 0f)
            {
                Rect badgeRect = new Rect(
                    textRight - badgeWidth,
                    rect.y + Mathf.Min(3f, rect.height * 0.5f),
                    badgeWidth,
                    Mathf.Max(0f, Mathf.Min(16f, rect.height - 6f)));
                DrawStatusBadge(badgeRect, badge, badgeColor ?? SetupColor);
                textRight = Mathf.Max(textLeft, badgeRect.xMin - NestedTextGap);
            }

            float availableTextWidth = Mathf.Max(0f, textRight - textLeft);
            float desiredSummaryWidth = string.IsNullOrWhiteSpace(summary)
                ? 0f
                : _nestedSummaryStyle.CalcSize(new GUIContent(summary)).x;
            bool showSummary = !string.IsNullOrWhiteSpace(summary)
                && availableTextWidth
                >= desiredTitleWidth
                    + NestedTextGap
                    + Mathf.Max(NestedMinimumSummaryWidth, desiredSummaryWidth);
            float titleWidth = showSummary ? desiredTitleWidth : availableTextWidth;

            string tooltip = safeTitle.tooltip ?? string.Empty;
            if (!showSummary && !string.IsNullOrWhiteSpace(summary))
            {
                tooltip = string.IsNullOrEmpty(tooltip)
                    ? summary
                    : tooltip + "\n" + summary;
            }

            EditorGUI.LabelField(
                new Rect(textLeft, rect.y, titleWidth, rect.height),
                new GUIContent(safeTitle.text, safeTitle.image, tooltip),
                _nestedFoldoutLabelStyle);
            if (showSummary)
            {
                float summaryLeft = textLeft + titleWidth + NestedTextGap;
                EditorGUI.LabelField(
                    new Rect(
                        summaryLeft,
                        rect.y,
                        Mathf.Max(0f, textRight - summaryLeft),
                        rect.height),
                    new GUIContent(summary, summary),
                    _nestedSummaryStyle);
            }

            Event current = Event.current;
            if (current != null
                && current.type == EventType.MouseDown
                && current.button == 0
                && rect.Contains(current.mousePosition))
            {
                expanded = !expanded;
                current.Use();
            }

            return expanded;
        }

        private static void DrawEmptyListPlaceholder(string emptyText)
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 24f);
            Rect box = new Rect(rect.x + 1f, rect.y, Mathf.Max(0f, rect.width - 2f), rect.height);
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0f, 0f, 0f, 0.18f)
                : new Color(0f, 0f, 0f, 0.04f);
            Color border = EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, 0.06f)
                : new Color(0f, 0f, 0f, 0.12f);
            EditorGUI.DrawRect(box, background);
            EditorGUI.DrawRect(new Rect(box.x, box.y, box.width, 1f), border);
            EditorGUI.DrawRect(new Rect(box.x, box.yMax - 1f, box.width, 1f), border);
            EditorGUI.DrawRect(new Rect(box.x, box.y, 1f, box.height), border);
            EditorGUI.DrawRect(new Rect(box.xMax - 1f, box.y, 1f, box.height), border);
            EditorGUI.LabelField(
                new Rect(box.x + 8f, box.y, Mathf.Max(0f, box.width - 16f), box.height),
                emptyText,
                _emptyListStyle);
        }

        private static float GetBadgeWidth(string label, float availableWidth)
        {
            if (string.IsNullOrEmpty(label) || availableWidth < 150f)
            {
                return 0f;
            }

            return Mathf.Min(
                Mathf.Clamp(28f + label.Length * 6f, 58f, 128f),
                availableWidth * 0.42f);
        }

        private static void DrawColoredLabel(
            Rect rect,
            GUIContent content,
            Color color,
            GUIStyle style)
        {
            Color previousColor = GUI.color;
            GUI.color = color;
            EditorGUI.LabelField(rect, content, style);
            GUI.color = previousColor;
        }

        private static Rect NormalizeRect(Rect rect)
        {
            float xMin = Mathf.Min(rect.xMin, rect.xMax);
            float xMax = Mathf.Max(rect.xMin, rect.xMax);
            float yMin = Mathf.Min(rect.yMin, rect.yMax);
            float yMax = Mathf.Max(rect.yMin, rect.yMax);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static void EnsureStyles()
        {
            bool proSkin = EditorGUIUtility.isProSkin;
            if (_titleStyle != null && _stylesUseProSkin == proSkin)
            {
                return;
            }

            _stylesUseProSkin = proSkin;
            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _subtitleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _foldoutLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = Color.white },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                normal = { textColor = Color.white },
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };

            _statusLabelStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _statusValueStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip
            };

            _mutedWrappedStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal =
                {
                    textColor = proSkin
                        ? new Color(0.66f, 0.69f, 0.73f)
                        : new Color(0.34f, 0.36f, 0.40f)
                }
            };

            _noticeStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                normal =
                {
                    textColor = proSkin
                        ? new Color(0.86f, 0.88f, 0.91f)
                        : new Color(0.15f, 0.16f, 0.18f)
                }
            };

            _nestedFoldoutLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _nestedSummaryStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip,
                normal =
                {
                    textColor = proSkin
                        ? new Color(0.70f, 0.72f, 0.76f)
                        : new Color(0.34f, 0.36f, 0.40f)
                }
            };

            _emptyListStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
        }

        private static void DrawFoldoutTriangle(Rect rect, bool expanded)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            Vector2 center = rect.center;
            if (expanded)
            {
                float halfWidth = Mathf.Min(4f, rect.width * 0.5f);
                float topOffset = Mathf.Min(2f, rect.height * 0.5f);
                float bottomOffset = Mathf.Min(3f, rect.height * 0.5f);
                TrianglePoints[0] = new Vector3(center.x - halfWidth, center.y - topOffset);
                TrianglePoints[1] = new Vector3(center.x + halfWidth, center.y - topOffset);
                TrianglePoints[2] = new Vector3(center.x, center.y + bottomOffset);
            }
            else
            {
                float leftOffset = Mathf.Min(2f, rect.width * 0.5f);
                float rightOffset = Mathf.Min(3f, rect.width * 0.5f);
                float halfHeight = Mathf.Min(4f, rect.height * 0.5f);
                TrianglePoints[0] = new Vector3(center.x - leftOffset, center.y - halfHeight);
                TrianglePoints[1] = new Vector3(center.x - leftOffset, center.y + halfHeight);
                TrianglePoints[2] = new Vector3(center.x + rightOffset, center.y);
            }

            Handles.BeginGUI();
            Color previousColor = Handles.color;
            Handles.color = new Color(0.92f, 0.92f, 0.92f, 0.96f);
            Handles.DrawAAConvexPolygon(TrianglePoints);
            Handles.color = previousColor;
            Handles.EndGUI();
        }
    }
}
