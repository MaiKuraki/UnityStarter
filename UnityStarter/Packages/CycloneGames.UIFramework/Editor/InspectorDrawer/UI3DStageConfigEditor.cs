using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CycloneGames.UIFramework.Stage3D;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor
{
    [CustomEditor(typeof(UI3DStageConfig), true)]
    [CanEditMultipleObjects]
    public sealed class UI3DStageConfigEditor : UnityEditor.Editor
    {
        internal enum StageTierPreset
        {
            P360p = 0,
            P540p = 1,
            P720p = 2,
            P1080p = 3,
            Default16To9 = 4,
        }

        private const int MinDimension = 16;
        private const int MaxDimension = 4096;
        private const int MinActiveInstances = 1;
        private const int MaxActiveInstances = 64;
        private const int MinIdleRetention = 0;
        private const int MaxIdleRetention = 8;
        private const double CacheRefreshIntervalSeconds = 0.5;
        private const long KilobyteBytes = 1024L;
        private const long MegabyteBytes = 1048576L;

        private static readonly int[] ClearFlagValues =
        {
            (int)CameraClearFlags.SolidColor,
            (int)CameraClearFlags.Depth,
            (int)CameraClearFlags.Nothing,
        };

        private static readonly int[] DepthValues = { 0, 16, 24 };
        private static readonly int[] AntiAliasingValues = { 1, 2, 4, 8 };

        private static readonly GUIContent[] ClearFlagOptions =
        {
            new GUIContent("Solid Color", "Clear color and depth to Background Color."),
            new GUIContent("Depth", "Clear depth only, preserving the previous color buffer."),
            new GUIContent("Nothing", "Do not clear color or depth buffers."),
        };

        private static readonly GUIContent[] DepthOptions =
        {
            new GUIContent("0 (No Depth)", "No depth buffer."),
            new GUIContent("16-bit", "16-bit depth buffer."),
            new GUIContent("24-bit", "24-bit depth buffer."),
        };

        private static readonly GUIContent[] AntiAliasingOptions =
        {
            new GUIContent("1 (Off)", "No multisample anti-aliasing."),
            new GUIContent("2 (2x MSAA)", "2x multisample anti-aliasing."),
            new GUIContent("4 (4x MSAA)", "4x multisample anti-aliasing."),
            new GUIContent("8 (8x MSAA)", "8x multisample anti-aliasing."),
        };

        private static readonly UI3DStageTextureTier[] AddTierCandidates =
        {
            new UI3DStageTextureTier(1024, 576, 24),
            new UI3DStageTextureTier(1280, 720, 24),
            new UI3DStageTextureTier(1920, 1080, 24),
            new UI3DStageTextureTier(960, 540, 24),
            new UI3DStageTextureTier(768, 432, 24),
            new UI3DStageTextureTier(640, 360, 24),
            new UI3DStageTextureTier(512, 288, 24),
        };

        private static readonly GUIContent StageIdContent = new GUIContent(
            "Stage Id",
            "Stable identifier used as the pool budget key (maxActiveInstances is counted per Stage Id).");
        private static readonly GUIContent ModelPrefabContent = new GUIContent(
            "Model Prefab",
            "Optional prefab instantiated by the panel under Stage Root on activation and destroyed on Release.");
        private static readonly GUIContent FieldOfViewContent = new GUIContent(
            "Field of View",
            "Stage camera vertical field of view in degrees. Valid range: greater than 0 and less than 180.");
        private static readonly GUIContent NearClipContent = new GUIContent(
            "Near Clip Plane",
            "Must be positive and smaller than Far Clip Plane.");
        private static readonly GUIContent FarClipContent = new GUIContent(
            "Far Clip Plane",
            "Must be greater than Near Clip Plane.");
        private static readonly GUIContent ClearFlagsContent = new GUIContent(
            "Clear Flags",
            "Only Solid Color, Depth and Nothing are valid for stage cameras; Skybox is rejected by validation.");
        private static readonly GUIContent BackgroundColorContent = new GUIContent(
            "Background Color",
            "Used only when Clear Flags is Solid Color.");
        private static readonly GUIContent ApplyToKeyLightContent = new GUIContent(
            "Apply to Key Light",
            "When disabled, stage activation leaves the panel's key light untouched.");
        private static readonly GUIContent KeyLightColorContent = new GUIContent(
            "Key Light Color",
            "Color applied to the stage key light when Apply to Key Light is enabled.");
        private static readonly GUIContent KeyLightIntensityContent = new GUIContent(
            "Key Light Intensity",
            "Must be finite and greater than or equal to 0.");
        private static readonly GUIContent KeyLightEulerContent = new GUIContent(
            "Light Direction (Euler)",
            "Local Euler rotation applied to the key light transform.");
        private static readonly GUIContent KeyLightShadowsContent = new GUIContent(
            "Key Light Shadows",
            "Allowed values: None, Hard or Soft.");
        private static readonly GUIContent EnableVolumeContent = new GUIContent(
            "Enable Stage Volume",
            "Enables stage volume override when the stage camera renders.");
        private static readonly GUIContent VolumeWeightContent = new GUIContent(
            "Volume Weight",
            "Valid range: 0 to 1.");
        private static readonly GUIContent VolumePriorityContent = new GUIContent(
            "Volume Priority",
            "Valid range: -100 to 100.");
        private static readonly GUIContent AddTierContent = new GUIContent(
            "+ Add Tier",
            "Append a sensible default tier (about 1.5x the last tier or the next standard 16:9 size). Undo supported.");
        private static readonly GUIContent PresetsContent = new GUIContent(
            "Presets",
            "Replace all texture tiers with a standard preset. Undo supported.");
        private static readonly GUIContent RemoveDuplicatesContent = new GUIContent(
            "Remove Duplicates",
            "Remove duplicate (width, height, depth) entries, keeping the first occurrence of each tier. Undo supported.");
        private static readonly GUIContent RemoveTierContent = new GUIContent(
            "-",
            "Remove this tier. Disabled when only one tier remains.");
        private static readonly GUIContent RefreshModeContent = new GUIContent(
            "Refresh Mode",
            "Continuous renders every frame; Dirty Frame renders only after RequestRedraw; Frame Limited renders on a fixed frame interval.");
        private static readonly GUIContent RefreshIntervalContent = new GUIContent(
            "Refresh Interval Frames",
            "Used only in Frame Limited mode (1-120 frames).");
        private static readonly GUIContent AntiAliasingContent = new GUIContent(
            "Anti Aliasing (MSAA)",
            "RenderTexture anti-aliasing samples. Must be 1, 2, 4 or 8.");
        private static readonly GUIContent UseHdrContent = new GUIContent(
            "Use HDR Format",
            "Allocates RenderTextures with RenderTextureFormat.DefaultHDR instead of ARGB32. Does not force post-processing or a custom material.");
        private static readonly GUIContent MaxActiveInstancesContent = new GUIContent(
            "Max Active Instances",
            "Maximum concurrent active stage panels sharing this Stage Id on the same pool (1-64).");
        private static readonly GUIContent OverflowPolicyContent = new GUIContent(
            "Overflow Policy",
            "Admission policy once Max Active Instances stages with the same Stage Id are already active.");
        private static readonly GUIContent IdleRetentionContent = new GUIContent(
            "Idle Texture Retention Per Tier",
            "Idle RenderTextures kept per unique (width, height, depth) tier for reuse on the pool (0-8).");

        private static readonly GUIContent Preset360Content = new GUIContent("360p (640 x 360)", "Replace tiers with one 640 x 360, depth 24 tier.");
        private static readonly GUIContent Preset540Content = new GUIContent("540p (960 x 540)", "Replace tiers with one 960 x 540, depth 24 tier.");
        private static readonly GUIContent Preset720Content = new GUIContent("720p (1280 x 720)", "Replace tiers with one 1280 x 720, depth 24 tier.");
        private static readonly GUIContent Preset1080Content = new GUIContent("1080p (1920 x 1080)", "Replace tiers with one 1920 x 1080, depth 24 tier.");
        private static readonly GUIContent PresetDefaultContent = new GUIContent(
            "Default 16:9 (512 / 768 / 1024 widths)",
            "Replace tiers with 512x288, 768x432 and 1024x576, all depth 24.");

        private static readonly string[] HandledTopLevelFields =
        {
            "stageId",
            "stageModelPrefab",
            "fieldOfView",
            "nearClipPlane",
            "farClipPlane",
            "clearFlags",
            "backgroundColor",
            "lighting",
            "volume",
            "textureTiers",
            "antiAliasing",
            "useHdrFormat",
            "refreshMode",
            "refreshIntervalFrames",
            "maxActiveInstances",
            "overflowPolicy",
            "idleTextureRetentionPerTier",
        };

        private SerializedProperty _stageId;
        private SerializedProperty _stageModelPrefab;
        private SerializedProperty _fieldOfView;
        private SerializedProperty _nearClipPlane;
        private SerializedProperty _farClipPlane;
        private SerializedProperty _clearFlags;
        private SerializedProperty _backgroundColor;
        private SerializedProperty _lightingApply;
        private SerializedProperty _lightingColor;
        private SerializedProperty _lightingIntensity;
        private SerializedProperty _lightingEuler;
        private SerializedProperty _lightingShadows;
        private SerializedProperty _volumeEnabled;
        private SerializedProperty _volumeWeight;
        private SerializedProperty _volumePriority;
        private SerializedProperty _textureTiers;
        private SerializedProperty _antiAliasing;
        private SerializedProperty _useHdrFormat;
        private SerializedProperty _refreshMode;
        private SerializedProperty _refreshIntervalFrames;
        private SerializedProperty _maxActiveInstances;
        private SerializedProperty _overflowPolicy;
        private SerializedProperty _idleTextureRetentionPerTier;

        private bool _showStageAndModel = true;
        private bool _showCamera = true;
        private bool _showLighting = true;
        private bool _showVolume = true;
        private bool _showTiers = true;
        private bool _showRefreshAndBudget = true;
        private bool _hdrSupported;
        private double _nextCacheRefreshTime;

        private readonly List<string> _validationErrors = new List<string>(32);
        private readonly List<UI3DStageTextureTier> _uniqueTiersScratch = new List<UI3DStageTextureTier>(16);
        private readonly StringBuilder _summaryBuilder = new StringBuilder(160);
        private string[] _tierSummaries = new string[8];
        private string[] _tierDuplicateNotices = new string[8];
        private GUIContent[] _tierRowLabels = new GUIContent[8];
        private string _tierCountBadge = "0 tiers";
        private string _idleRetentionSummary = string.Empty;
        private string _activeBudgetSummary = string.Empty;
        private string _refreshRateSummary = string.Empty;
        private int _cachedTierCount;
        private bool _hasDuplicateTiers;
        private bool _lastDrawCompleted;
        private GenericMenu.MenuFunction2 _presetMenuCallback;

        internal IReadOnlyList<string> ValidationErrors
        {
            get
            {
                RefreshCachesNow();
                return _validationErrors;
            }
        }

        internal int ValidationErrorCount
        {
            get
            {
                RefreshCachesNow();
                return _validationErrors.Count;
            }
        }

        internal bool HasDuplicateTiers
        {
            get
            {
                RefreshCachesNow();
                return _hasDuplicateTiers;
            }
        }

        internal bool LastDrawCompleted => _lastDrawCompleted;

        private void OnEnable()
        {
            _stageId = serializedObject.FindProperty("stageId");
            _stageModelPrefab = serializedObject.FindProperty("stageModelPrefab");
            _fieldOfView = serializedObject.FindProperty("fieldOfView");
            _nearClipPlane = serializedObject.FindProperty("nearClipPlane");
            _farClipPlane = serializedObject.FindProperty("farClipPlane");
            _clearFlags = serializedObject.FindProperty("clearFlags");
            _backgroundColor = serializedObject.FindProperty("backgroundColor");
            _lightingApply = serializedObject.FindProperty("lighting.applyToKeyLight");
            _lightingColor = serializedObject.FindProperty("lighting.keyLightColor");
            _lightingIntensity = serializedObject.FindProperty("lighting.keyLightIntensity");
            _lightingEuler = serializedObject.FindProperty("lighting.keyLightEulerAngles");
            _lightingShadows = serializedObject.FindProperty("lighting.keyLightShadows");
            _volumeEnabled = serializedObject.FindProperty("volume.enabled");
            _volumeWeight = serializedObject.FindProperty("volume.weight");
            _volumePriority = serializedObject.FindProperty("volume.priority");
            _textureTiers = serializedObject.FindProperty("textureTiers");
            _antiAliasing = serializedObject.FindProperty("antiAliasing");
            _useHdrFormat = serializedObject.FindProperty("useHdrFormat");
            _refreshMode = serializedObject.FindProperty("refreshMode");
            _refreshIntervalFrames = serializedObject.FindProperty("refreshIntervalFrames");
            _maxActiveInstances = serializedObject.FindProperty("maxActiveInstances");
            _overflowPolicy = serializedObject.FindProperty("overflowPolicy");
            _idleTextureRetentionPerTier = serializedObject.FindProperty("idleTextureRetentionPerTier");

            _hdrSupported = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR);
            _presetMenuCallback = ApplyPresetFromMenu;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            RefreshCachesNow();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
        }

        public override void OnInspectorGUI()
        {
            _lastDrawCompleted = false;
            if (target == null)
            {
                return;
            }

            serializedObject.Update();
            double now = EditorApplication.timeSinceStartup;
            Event currentEvent = Event.current;
            if (now >= _nextCacheRefreshTime
                && (currentEvent == null || currentEvent.type == EventType.Repaint))
            {
                RefreshCachesNow();
            }

            bool hasErrors = _validationErrors.Count > 0;
            InspectorUiUtility.DrawInspectorTitle(
                "3D Stage Config",
                serializedObject.isEditingMultipleObjects
                    ? "Editing multiple stage configurations"
                    : "RenderTexture stage camera, lighting, texture tiers and refresh budget",
                InspectorUiUtility.AssetColor,
                hasErrors ? "INVALID" : "VALID",
                hasErrors ? InspectorUiUtility.ErrorColor : InspectorUiUtility.SuccessColor);

            if (hasErrors)
            {
                InspectorUiUtility.BeginPanel();
                for (int index = 0; index < _validationErrors.Count; index++)
                {
                    InspectorUiUtility.DrawNotice(_validationErrors[index], InspectorUiUtility.ErrorColor);
                }

                InspectorUiUtility.EndPanel();
            }
            else
            {
                InspectorUiUtility.DrawNotice(
                    "All stage settings satisfy validation constraints.",
                    InspectorUiUtility.SuccessColor);
            }

            DrawStageAndModelSection();
            DrawCameraSection();
            DrawLightingSection();
            DrawVolumeSection();
            DrawTextureTiersSection();
            DrawRefreshAndBudgetSection();
            DrawUnhandledProperties();

            if (serializedObject.ApplyModifiedProperties())
            {
                RefreshCachesNow();
            }

            _lastDrawCompleted = true;
        }

        internal static long EstimateSingleSampleBytes(int width, int height, int depth, bool useHdrFormat)
        {
            if (width <= 0 || height <= 0)
            {
                return 0L;
            }

            long colorBytes = useHdrFormat ? 8L : 4L;
            long depthBytes = depth > 0 ? depth / 8L : 0L;
            return (long)width * (long)height * (colorBytes + depthBytes);
        }

        internal static long EstimateTierBytes(int width, int height, int depth, int antiAliasing, bool useHdrFormat)
        {
            int samples = antiAliasing == 2 || antiAliasing == 4 || antiAliasing == 8
                ? antiAliasing
                : 1;
            return EstimateSingleSampleBytes(width, height, depth, useHdrFormat) * samples;
        }

        internal static int ComputeGcd(int a, int b)
        {
            if (a < 0)
            {
                a = -a;
            }

            if (b < 0)
            {
                b = -b;
            }

            while (b != 0)
            {
                int remainder = a % b;
                a = b;
                b = remainder;
            }

            return a <= 0 ? 1 : a;
        }

        internal static int MapClearFlagsToOptionIndex(int value)
        {
            return MapValueToOptionIndex(value, ClearFlagValues);
        }

        internal static int MapDepthToOptionIndex(int value)
        {
            return MapValueToOptionIndex(value, DepthValues);
        }

        internal static int MapAntiAliasingToOptionIndex(int value)
        {
            return MapValueToOptionIndex(value, AntiAliasingValues);
        }

        internal string GetTierSummaryText(int index)
        {
            RefreshCachesNow();
            if (index < 0 || index >= _cachedTierCount)
            {
                return string.Empty;
            }

            return _tierSummaries[index] ?? string.Empty;
        }

        internal string GetTierDuplicateText(int index)
        {
            RefreshCachesNow();
            if (index < 0 || index >= _cachedTierCount)
            {
                return string.Empty;
            }

            return _tierDuplicateNotices[index] ?? string.Empty;
        }

        // Pair one Undo.RecordObjects per batch with ApplyModifiedPropertiesWithoutUndo so a single Undo restores every target.
        internal void AddTier()
        {
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, "Add Stage Texture Tier");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (targets[targetIndex] is UI3DStageConfig config)
                {
                    using (var singleObject = new SerializedObject(config))
                    {
                        singleObject.Update();
                        SerializedProperty tiers = singleObject.FindProperty("textureTiers");
                        if (tiers == null)
                        {
                            continue;
                        }

                        UI3DStageTextureTier next = ResolveNextTier(config);
                        int insertAt = Mathf.Max(0, tiers.arraySize);
                        tiers.InsertArrayElementAtIndex(insertAt);
                        WriteTierElement(tiers.GetArrayElementAtIndex(insertAt), next);
                        singleObject.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(config);
                    }
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
        }

        internal void RemoveTierAt(int index)
        {
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, "Remove Stage Texture Tier");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (targets[targetIndex] is UI3DStageConfig config)
                {
                    using (var singleObject = new SerializedObject(config))
                    {
                        singleObject.Update();
                        SerializedProperty tiers = singleObject.FindProperty("textureTiers");
                        if (tiers != null && tiers.arraySize > 1 && index >= 0 && index < tiers.arraySize)
                        {
                            tiers.DeleteArrayElementAtIndex(index);
                            singleObject.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(config);
                        }
                    }
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
        }

        internal void RemoveDuplicates()
        {
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, "Remove Duplicate Stage Texture Tiers");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (!(targets[targetIndex] is UI3DStageConfig config))
                {
                    continue;
                }

                using (var singleObject = new SerializedObject(config))
                {
                    singleObject.Update();
                    SerializedProperty tiers = singleObject.FindProperty("textureTiers");
                    if (tiers == null || tiers.arraySize <= 1)
                    {
                        continue;
                    }

                    _uniqueTiersScratch.Clear();
                    for (int index = 0; index < tiers.arraySize; index++)
                    {
                        UI3DStageTextureTier candidate = ReadTierElement(tiers.GetArrayElementAtIndex(index));
                        bool alreadyKept = false;
                        for (int keptIndex = 0; keptIndex < _uniqueTiersScratch.Count; keptIndex++)
                        {
                            if (_uniqueTiersScratch[keptIndex].Equals(candidate))
                            {
                                alreadyKept = true;
                                break;
                            }
                        }

                        if (!alreadyKept)
                        {
                            _uniqueTiersScratch.Add(candidate);
                        }
                    }

                    if (_uniqueTiersScratch.Count != tiers.arraySize)
                    {
                        tiers.arraySize = _uniqueTiersScratch.Count;
                        for (int index = 0; index < _uniqueTiersScratch.Count; index++)
                        {
                            WriteTierElement(tiers.GetArrayElementAtIndex(index), _uniqueTiersScratch[index]);
                        }

                        singleObject.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(config);
                    }
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
        }

        internal void ApplyPreset(StageTierPreset preset)
        {
            UI3DStageTextureTier[] presetTiers = CreatePresetTiers(preset);
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, "Apply Stage Texture Preset");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (!(targets[targetIndex] is UI3DStageConfig config))
                {
                    continue;
                }

                using (var singleObject = new SerializedObject(config))
                {
                    singleObject.Update();
                    SerializedProperty tiers = singleObject.FindProperty("textureTiers");
                    if (tiers == null)
                    {
                        continue;
                    }

                    tiers.arraySize = presetTiers.Length;
                    for (int index = 0; index < presetTiers.Length; index++)
                    {
                        WriteTierElement(tiers.GetArrayElementAtIndex(index), presetTiers[index]);
                    }

                    singleObject.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(config);
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
        }

        internal bool ApplyClearFlags(int value)
        {
            if (MapClearFlagsToOptionIndex(value) < 0)
            {
                return false;
            }

            ApplyIntFieldToTargets("Change Stage Clear Flags", "clearFlags", value);
            return true;
        }

        internal bool ApplyAntiAliasing(int value)
        {
            if (MapAntiAliasingToOptionIndex(value) < 0)
            {
                return false;
            }

            ApplyIntFieldToTargets("Change Stage Anti Aliasing", "antiAliasing", value);
            return true;
        }

        internal bool ApplyTierDepth(int tierIndex, int depth)
        {
            if (MapDepthToOptionIndex(depth) < 0 || tierIndex < 0)
            {
                return false;
            }

            bool changedAny = false;
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, "Change Stage Tier Depth");
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (!(targets[targetIndex] is UI3DStageConfig config))
                {
                    continue;
                }

                using (var singleObject = new SerializedObject(config))
                {
                    singleObject.Update();
                    SerializedProperty tiers = singleObject.FindProperty("textureTiers");
                    if (tiers == null || tierIndex >= tiers.arraySize)
                    {
                        continue;
                    }

                    tiers.GetArrayElementAtIndex(tierIndex).FindPropertyRelative("depth").intValue = depth;
                    singleObject.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(config);
                    changedAny = true;
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
            return changedAny;
        }

        private static UI3DStageTextureTier[] CreatePresetTiers(StageTierPreset preset)
        {
            switch (preset)
            {
                case StageTierPreset.P360p:
                    return new[] { new UI3DStageTextureTier(640, 360, 24) };
                case StageTierPreset.P540p:
                    return new[] { new UI3DStageTextureTier(960, 540, 24) };
                case StageTierPreset.P720p:
                    return new[] { new UI3DStageTextureTier(1280, 720, 24) };
                case StageTierPreset.P1080p:
                    return new[] { new UI3DStageTextureTier(1920, 1080, 24) };
                default:
                    return new[]
                    {
                        new UI3DStageTextureTier(512, 288, 24),
                        new UI3DStageTextureTier(768, 432, 24),
                        new UI3DStageTextureTier(1024, 576, 24),
                    };
            }
        }

        private static UI3DStageTextureTier ReadTierElement(SerializedProperty element)
        {
            return new UI3DStageTextureTier(
                element.FindPropertyRelative("width").intValue,
                element.FindPropertyRelative("height").intValue,
                element.FindPropertyRelative("depth").intValue);
        }

        private static void WriteTierElement(SerializedProperty element, in UI3DStageTextureTier tier)
        {
            element.FindPropertyRelative("width").intValue = tier.width;
            element.FindPropertyRelative("height").intValue = tier.height;
            element.FindPropertyRelative("depth").intValue = tier.depth;
        }

        private static int MapValueToOptionIndex(int value, int[] options)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (options[index] == value)
                {
                    return index;
                }
            }

            return -1;
        }

        private static UI3DStageTextureTier ResolveNextTier(UI3DStageConfig config)
        {
            UI3DStageTextureTier[] existing = config.TextureTiers;
            UI3DStageTextureTier candidate;
            if (existing != null && existing.Length > 0)
            {
                UI3DStageTextureTier last = existing[existing.Length - 1];
                int width = Mathf.Clamp(RoundToEven(last.width * 1.5f), MinDimension, MaxDimension);
                int height = Mathf.Clamp(RoundToEven(last.height * 1.5f), MinDimension, MaxDimension);
                int depth = last.depth == 0 || last.depth == 16 || last.depth == 24 ? last.depth : 24;
                candidate = new UI3DStageTextureTier(width, height, depth);
            }
            else
            {
                candidate = new UI3DStageTextureTier(1024, 576, 24);
            }

            if (!ContainsTier(existing, candidate))
            {
                return candidate;
            }

            for (int index = 0; index < AddTierCandidates.Length; index++)
            {
                if (!ContainsTier(existing, AddTierCandidates[index]))
                {
                    return AddTierCandidates[index];
                }
            }

            return candidate;
        }

        private static int RoundToEven(float value)
        {
            return Mathf.Max(2, Mathf.RoundToInt(value * 0.5f) * 2);
        }

        private static bool ContainsTier(UI3DStageTextureTier[] tiers, UI3DStageTextureTier candidate)
        {
            if (tiers == null)
            {
                return false;
            }

            for (int index = 0; index < tiers.Length; index++)
            {
                if (tiers[index].Equals(candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AppendByteSize(StringBuilder builder, long bytes)
        {
            if (bytes < 0L)
            {
                bytes = 0L;
            }

            if (bytes >= MegabyteBytes)
            {
                builder.Append(((double)bytes / MegabyteBytes).ToString("0.00", CultureInfo.InvariantCulture));
                builder.Append(" MB");
                return;
            }

            builder.Append(((double)bytes / KilobyteBytes).ToString("0.0", CultureInfo.InvariantCulture));
            builder.Append(" KB");
        }

        private void ApplyIntFieldToTargets(string undoLabel, string propertyPath, int value)
        {
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(targets, undoLabel);
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (!(targets[targetIndex] is UI3DStageConfig config))
                {
                    continue;
                }

                using (var singleObject = new SerializedObject(config))
                {
                    singleObject.Update();
                    SerializedProperty property = singleObject.FindProperty(propertyPath);
                    if (property == null)
                    {
                        continue;
                    }

                    property.intValue = value;
                    singleObject.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(config);
                }
            }

            serializedObject.Update();
            RefreshCachesNow();
        }

        private void DrawStageAndModelSection()
        {
            _showStageAndModel = InspectorUiUtility.DrawFoldoutHeader(
                "Stage & Model",
                _showStageAndModel,
                InspectorUiUtility.SetupColor);
            if (!_showStageAndModel)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(_stageId, StageIdContent);
            InspectorUiUtility.DrawMutedText("Used as the pool budget key (per Stage Id), logs and stage identity; not an asset path.");
            if (!_stageId.hasMultipleDifferentValues && string.IsNullOrWhiteSpace(_stageId.stringValue))
            {
                InspectorUiUtility.DrawNotice("Stage Id is empty or contains leading/trailing whitespace.", InspectorUiUtility.ErrorColor);
            }

            EditorGUI.BeginChangeCheck();
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = _stageModelPrefab.hasMultipleDifferentValues;
            UnityEngine.Object selectedPrefab = EditorGUILayout.ObjectField(
                ModelPrefabContent,
                _stageModelPrefab.objectReferenceValue,
                typeof(GameObject),
                false);
            EditorGUI.showMixedValue = previousMixed;
            if (EditorGUI.EndChangeCheck())
            {
                _stageModelPrefab.objectReferenceValue = selectedPrefab;
            }

            InspectorUiUtility.DrawMutedText(
                "Optional prefab instantiated under Stage Root on activation and destroyed on Release (local transform reset, effective layer applied). When empty, authored Stage Root children and runtime AttachVisual models are shown.");
            if (!_stageModelPrefab.hasMultipleDifferentValues && _stageModelPrefab.objectReferenceValue != null)
            {
                GameObject prefab = _stageModelPrefab.objectReferenceValue as GameObject;
                if (prefab != null && prefab.GetComponentInChildren<Renderer>(true) == null)
                {
                    InspectorUiUtility.DrawNotice(
                        "Model Prefab has no Renderer in its hierarchy; validation requires a visual Renderer.",
                        InspectorUiUtility.ErrorColor);
                }
            }

            InspectorUiUtility.EndPanel();
        }

        private void DrawCameraSection()
        {
            _showCamera = InspectorUiUtility.DrawFoldoutHeader(
                "Camera",
                _showCamera,
                InspectorUiUtility.AssetColor);
            if (!_showCamera)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(_fieldOfView, FieldOfViewContent);
            InspectorUiUtility.DrawMutedText("Valid range: greater than 0 and less than 180 degrees (common preview range 10-90).");
            EditorGUILayout.PropertyField(_nearClipPlane, NearClipContent);
            EditorGUILayout.PropertyField(_farClipPlane, FarClipContent);
            if (!_nearClipPlane.hasMultipleDifferentValues
                && !_farClipPlane.hasMultipleDifferentValues
                && (_nearClipPlane.floatValue <= 0f || _farClipPlane.floatValue <= _nearClipPlane.floatValue))
            {
                InspectorUiUtility.DrawNotice(
                    "Clip planes require 0 < Near Clip Plane < Far Clip Plane.",
                    InspectorUiUtility.ErrorColor);
            }

            if (DrawOptionPopup(ClearFlagsContent, _clearFlags, ClearFlagOptions, ClearFlagValues, out int clearValue))
            {
                ApplyClearFlags(clearValue);
            }

            if (!_clearFlags.hasMultipleDifferentValues && MapClearFlagsToOptionIndex(_clearFlags.intValue) < 0)
            {
                InspectorUiUtility.DrawNotice(
                    "Current Clear Flags value is not allowed; choose Solid Color, Depth or Nothing.",
                    InspectorUiUtility.ErrorColor);
            }

            using (new EditorGUI.DisabledScope(!_clearFlags.hasMultipleDifferentValues
                && _clearFlags.intValue != (int)CameraClearFlags.SolidColor))
            {
                EditorGUILayout.PropertyField(_backgroundColor, BackgroundColorContent);
            }

            InspectorUiUtility.DrawMutedText("Only used when Clear Flags is Solid Color.");
            InspectorUiUtility.EndPanel();
        }

        private void DrawLightingSection()
        {
            _showLighting = InspectorUiUtility.DrawFoldoutHeader(
                "Key Light",
                _showLighting,
                InspectorUiUtility.KeyColor);
            if (!_showLighting)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(_lightingApply, ApplyToKeyLightContent);
            using (new EditorGUI.DisabledScope(!_lightingApply.hasMultipleDifferentValues && !_lightingApply.boolValue))
            {
                EditorGUILayout.PropertyField(_lightingColor, KeyLightColorContent);
                EditorGUILayout.PropertyField(_lightingIntensity, KeyLightIntensityContent);
                EditorGUILayout.PropertyField(_lightingEuler, KeyLightEulerContent);
                EditorGUILayout.PropertyField(_lightingShadows, KeyLightShadowsContent);
            }

            InspectorUiUtility.DrawMutedText("Parameters remain visible when Apply to Key Light is off and are applied on activation only when enabled.");
            InspectorUiUtility.EndPanel();
        }

        private void DrawVolumeSection()
        {
            _showVolume = InspectorUiUtility.DrawFoldoutHeader(
                "Stage Volume",
                _showVolume,
                InspectorUiUtility.RuntimeColor);
            if (!_showVolume)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(_volumeEnabled, EnableVolumeContent);
            using (new EditorGUI.DisabledScope(!_volumeEnabled.hasMultipleDifferentValues && !_volumeEnabled.boolValue))
            {
                EditorGUILayout.Slider(_volumeWeight, 0f, 1f, VolumeWeightContent);
                EditorGUILayout.PropertyField(_volumePriority, VolumePriorityContent);
            }

            InspectorUiUtility.DrawMutedText(
                "The panel toggles Enable Stage Volume only. Set weight and priority on the Volume component; priority valid range is -100 to 100.");
            InspectorUiUtility.EndPanel();
        }

        private void DrawTextureTiersSection()
        {
            string badge = _textureTiers.hasMultipleDifferentValues ? "MULTI" : _tierCountBadge;
            _showTiers = InspectorUiUtility.DrawFoldoutHeader(
                "Render Texture Tiers",
                _showTiers,
                InspectorUiUtility.AssetColor,
                badge,
                InspectorUiUtility.AssetColor);
            if (!_showTiers)
            {
                return;
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(AddTierContent, GUILayout.MinWidth(90f)))
            {
                AddTier();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button(PresetsContent, GUILayout.MinWidth(80f)))
            {
                ShowPresetMenu();
            }

            if (_hasDuplicateTiers && GUILayout.Button(RemoveDuplicatesContent, GUILayout.MinWidth(130f)))
            {
                RemoveDuplicates();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
            InspectorUiUtility.DrawMutedText(
                "Width and Height: 16-4096. Depth: 0, 16 or 24. Tiers must be unique. Size estimate = width x height x (color bytes + depth/8) x MSAA samples.");

            InspectorUiUtility.BeginPanel();
            int tierCount = _textureTiers.arraySize;
            EnsureTierLabelCapacity(tierCount);
            for (int index = 0; index < tierCount; index++)
            {
                SerializedProperty element = _textureTiers.GetArrayElementAtIndex(index);
                SerializedProperty widthProperty = element.FindPropertyRelative("width");
                SerializedProperty heightProperty = element.FindPropertyRelative("height");
                SerializedProperty depthProperty = element.FindPropertyRelative("depth");

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(_tierRowLabels[index], GUILayout.Width(56f));
                EditorGUILayout.PropertyField(widthProperty, GUIContent.none, GUILayout.MinWidth(48f));
                EditorGUILayout.PropertyField(heightProperty, GUIContent.none, GUILayout.MinWidth(48f));

                int depthSelection = depthProperty.hasMultipleDifferentValues
                    ? 0
                    : MapDepthToOptionIndex(depthProperty.intValue);
                EditorGUI.BeginChangeCheck();
                bool previousMixed = EditorGUI.showMixedValue;
                EditorGUI.showMixedValue = depthProperty.hasMultipleDifferentValues;
                Rect depthRect = EditorGUILayout.GetControlRect(GUILayout.MinWidth(92f), GUILayout.MaxWidth(120f));
                int depthPicked = EditorGUI.Popup(depthRect, depthSelection, DepthOptions);
                EditorGUI.showMixedValue = previousMixed;
                if (EditorGUI.EndChangeCheck()
                    && depthPicked >= 0
                    && depthPicked < DepthValues.Length
                    && ApplyTierDepth(index, DepthValues[depthPicked]))
                {
                    EditorGUILayout.EndHorizontal();
                    GUIUtility.ExitGUI();
                }

                bool canRemove = !_textureTiers.hasMultipleDifferentValues && tierCount > 1;
                using (new EditorGUI.DisabledScope(!canRemove))
                {
                    if (GUILayout.Button(RemoveTierContent, GUILayout.Width(24f)))
                    {
                        RemoveTierAt(index);
                        EditorGUILayout.EndHorizontal();
                        GUIUtility.ExitGUI();
                    }
                }

                EditorGUILayout.EndHorizontal();

                if (index < _tierSummaries.Length && !string.IsNullOrEmpty(_tierSummaries[index]))
                {
                    InspectorUiUtility.DrawMutedText(_tierSummaries[index]);
                }

                if (index < _tierDuplicateNotices.Length
                    && !string.IsNullOrEmpty(_tierDuplicateNotices[index]))
                {
                    InspectorUiUtility.DrawNotice(_tierDuplicateNotices[index], InspectorUiUtility.WarningColor);
                }
            }

            InspectorUiUtility.EndPanel();
        }

        private void DrawRefreshAndBudgetSection()
        {
            _showRefreshAndBudget = InspectorUiUtility.DrawFoldoutHeader(
                "Refresh, Anti-Aliasing & Budget",
                _showRefreshAndBudget,
                InspectorUiUtility.RuntimeColor);
            if (!_showRefreshAndBudget)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(_refreshMode, RefreshModeContent);
            InspectorUiUtility.DrawMutedText(
                "Continuous renders every frame; Dirty Frame renders only when RequestRedraw is called; Frame Limited renders once every Refresh Interval Frames frames.");

            using (new EditorGUI.DisabledScope(!_refreshMode.hasMultipleDifferentValues
                && _refreshMode.intValue != (int)UI3DStageRefreshMode.FrameLimited))
            {
                EditorGUILayout.PropertyField(_refreshIntervalFrames, RefreshIntervalContent);
            }

            InspectorUiUtility.DrawMutedText("Used only in Frame Limited mode (1-120 frames).");
            if (!_refreshMode.hasMultipleDifferentValues
                && _refreshMode.intValue == (int)UI3DStageRefreshMode.FrameLimited
                && !string.IsNullOrEmpty(_refreshRateSummary))
            {
                InspectorUiUtility.DrawMutedText(_refreshRateSummary);
            }

            if (DrawOptionPopup(AntiAliasingContent, _antiAliasing, AntiAliasingOptions, AntiAliasingValues, out int msaaValue))
            {
                ApplyAntiAliasing(msaaValue);
            }

            if (_antiAliasing.hasMultipleDifferentValues || _antiAliasing.intValue > 1)
            {
                InspectorUiUtility.DrawMutedText(
                    "MSAA increases RenderTexture memory and resolve cost; if camera post-processing is enabled, confirm the URP camera resolve behavior.");
            }

            EditorGUILayout.PropertyField(_useHdrFormat, UseHdrContent);
            InspectorUiUtility.DrawMutedText(
                "HDR uses DefaultHDR (8 bytes per color pixel versus 4 for LDR); it does not force post-processing or any custom material.");
            if (_useHdrFormat.boolValue && !_hdrSupported)
            {
                InspectorUiUtility.DrawNotice(
                    "This graphics device reports DefaultHDR RenderTexture format unsupported. Verify target hardware support.",
                    InspectorUiUtility.WarningColor);
            }

            EditorGUILayout.IntSlider(_maxActiveInstances, MinActiveInstances, MaxActiveInstances, MaxActiveInstancesContent);
            InspectorUiUtility.DrawMutedText(
                "Maximum number of concurrently active panels sharing the same Stage Id on one pool.");

            EditorGUILayout.PropertyField(_overflowPolicy, OverflowPolicyContent);
            InspectorUiUtility.DrawMutedText(ResolveOverflowDescription());

            EditorGUILayout.IntSlider(
                _idleTextureRetentionPerTier,
                MinIdleRetention,
                MaxIdleRetention,
                IdleRetentionContent);
            if (!string.IsNullOrEmpty(_idleRetentionSummary))
            {
                InspectorUiUtility.DrawMutedText(_idleRetentionSummary);
            }

            if (!string.IsNullOrEmpty(_activeBudgetSummary))
            {
                InspectorUiUtility.DrawMutedText(_activeBudgetSummary);
            }

            InspectorUiUtility.DrawMutedText(
                "Estimates assume MSAA render target memory; actual GPU footprint depends on graphics API and format. Pool-wide live lease and idle counts are tracked on UI3DStageHost.Pool.");
            InspectorUiUtility.EndPanel();
        }

        private string ResolveOverflowDescription()
        {
            if (_overflowPolicy.hasMultipleDifferentValues)
            {
                return "Reject refuses over-budget requests immediately; Queue holds them until an active stage with the same Stage Id releases.";
            }

            if (_overflowPolicy.intValue == (int)UI3DStageOverflowPolicy.Reject)
            {
                return "Reject: requests above Max Active Instances return UI3DStageActivationStatus.Rejected immediately and the panel stays inactive.";
            }

            if (_overflowPolicy.intValue == (int)UI3DStageOverflowPolicy.Queue)
            {
                return "Queue: excess requests for the same Stage Id wait in FIFO order and are granted automatically when an active panel calls Release. There is no automatic timeout; panel Release or destruction cancels a queued request.";
            }

            return "Overflow Policy value is invalid; choose Reject or Queue.";
        }

        private static bool DrawOptionPopup(
            GUIContent label,
            SerializedProperty property,
            GUIContent[] options,
            int[] optionValues,
            out int pickedValue)
        {
            pickedValue = 0;
            int selected = property.hasMultipleDifferentValues
                ? 0
                : MapValueToOptionIndex(property.intValue, optionValues);
            EditorGUI.BeginChangeCheck();
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            int picked = EditorGUILayout.Popup(label, selected, options);
            EditorGUI.showMixedValue = previousMixed;
            if (EditorGUI.EndChangeCheck() && picked >= 0 && picked < optionValues.Length)
            {
                pickedValue = optionValues[picked];
                return true;
            }

            return false;
        }

        private void DrawUnhandledProperties()
        {
            SerializedProperty iterator = serializedObject.GetIterator();
            if (!iterator.NextVisible(true))
            {
                return;
            }

            do
            {
                string propertyName = iterator.name;
                if (propertyName == "m_Script"
                    || Array.IndexOf(HandledTopLevelFields, propertyName) >= 0)
                {
                    continue;
                }

                EditorGUILayout.PropertyField(iterator, true);
            }
            while (iterator.NextVisible(false));
        }

        private void EnsureTierLabelCapacity(int count)
        {
            if (count <= _tierRowLabels.Length)
            {
                return;
            }

            int newCapacity = Mathf.Max(count, _tierRowLabels.Length * 2);
            Array.Resize(ref _tierSummaries, newCapacity);
            Array.Resize(ref _tierDuplicateNotices, newCapacity);
            Array.Resize(ref _tierRowLabels, newCapacity);
        }

        private void RefreshCachesNow()
        {
            _nextCacheRefreshTime = EditorApplication.timeSinceStartup + CacheRefreshIntervalSeconds;
            _validationErrors.Clear();
            _hasDuplicateTiers = false;
            _cachedTierCount = 0;

            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                if (targets[targetIndex] is UI3DStageConfig config)
                {
                    config.Validate(_validationErrors);
                }
            }

            UI3DStageConfig firstConfig = target as UI3DStageConfig;
            if (firstConfig == null)
            {
                return;
            }

            UI3DStageTextureTier[] tiers = firstConfig.TextureTiers;
            int tierCount = tiers != null ? tiers.Length : 0;
            _cachedTierCount = tierCount;
            _tierCountBadge = tierCount.ToString(CultureInfo.InvariantCulture) + " tiers";
            EnsureTierLabelCapacity(tierCount);

            for (int index = 0; index < tierCount; index++)
            {
                if (_tierRowLabels[index] == null)
                {
                    _tierRowLabels[index] = new GUIContent(
                        "T" + (index + 1).ToString(CultureInfo.InvariantCulture),
                        "Tier #" + (index + 1).ToString(CultureInfo.InvariantCulture)
                            + ": width, height and depth buffer bits.");
                }

                UI3DStageTextureTier tier = tiers[index];
                int duplicateSource = FindFirstDuplicateSource(tiers, index);
                if (duplicateSource >= 0)
                {
                    _hasDuplicateTiers = true;
                    _tierDuplicateNotices[index] = "Duplicate of tier #"
                        + (duplicateSource + 1).ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    _tierDuplicateNotices[index] = string.Empty;
                }

                _tierSummaries[index] = BuildTierSummary(tier, firstConfig);
            }

            ComputeBudgetSummaries(firstConfig, tiers, tierCount);
            ComputeRefreshSummary(firstConfig);
        }

        private void ComputeBudgetSummaries(UI3DStageConfig config, UI3DStageTextureTier[] tiers, int tierCount)
        {
            _uniqueTiersScratch.Clear();
            long uniqueSingleSum = 0L;
            long maxSingleSample = 0L;
            for (int index = 0; index < tierCount; index++)
            {
                UI3DStageTextureTier tier = tiers[index];
                bool duplicate = false;
                for (int known = 0; known < _uniqueTiersScratch.Count; known++)
                {
                    if (_uniqueTiersScratch[known].Equals(tier))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    continue;
                }

                _uniqueTiersScratch.Add(tier);
                long singleBytes = EstimateSingleSampleBytes(tier.width, tier.height, tier.depth, config.UseHdrFormat);
                uniqueSingleSum += singleBytes;
                if (singleBytes > maxSingleSample)
                {
                    maxSingleSample = singleBytes;
                }
            }

            long idleUpper = (long)Mathf.Clamp(config.IdleTextureRetentionPerTier, 0, 64)
                * EstimateScaledSum(uniqueSingleSum, config.AntiAliasing);
            long activeUpper = (long)Mathf.Clamp(config.MaxActiveInstances, 1, 1024)
                * EstimateScaledSum(maxSingleSample, config.AntiAliasing);

            _summaryBuilder.Length = 0;
            _summaryBuilder.Append("Idle retention upper bound: up to ");
            _summaryBuilder.Append(config.IdleTextureRetentionPerTier.ToString(CultureInfo.InvariantCulture));
            _summaryBuilder.Append(" per unique tier (est. ~");
            AppendByteSize(_summaryBuilder, idleUpper);
            _summaryBuilder.Append(" across this config's ");
            _summaryBuilder.Append(_uniqueTiersScratch.Count.ToString(CultureInfo.InvariantCulture));
            _summaryBuilder.Append(" unique tiers).");
            _idleRetentionSummary = _summaryBuilder.ToString();

            _summaryBuilder.Length = 0;
            _summaryBuilder.Append("Concurrent budget upper estimate: ");
            _summaryBuilder.Append(config.MaxActiveInstances.ToString(CultureInfo.InvariantCulture));
            _summaryBuilder.Append(" x largest tier (~");
            AppendByteSize(_summaryBuilder, activeUpper);
            _summaryBuilder.Append(" per Stage Id if all active stages use the largest tier).");
            _activeBudgetSummary = _summaryBuilder.ToString();
        }

        private void ComputeRefreshSummary(UI3DStageConfig config)
        {
            int interval = config.RefreshIntervalFrames;
            if (interval < 1)
            {
                _refreshRateSummary = "Current interval is invalid; set 1-120 frames.";
                return;
            }

            _summaryBuilder.Length = 0;
            _summaryBuilder.Append("Estimated rate: ~");
            _summaryBuilder.Append(((double)60.0 / interval).ToString("0.0", CultureInfo.InvariantCulture));
            _summaryBuilder.Append(" renders/sec at 60 FPS (scales with actual frame rate).");
            _refreshRateSummary = _summaryBuilder.ToString();
        }

        private string BuildTierSummary(in UI3DStageTextureTier tier, UI3DStageConfig config)
        {
            _summaryBuilder.Length = 0;
            if (tier.width > 0 && tier.height > 0)
            {
                int gcd = ComputeGcd(tier.width, tier.height);
                _summaryBuilder.Append((tier.width / gcd).ToString(CultureInfo.InvariantCulture));
                _summaryBuilder.Append(":");
                _summaryBuilder.Append((tier.height / gcd).ToString(CultureInfo.InvariantCulture));
                _summaryBuilder.Append(" | ");
            }

            long bytes = EstimateTierBytes(
                tier.width,
                tier.height,
                tier.depth,
                config.AntiAliasing,
                config.UseHdrFormat);
            _summaryBuilder.Append("~");
            AppendByteSize(_summaryBuilder, bytes);
            _summaryBuilder.Append(config.UseHdrFormat ? " per texture (HDR" : " per texture (LDR");
            if (config.AntiAliasing > 1)
            {
                _summaryBuilder.Append(", MSAA ");
                _summaryBuilder.Append(config.AntiAliasing.ToString(CultureInfo.InvariantCulture));
                _summaryBuilder.Append("x)");
            }
            else
            {
                _summaryBuilder.Append(')');
            }

            return _summaryBuilder.ToString();
        }

        private static long EstimateScaledSum(long singleSum, int antiAliasing)
        {
            int samples = antiAliasing == 2 || antiAliasing == 4 || antiAliasing == 8
                ? antiAliasing
                : 1;
            return singleSum * samples;
        }

        private static int FindFirstDuplicateSource(UI3DStageTextureTier[] tiers, int index)
        {
            UI3DStageTextureTier candidate = tiers[index];
            for (int other = 0; other < index; other++)
            {
                if (tiers[other].Equals(candidate))
                {
                    return other;
                }
            }

            return -1;
        }

        private void ShowPresetMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(Preset360Content, false, _presetMenuCallback, (int)StageTierPreset.P360p);
            menu.AddItem(Preset540Content, false, _presetMenuCallback, (int)StageTierPreset.P540p);
            menu.AddItem(Preset720Content, false, _presetMenuCallback, (int)StageTierPreset.P720p);
            menu.AddItem(Preset1080Content, false, _presetMenuCallback, (int)StageTierPreset.P1080p);
            menu.AddSeparator(string.Empty);
            menu.AddItem(PresetDefaultContent, false, _presetMenuCallback, (int)StageTierPreset.Default16To9);
            menu.ShowAsContext();
        }

        private void ApplyPresetFromMenu(object userData)
        {
            if (userData is int presetIndex)
            {
                ApplyPreset((StageTierPreset)presetIndex);
            }
        }

        private void OnUndoRedoPerformed()
        {
            if (serializedObject != null && target != null)
            {
                serializedObject.Update();
            }

            RefreshCachesNow();
        }
    }
}
