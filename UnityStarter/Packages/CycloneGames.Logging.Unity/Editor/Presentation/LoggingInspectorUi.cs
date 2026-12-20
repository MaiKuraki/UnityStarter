#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Handles = UnityEditor.Handles;

namespace CycloneGames.Logging.Unity.Editor
{
    internal enum LoggingInspectorTone : byte
    {
        Neutral = 0,
        Info = 1,
        Ready = 2,
        Warning = 3,
        Error = 4,
        Busy = 5,
        Disabled = 6
    }

    internal enum LoggingInspectorFieldLayoutMode : byte
    {
        Inline = 0,
        Stacked = 1,
        Vertical = 2
    }

    internal readonly struct LoggingInspectorStatus
    {
        internal LoggingInspectorStatus(
            LoggingInspectorTone tone,
            string label,
            string tooltip = null)
        {
            Tone = tone;
            Label = label ?? string.Empty;
            Tooltip = tooltip ?? string.Empty;
        }

        internal LoggingInspectorTone Tone { get; }
        internal string Label { get; }
        internal string Tooltip { get; }
    }

    internal readonly struct LoggingInspectorLabelWidthScope : IDisposable
    {
        private readonly float previousLabelWidth;

        internal LoggingInspectorLabelWidthScope(float availableWidth)
        {
            previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Min(
                previousLabelWidth,
                LoggingInspectorUi.ResolveLabelWidth(availableWidth, previousLabelWidth));
        }

        public void Dispose()
        {
            EditorGUIUtility.labelWidth = previousLabelWidth;
        }
    }

    internal struct LoggingInspectorOuterContentScope : IDisposable
    {
        private bool disposed;

        internal LoggingInspectorOuterContentScope(float leftGutterReduction)
        {
            disposed = false;
            EditorGUILayout.BeginHorizontal(GUIStyle.none);
            GUILayout.Space(-Mathf.Max(0f, leftGutterReduction));
            EditorGUILayout.BeginVertical(GUIStyle.none);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }
    }

    internal struct LoggingInspectorFoldoutScope : IDisposable
    {
        private bool disposed;

        internal LoggingInspectorFoldoutScope(bool expanded)
        {
            Expanded = expanded;
            disposed = false;
        }

        internal bool Expanded { get; }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            EditorGUILayout.EndVertical();
        }
    }

    /// <summary>Cached IMGUI primitives for the Logging inspector; repaint paths avoid per-frame managed allocations.</summary>
#if UNITY_6000_7_OR_NEWER
    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class LoggingInspectorUi
    {
        internal const float OuterLeftGutterReduction = 8f;

        internal static readonly Color LoggingColor = new Color(0.10f, 0.52f, 0.62f);
        internal static readonly Color ProcessingColor = new Color(0.16f, 0.48f, 0.78f);
        internal static readonly Color RegistrationColor = new Color(0.18f, 0.60f, 0.38f);
        internal static readonly Color FileColor = new Color(0.76f, 0.45f, 0.13f);
        internal static readonly Color FilterColor = new Color(0.48f, 0.34f, 0.68f);

        private const int TextContentCacheCapacity = 256;
        private const int CompositeTextContentCacheCapacity = 128;
        private const int LabelWidthCacheCapacity = 128;
        private const int NestedMeasureCacheCapacity = 128;

        private static readonly Dictionary<GuiTextKey, GUIContent> TextContentCache =
            new Dictionary<GuiTextKey, GUIContent>();
        private static readonly Dictionary<GuiCompositeTextKey, GUIContent> CompositeTextContentCache =
            new Dictionary<GuiCompositeTextKey, GUIContent>();
        private static readonly Dictionary<string, float> LabelWidthCache =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> NestedTitleWidthCache =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> NestedSummaryWidthCache =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private readonly struct GuiTextKey : IEquatable<GuiTextKey>
        {
            internal GuiTextKey(string text, string tooltip)
            {
                Text = text ?? string.Empty;
                Tooltip = tooltip ?? string.Empty;
            }

            internal string Text { get; }
            internal string Tooltip { get; }

            public bool Equals(GuiTextKey other)
            {
                return string.Equals(Text, other.Text, StringComparison.Ordinal)
                    && string.Equals(Tooltip, other.Tooltip, StringComparison.Ordinal);
            }

            public override bool Equals(object value)
            {
                return value is GuiTextKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                int hash = StringComparer.Ordinal.GetHashCode(Text);
                return (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Tooltip);
            }
        }

        private readonly struct GuiCompositeTextKey : IEquatable<GuiCompositeTextKey>
        {
            internal GuiCompositeTextKey(
                string text,
                string tooltip,
                string hiddenSummary,
                string hiddenStatusLabel,
                string hiddenStatusTooltip)
            {
                Text = text ?? string.Empty;
                Tooltip = tooltip ?? string.Empty;
                HiddenSummary = hiddenSummary ?? string.Empty;
                HiddenStatusLabel = hiddenStatusLabel ?? string.Empty;
                HiddenStatusTooltip = hiddenStatusTooltip ?? string.Empty;
            }

            internal string Text { get; }
            internal string Tooltip { get; }
            internal string HiddenSummary { get; }
            internal string HiddenStatusLabel { get; }
            internal string HiddenStatusTooltip { get; }

            public bool Equals(GuiCompositeTextKey other)
            {
                return string.Equals(Text, other.Text, StringComparison.Ordinal)
                    && string.Equals(Tooltip, other.Tooltip, StringComparison.Ordinal)
                    && string.Equals(HiddenSummary, other.HiddenSummary, StringComparison.Ordinal)
                    && string.Equals(HiddenStatusLabel, other.HiddenStatusLabel, StringComparison.Ordinal)
                    && string.Equals(HiddenStatusTooltip, other.HiddenStatusTooltip, StringComparison.Ordinal);
            }

            public override bool Equals(object value)
            {
                return value is GuiCompositeTextKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                int hash = StringComparer.Ordinal.GetHashCode(Text);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Tooltip);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(HiddenSummary);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(HiddenStatusLabel);
                return (hash * 397) ^ StringComparer.Ordinal.GetHashCode(HiddenStatusTooltip);
            }
        }

        private const float HeaderHorizontalPadding = 6f;
        private const float HeaderArrowWidth = 13f;
        private const float BadgeHorizontalPadding = 7f;
        private const float MinimumObjectFieldWidth = 112f;
        private const float ResponsiveHorizontalInset = 48f;
        private const float NestedHeaderHorizontalPadding = 6f;
        private const float NestedHeaderHeight = 22f;
        private const float NestedMinimumTitleWidth = 72f;
        private const float NestedMinimumSummaryWidth = 180f;
        private const float NestedTextGap = 6f;

        private static readonly Vector3[] TrianglePoints = new Vector3[3];

        private static GUIStyle titleStyle;
        private static GUIStyle subtitleStyle;
        private static GUIStyle foldoutLabelStyle;
        private static GUIStyle headerSummaryStyle;
        private static GUIStyle badgeStyle;
        private static GUIStyle mutedWrappedStyle;
        private static GUIStyle noticeStyle;
        private static GUIStyle nestedFoldoutLabelStyle;
        private static GUIStyle nestedSummaryStyle;
        private static GUIStyle primaryActionStyle;
        private static GUIStyle panelStyle;
        private static GUIStyle nestedPanelStyle;
        private static GUIStyle contextBadgeStyle;
        private static bool stylesUseProSkin;

        internal static void DrawInspectorTitle(
            string title,
            string subtitle,
            Color accentColor,
            LoggingInspectorStatus status,
            string contextLabel = null,
            LoggingInspectorTone contextTone = LoggingInspectorTone.Neutral,
            string contextTooltip = null)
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

            float badgeWidth = GetBadgeWidth(status.Label, rect.width);
            float contextWidth = GetContextBadgeWidth(contextLabel, rect.width);
            Rect titleRect = new Rect(
                rect.x + 12f,
                rect.y + 4f,
                Mathf.Max(0f, rect.width - badgeWidth - 27f),
                20f);
            Rect subtitleRect = new Rect(
                rect.x + 12f,
                rect.y + 24f,
                Mathf.Max(0f, rect.width - 24f - (contextWidth > 0f ? contextWidth + 8f : 0f)),
                17f);
            EditorGUI.LabelField(titleRect, GetTextContent(title, null), titleStyle);
            EditorGUI.LabelField(
                subtitleRect,
                GetTextContent(subtitle, subtitle),
                subtitleStyle);

            if (badgeWidth > 0f)
            {
                Rect badgeRect = new Rect(
                    rect.xMax - badgeWidth - 7f,
                    rect.y + 6f,
                    badgeWidth,
                    18f);
                DrawStatusBadge(badgeRect, status);
            }

            if (contextWidth > 0f && !string.IsNullOrEmpty(contextLabel))
            {
                Rect contextRect = new Rect(
                    rect.xMax - contextWidth - 7f,
                    rect.y + 23f,
                    contextWidth,
                    17f);
                Color toneColor = GetToneColor(contextTone);
                Color fill = EditorGUIUtility.isProSkin
                    ? new Color(toneColor.r, toneColor.g, toneColor.b, 0.24f)
                    : new Color(toneColor.r, toneColor.g, toneColor.b, 0.14f);
                EditorGUI.DrawRect(contextRect, fill);
                EditorGUI.DrawRect(
                    new Rect(contextRect.x, contextRect.y, 2f, contextRect.height),
                    toneColor);
                EditorGUI.LabelField(
                    new Rect(
                        contextRect.x + 6f,
                        contextRect.y,
                        Mathf.Max(0f, contextRect.width - 9f),
                        contextRect.height),
                    GetTextContent(contextLabel, contextTooltip),
                    contextBadgeStyle);
            }

            EditorGUILayout.Space(2f);
        }

        internal static bool DrawFoldoutHeader(
            string title,
            bool expanded,
            Color accentColor,
            LoggingInspectorStatus status = default,
            string tooltip = null,
            string summary = null)
        {
            EnsureStyles();

            EditorGUILayout.Space(2f);
            Rect rect = EditorGUILayout.GetControlRect(false, 25f);
            float shade = expanded ? 1f : 0.74f;
            EditorGUI.DrawRect(
                rect,
                new Color(
                    accentColor.r * shade,
                    accentColor.g * shade,
                    accentColor.b * shade,
                    0.96f));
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
            float badgeWidth = GetBadgeWidth(status.Label, rect.width);
            Rect badgeRect = default;
            float rightEdge = rect.xMax - 5f;
            if (badgeWidth > 0f)
            {
                badgeRect = new Rect(
                    rightEdge - badgeWidth,
                    rect.y + 4f,
                    badgeWidth,
                    rect.height - 8f);
                rightEdge = badgeRect.xMin - 8f;
            }

            float labelLeft = arrowRect.xMax + 3f;
            float summaryWidth = 0f;
            bool hasSummary = !string.IsNullOrWhiteSpace(summary);
            if (hasSummary)
            {
                float available = rightEdge - labelLeft;
                summaryWidth = Mathf.Min(260f, available * 0.45f);
                if (summaryWidth < 48f)
                {
                    hasSummary = false;
                    summaryWidth = 0f;
                }
            }

            Rect summaryRect = hasSummary
                ? new Rect(rightEdge - summaryWidth, rect.y, summaryWidth, rect.height)
                : default;
            float labelRight = hasSummary
                ? summaryRect.xMin - 8f
                : rightEdge;
            Rect labelRect = new Rect(
                labelLeft,
                rect.y,
                Mathf.Max(0f, labelRight - labelLeft),
                rect.height);

            DrawFoldoutTriangle(arrowRect, expanded);
            GUIContent labelContent = hasSummary
                ? GetTextContent(title, tooltip)
                : GetCompositeTextContent(title, tooltip, summary, null, null);
            EditorGUI.LabelField(labelRect, labelContent, foldoutLabelStyle);
            if (hasSummary)
            {
                EditorGUI.LabelField(
                    summaryRect,
                    GetTextContent(summary, summary),
                    headerSummaryStyle);
            }

            if (badgeWidth > 0f)
            {
                DrawStatusBadge(badgeRect, status);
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

        internal static LoggingInspectorFoldoutScope BeginNestedFoldout(
            GUIContent title,
            bool expanded,
            LoggingInspectorStatus status = default,
            string summary = null)
        {
            EnsureStyles();
            EditorGUILayout.BeginVertical(nestedPanelStyle);
            try
            {
                Rect headerRect = EditorGUILayout.GetControlRect(
                    hasLabel: false,
                    height: NestedHeaderHeight);
                expanded = DrawNestedFoldoutHeader(
                    headerRect,
                    expanded,
                    title,
                    status,
                    summary);
                if (expanded)
                {
                    EditorGUILayout.Space(2f);
                }

                return new LoggingInspectorFoldoutScope(expanded);
            }
            catch
            {
                EditorGUILayout.EndVertical();
                throw;
            }
        }

        internal static void BeginPanel()
        {
            EnsureStyles();
            EditorGUILayout.BeginVertical(panelStyle);
        }

        internal static void EndPanel()
        {
            EditorGUILayout.EndVertical();
        }

        internal static void DrawSubsectionLabel(
            string label,
            bool addTopSpacing = true)
        {
            if (addTopSpacing)
            {
                EditorGUILayout.Space(2f);
            }

            Rect rect = EditorGUILayout.GetControlRect(
                hasLabel: false,
                height: EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(
                rect,
                GetTextContent(label, null),
                EditorStyles.miniBoldLabel);
        }

        internal static LoggingInspectorLabelWidthScope BeginResponsiveLabelWidth()
        {
            return new LoggingInspectorLabelWidthScope(EditorGUIUtility.currentViewWidth);
        }

        internal static LoggingInspectorOuterContentScope BeginOuterContent()
        {
            return new LoggingInspectorOuterContentScope(OuterLeftGutterReduction);
        }

        internal static void DrawResponsivePropertyField(
            SerializedProperty property,
            GUIContent label,
            float minimumFieldWidth = MinimumObjectFieldWidth)
        {
            if (property == null)
            {
                throw new ArgumentNullException(nameof(property));
            }

            GUIContent safeLabel = label ?? GUIContent.none;
            float requiredLabelWidth = MeasureLabelWidth(safeLabel);
            LoggingInspectorFieldLayoutMode layout = ResolveFieldLayout(
                GetEstimatedContentWidth(),
                requiredLabelWidth,
                minimumFieldWidth);
            if (layout != LoggingInspectorFieldLayoutMode.Inline)
            {
                EditorGUILayout.LabelField(safeLabel, EditorStyles.label);
                EditorGUILayout.PropertyField(property, GUIContent.none, true);
                return;
            }

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = Mathf.Max(
                    previousLabelWidth,
                    requiredLabelWidth);
                EditorGUILayout.PropertyField(property, safeLabel, true);
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }
        }

        internal static void DrawMutedText(string text)
        {
            EnsureStyles();
            GUIContent content = GetTextContent(text, null);
            float availableWidth = Mathf.Max(1f, EditorGUIUtility.currentViewWidth - 54f);
            float height = Mathf.Max(
                EditorGUIUtility.singleLineHeight,
                mutedWrappedStyle.CalcHeight(content, availableWidth));
            Rect rect = EditorGUILayout.GetControlRect(false, height);
            EditorGUI.LabelField(rect, content, mutedWrappedStyle);
        }

        internal static void DrawNotice(string message, LoggingInspectorTone tone)
        {
            EnsureStyles();

            GUIContent content = GetTextContent(message, null);
            float availableWidth = Mathf.Max(1f, EditorGUIUtility.currentViewWidth - 54f);
            float textWidth = Mathf.Max(1f, availableWidth - 20f);
            float height = Mathf.Max(28f, noticeStyle.CalcHeight(content, textWidth) + 10f);
            Rect rect = EditorGUILayout.GetControlRect(false, height);

            Color toneColor = GetToneColor(tone);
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
                new Rect(rect.x + 10f, rect.y + 5f, Mathf.Max(1f, rect.width - 20f), rect.height - 10f),
                content,
                noticeStyle);
            EditorGUILayout.Space(1f);
        }

        internal static bool DrawPrimaryAction(GUIContent content, bool enabled = true)
        {
            EnsureStyles();
            Rect rect = EditorGUILayout.GetControlRect(false, 30f);
            using (new EditorGUI.DisabledScope(!enabled))
            using (new GuiBackgroundColorScope(GetPrimaryActionTint(EditorGUIUtility.isProSkin)))
            {
                return GUI.Button(rect, content, primaryActionStyle);
            }
        }

        internal static float ResolveLabelWidth(
            float availableWidth,
            float defaultLabelWidth = 150f)
        {
            const float minimum = 86f;
            const float standard = 150f;
            float safeWidth = Mathf.Max(0f, availableWidth);
            float safeDefault = Mathf.Max(minimum, defaultLabelWidth);
            if (safeWidth <= 280f)
            {
                return Mathf.Min(minimum, safeDefault);
            }

            if (safeWidth < 440f)
            {
                float progress = Mathf.InverseLerp(280f, 440f, safeWidth);
                return Mathf.Min(
                    Mathf.Lerp(minimum, standard, progress),
                    safeDefault);
            }

            return Mathf.Min(standard, safeDefault);
        }

        internal static LoggingInspectorFieldLayoutMode ResolveFieldLayout(
            float availableWidth,
            float inlineLabelWidth = 104f,
            float minimumFieldWidth = MinimumObjectFieldWidth)
        {
            float safeWidth = Mathf.Max(0f, availableWidth);
            float safeLabelWidth = Mathf.Max(0f, inlineLabelWidth);
            float safeFieldWidth = Mathf.Max(1f, minimumFieldWidth);
            return safeWidth >= safeLabelWidth + safeFieldWidth
                ? LoggingInspectorFieldLayoutMode.Inline
                : safeWidth >= safeFieldWidth
                    ? LoggingInspectorFieldLayoutMode.Stacked
                    : LoggingInspectorFieldLayoutMode.Vertical;
        }

        internal static Color GetPrimaryActionTint(bool proSkin)
        {
            return proSkin
                ? new Color(0.48f, 0.95f, 0.62f)
                : new Color(0.36f, 0.78f, 0.48f);
        }

        internal static Color GetToneColor(LoggingInspectorTone tone)
        {
            switch (tone)
            {
                case LoggingInspectorTone.Info:
                    return new Color(0.20f, 0.58f, 0.82f);
                case LoggingInspectorTone.Ready:
                    return new Color(0.18f, 0.66f, 0.40f);
                case LoggingInspectorTone.Warning:
                    return new Color(0.88f, 0.55f, 0.12f);
                case LoggingInspectorTone.Error:
                    return new Color(0.82f, 0.24f, 0.22f);
                case LoggingInspectorTone.Busy:
                    return new Color(0.28f, 0.52f, 0.86f);
                case LoggingInspectorTone.Disabled:
                    return new Color(0.42f, 0.44f, 0.48f);
                default:
                    return new Color(0.48f, 0.51f, 0.56f);
            }
        }

        private static void DrawStatusBadge(Rect rect, LoggingInspectorStatus status)
        {
            if (rect.width <= 0f || rect.height <= 0f || string.IsNullOrEmpty(status.Label))
            {
                return;
            }

            EnsureStyles();
            Color color = GetToneColor(status.Tone);
            EditorGUI.DrawRect(rect, new Color(color.r, color.g, color.b, 0.94f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.y, rect.width, 1f),
                new Color(1f, 1f, 1f, 0.12f));
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
                new Color(0f, 0f, 0f, 0.20f));
            EditorGUI.LabelField(
                new Rect(
                    rect.x + BadgeHorizontalPadding,
                    rect.y,
                    Mathf.Max(0f, rect.width - BadgeHorizontalPadding * 2f),
                    rect.height),
                GetTextContent(status.Label, status.Tooltip),
                badgeStyle);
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

        private static float GetContextBadgeWidth(string label, float availableWidth)
        {
            if (string.IsNullOrEmpty(label) || availableWidth < 220f)
            {
                return 0f;
            }

            return Mathf.Min(
                Mathf.Clamp(22f + label.Length * 6.2f, 48f, 150f),
                availableWidth * 0.40f);
        }

        private static float GetEstimatedContentWidth()
        {
            return Mathf.Max(
                1f,
                EditorGUIUtility.currentViewWidth - ResponsiveHorizontalInset);
        }

        private static bool DrawNestedFoldoutHeader(
            Rect headerRect,
            bool expanded,
            GUIContent title,
            LoggingInspectorStatus status,
            string summary)
        {
            EnsureStyles();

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

            Rect arrowRect = GetNestedFoldoutArrowRect(rect);
            DrawFoldoutTriangle(arrowRect, expanded);

            float textLeft = Mathf.Min(rect.xMax, arrowRect.xMax + 4f);
            float textRight = Mathf.Max(
                textLeft,
                rect.xMax - NestedHeaderHorizontalPadding);
            float desiredTitleWidth = MeasureNestedTextWidth(
                safeTitle.text,
                nestedFoldoutLabelStyle,
                NestedTitleWidthCache);
            float badgeWidth = GetBadgeWidth(status.Label, rect.width);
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
                DrawStatusBadge(badgeRect, status);
                textRight = Mathf.Max(textLeft, badgeRect.xMin - NestedTextGap);
            }

            float availableTextWidth = Mathf.Max(0f, textRight - textLeft);
            GUIContent summaryContent = string.IsNullOrWhiteSpace(summary)
                ? null
                : GetTextContent(summary, summary);
            float desiredSummaryWidth = summaryContent == null
                ? 0f
                : MeasureNestedTextWidth(
                    summary,
                    nestedSummaryStyle,
                    NestedSummaryWidthCache);
            bool showSummary = summaryContent != null
                && availableTextWidth
                    >= desiredTitleWidth
                        + NestedTextGap
                        + Mathf.Max(NestedMinimumSummaryWidth, desiredSummaryWidth);
            float titleWidth = showSummary
                ? desiredTitleWidth
                : availableTextWidth;

            string hiddenStatusLabel = null;
            string hiddenStatusTooltip = null;
            if (badgeWidth <= 0f && !string.IsNullOrWhiteSpace(status.Label))
            {
                hiddenStatusLabel = status.Label;
                hiddenStatusTooltip = status.Tooltip;
            }

            EditorGUI.LabelField(
                new Rect(textLeft, rect.y, titleWidth, rect.height),
                GetCompositeTextContent(
                    safeTitle.text,
                    safeTitle.tooltip,
                    showSummary ? null : summary,
                    hiddenStatusLabel,
                    hiddenStatusTooltip),
                nestedFoldoutLabelStyle);
            if (showSummary)
            {
                float summaryLeft = textLeft + titleWidth + NestedTextGap;
                EditorGUI.LabelField(
                    new Rect(
                        summaryLeft,
                        rect.y,
                        Mathf.Max(0f, textRight - summaryLeft),
                        rect.height),
                    summaryContent,
                    nestedSummaryStyle);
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

        private static Rect GetNestedFoldoutArrowRect(Rect headerRect)
        {
            Rect normalized = NormalizeRect(headerRect);
            float horizontalInset = Mathf.Min(
                NestedHeaderHorizontalPadding,
                normalized.width * 0.5f);
            float verticalInset = Mathf.Min(3f, normalized.height * 0.5f);
            float width = Mathf.Min(
                HeaderArrowWidth,
                Mathf.Max(0f, normalized.width - horizontalInset * 2f));
            float height = Mathf.Min(
                16f,
                Mathf.Max(0f, normalized.height - verticalInset * 2f));
            return new Rect(
                normalized.xMin + horizontalInset,
                normalized.yMin + verticalInset,
                width,
                height);
        }

        private static Rect NormalizeRect(Rect rect)
        {
            float xMin = Mathf.Min(rect.xMin, rect.xMax);
            float xMax = Mathf.Max(rect.xMin, rect.xMax);
            float yMin = Mathf.Min(rect.yMin, rect.yMax);
            float yMax = Mathf.Max(rect.yMin, rect.yMax);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static GUIContent GetTextContent(
            string text,
            string tooltip)
        {
            string safeText = text ?? string.Empty;
            string safeTooltip = tooltip ?? string.Empty;
            var key = new GuiTextKey(safeText, safeTooltip);
            if (TextContentCache.TryGetValue(key, out GUIContent content))
            {
                return content;
            }

            if (TextContentCache.Count >= TextContentCacheCapacity)
            {
                TextContentCache.Clear();
            }

            content = new GUIContent(safeText, safeTooltip);
            TextContentCache.Add(key, content);
            return content;
        }

        private static GUIContent GetCompositeTextContent(
            string text,
            string tooltip,
            string hiddenSummary,
            string hiddenStatusLabel,
            string hiddenStatusTooltip)
        {
            var key = new GuiCompositeTextKey(
                text,
                tooltip,
                hiddenSummary,
                hiddenStatusLabel,
                hiddenStatusTooltip);
            if (CompositeTextContentCache.TryGetValue(key, out GUIContent content))
            {
                return content;
            }

            if (CompositeTextContentCache.Count >= CompositeTextContentCacheCapacity)
            {
                CompositeTextContentCache.Clear();
            }

            string combinedTooltip = string.Empty;
            AppendTooltipLine(ref combinedTooltip, tooltip);
            AppendTooltipLine(ref combinedTooltip, hiddenSummary);
            if (!string.IsNullOrEmpty(hiddenStatusLabel))
            {
                string statusLine = string.IsNullOrEmpty(hiddenStatusTooltip)
                    ? hiddenStatusLabel
                    : hiddenStatusLabel + ": " + hiddenStatusTooltip;
                AppendTooltipLine(ref combinedTooltip, statusLine);
            }

            content = new GUIContent(text ?? string.Empty, combinedTooltip);
            CompositeTextContentCache.Add(key, content);
            return content;
        }

        private static void AppendTooltipLine(ref string target, string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            target = string.IsNullOrEmpty(target)
                ? line
                : target + "\n" + line;
        }

        private static float MeasureNestedTextWidth(
            string text,
            GUIStyle style,
            Dictionary<string, float> cache)
        {
            string safeText = text ?? string.Empty;
            if (safeText.Length == 0)
            {
                return 0f;
            }

            if (cache.TryGetValue(safeText, out float width))
            {
                return width;
            }

            if (cache.Count >= NestedMeasureCacheCapacity)
            {
                cache.Clear();
            }

            width = style.CalcSize(new GUIContent(safeText)).x;
            cache.Add(safeText, width);
            return width;
        }

        private static float MeasureLabelWidth(GUIContent content)
        {
            if (content == null || content == GUIContent.none)
            {
                return 0f;
            }

            string text = content.text ?? string.Empty;
            if (LabelWidthCache.TryGetValue(text, out float width))
            {
                return width;
            }

            if (LabelWidthCache.Count >= LabelWidthCacheCapacity)
            {
                LabelWidthCache.Clear();
            }

            width = Mathf.Ceil(EditorStyles.label.CalcSize(content).x) + 4f;
            LabelWidthCache.Add(text, width);
            return width;
        }

        private static void EnsureStyles()
        {
            bool proSkin = EditorGUIUtility.isProSkin;
            if (titleStyle != null && stylesUseProSkin == proSkin)
            {
                return;
            }

            stylesUseProSkin = proSkin;
            LabelWidthCache.Clear();
            NestedTitleWidthCache.Clear();
            NestedSummaryWidthCache.Clear();
            titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            subtitleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            foldoutLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = Color.white },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            headerSummaryStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip,
                normal =
                {
                    textColor = proSkin
                        ? new Color(0.90f, 0.94f, 0.97f, 0.88f)
                        : new Color(1f, 1f, 1f, 0.92f)
                }
            };
            badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                normal = { textColor = Color.white },
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
            mutedWrappedStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            noticeStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            nestedFoldoutLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            nestedSummaryStyle = new GUIStyle(EditorStyles.miniLabel)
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
            primaryActionStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
            primaryActionStyle.normal.textColor = Color.white;
            primaryActionStyle.hover.textColor = Color.white;
            primaryActionStyle.active.textColor = Color.white;
            primaryActionStyle.focused.textColor = Color.white;
            contextBadgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            // Keep native helpBox chrome but tighten default padding/margins around nested headers.
            panelStyle = new GUIStyle(EditorStyles.helpBox)
            {
                margin = new RectOffset(0, 0, 0, 2),
                padding = new RectOffset(4, 4, 2, 2)
            };
            nestedPanelStyle = new GUIStyle(EditorStyles.helpBox)
            {
                margin = new RectOffset(0, 0, 0, 3),
                padding = new RectOffset(3, 3, 1, 2)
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

        private readonly struct GuiBackgroundColorScope : IDisposable
        {
            private readonly Color previousColor;

            internal GuiBackgroundColorScope(Color color)
            {
                previousColor = GUI.backgroundColor;
                GUI.backgroundColor = color;
            }

            public void Dispose()
            {
                GUI.backgroundColor = previousColor;
            }
        }
    }
}
#endif
