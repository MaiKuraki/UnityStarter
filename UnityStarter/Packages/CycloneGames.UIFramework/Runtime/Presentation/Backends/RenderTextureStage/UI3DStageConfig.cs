using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/3D Stage Config",
        fileName = "UI3DStageConfig")]
    public class UI3DStageConfig : UIPresentationBackendConfig
    {
        private const int MinimumTextureDimension = 16;
        private const int MaximumTextureDimension = 4096;
        private const int MaximumActiveInstanceBudget = 64;
        private const int MaximumIdleRetentionPerTier = 8;
        private const int MaximumRefreshIntervalFrames = 120;
        private const int VolumePriorityLimit = 100;

        [SerializeField] private string stageId = string.Empty;
        [SerializeField] private GameObject stageModelPrefab;
        [SerializeField] private float fieldOfView = 35f;
        [SerializeField] private float nearClipPlane = 0.1f;
        [SerializeField] private float farClipPlane = 20f;
        [SerializeField] private CameraClearFlags clearFlags =
            CameraClearFlags.SolidColor;
        [SerializeField] private Color backgroundColor =
            new Color(0.05f, 0.07f, 0.12f, 1f);
        [SerializeField] private UI3DStageLightingSettings lighting =
            new UI3DStageLightingSettings
            {
                applyToKeyLight = true,
                keyLightColor = Color.white,
                keyLightIntensity = 1.1f,
                keyLightEulerAngles = new Vector3(40f, 50f, 0f),
                keyLightShadows = LightShadows.None,
            };
        [SerializeField] private UI3DStageVolumeSettings volume =
            new UI3DStageVolumeSettings
            {
                enabled = false,
                weight = 0f,
                priority = 0,
            };
        [SerializeField] private UI3DStageTextureTier[] textureTiers =
        {
            new UI3DStageTextureTier(512, 288, 24),
            new UI3DStageTextureTier(768, 432, 24),
            new UI3DStageTextureTier(1024, 576, 24),
        };
        [SerializeField] private UI3DStageRefreshMode refreshMode =
            UI3DStageRefreshMode.Continuous;
        [SerializeField] private int refreshIntervalFrames = 1;
        [SerializeField] private int maxActiveInstances = 1;
        [SerializeField] private UI3DStageOverflowPolicy overflowPolicy =
            UI3DStageOverflowPolicy.Reject;
        [SerializeField] private int idleTextureRetentionPerTier;

        public string StageId => stageId;

        public GameObject StageModelPrefab => stageModelPrefab;

        public float FieldOfView => fieldOfView;

        public float NearClipPlane => nearClipPlane;

        public float FarClipPlane => farClipPlane;

        public CameraClearFlags ClearFlags => clearFlags;

        public Color BackgroundColor => backgroundColor;

        public UI3DStageLightingSettings Lighting => lighting;

        public UI3DStageVolumeSettings Volume => volume;

        public UI3DStageTextureTier[] TextureTiers => textureTiers;

        public UI3DStageRefreshMode RefreshMode => refreshMode;

        public int RefreshIntervalFrames => refreshIntervalFrames;

        public int MaxActiveInstances => maxActiveInstances;

        public UI3DStageOverflowPolicy OverflowPolicy => overflowPolicy;

        public int IdleTextureRetentionPerTier => idleTextureRetentionPerTier;

        public bool HasTextureTier(int width, int height, int depth)
        {
            if (textureTiers == null)
            {
                return false;
            }

            for (int index = 0; index < textureTiers.Length; index++)
            {
                UI3DStageTextureTier tier = textureTiers[index];
                if (tier.width == width
                    && tier.height == height
                    && tier.depth == depth)
                {
                    return true;
                }
            }

            return false;
        }

        public override UIPresentationResult Validate()
        {
            if (string.IsNullOrWhiteSpace(stageId)
                || !string.Equals(
                    stageId,
                    stageId.Trim(),
                    StringComparison.Ordinal))
            {
                return Fail("Stage id must be a non-empty trimmed string.");
            }

            if (stageModelPrefab != null
                && stageModelPrefab.GetComponentInChildren<Renderer>(true) == null)
            {
                return Fail("Stage model prefab must contain a visual Renderer.");
            }

            if (!IsFinite(fieldOfView)
                || fieldOfView <= 0f
                || fieldOfView >= 180f)
            {
                return Fail("Stage field of view must be within (0, 180).");
            }

            if (!IsFinite(nearClipPlane) || nearClipPlane <= 0f)
            {
                return Fail("Stage near clip plane must be positive.");
            }

            if (!IsFinite(farClipPlane) || farClipPlane <= nearClipPlane)
            {
                return Fail("Stage far clip plane must be greater than the near clip plane.");
            }

            if (clearFlags != CameraClearFlags.SolidColor
                && clearFlags != CameraClearFlags.Depth
                && clearFlags != CameraClearFlags.Nothing)
            {
                return Fail("Stage clear flags must be SolidColor, Depth or Nothing.");
            }

            if (!IsFiniteColor(backgroundColor))
            {
                return Fail("Stage background color must contain finite values.");
            }

            if (!IsFinite(lighting.keyLightIntensity)
                || lighting.keyLightIntensity < 0f
                || !IsFiniteColor(lighting.keyLightColor)
                || !IsFinite(lighting.keyLightEulerAngles)
                || (lighting.keyLightShadows != LightShadows.None
                    && lighting.keyLightShadows != LightShadows.Hard
                    && lighting.keyLightShadows != LightShadows.Soft))
            {
                return Fail("Stage lighting settings are invalid.");
            }

            if (!IsFinite(volume.weight)
                || volume.weight < 0f
                || volume.weight > 1f
                || volume.priority < -VolumePriorityLimit
                || volume.priority > VolumePriorityLimit)
            {
                return Fail("Stage volume weight must be within 0..1 and priority within -100..100.");
            }

            UIPresentationResult tierValidation = ValidateTextureTiers();
            if (!tierValidation.Succeeded)
            {
                return tierValidation;
            }

            if (refreshMode != UI3DStageRefreshMode.Continuous
                && refreshMode != UI3DStageRefreshMode.DirtyFrame
                && refreshMode != UI3DStageRefreshMode.FrameLimited)
            {
                return Fail("Stage refresh mode is invalid.");
            }

            if (refreshIntervalFrames < 1
                || refreshIntervalFrames > MaximumRefreshIntervalFrames)
            {
                return Fail("Stage refresh interval must be within 1..120 frames.");
            }

            if (maxActiveInstances < 1
                || maxActiveInstances > MaximumActiveInstanceBudget)
            {
                return Fail("Stage active instance budget must be within 1..64.");
            }

            if (overflowPolicy != UI3DStageOverflowPolicy.Reject
                && overflowPolicy != UI3DStageOverflowPolicy.Queue)
            {
                return Fail("Stage overflow policy is invalid.");
            }

            if (idleTextureRetentionPerTier < 0
                || idleTextureRetentionPerTier > MaximumIdleRetentionPerTier)
            {
                return Fail("Stage idle texture retention per tier must be within 0..8.");
            }

            return UIPresentationResult.Success;
        }

        private UIPresentationResult ValidateTextureTiers()
        {
            if (textureTiers == null || textureTiers.Length == 0)
            {
                return Fail("Stage must declare at least one RenderTexture tier.");
            }

            for (int index = 0; index < textureTiers.Length; index++)
            {
                UI3DStageTextureTier tier = textureTiers[index];
                if (tier.width < MinimumTextureDimension
                    || tier.width > MaximumTextureDimension
                    || tier.height < MinimumTextureDimension
                    || tier.height > MaximumTextureDimension)
                {
                    return Fail("Stage texture tier dimensions must be within 16..4096.");
                }

                if (tier.depth != 0 && tier.depth != 16 && tier.depth != 24)
                {
                    return Fail("Stage texture tier depth must be 0, 16 or 24.");
                }

                for (int other = 0; other < index; other++)
                {
                    if (textureTiers[other].Equals(tier))
                    {
                        return Fail("Stage texture tiers must be unique.");
                    }
                }
            }

            return UIPresentationResult.Success;
        }

        private static UIPresentationResult Fail(string detail)
        {
            return UIPresentationResult.Fail(
                UIPresentationErrorKeys.InvalidConfiguration,
                detail);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x)
                && IsFinite(value.y)
                && IsFinite(value.z);
        }

        private static bool IsFiniteColor(Color value)
        {
            return IsFinite(value.r)
                && IsFinite(value.g)
                && IsFinite(value.b)
                && IsFinite(value.a);
        }
    }
}
