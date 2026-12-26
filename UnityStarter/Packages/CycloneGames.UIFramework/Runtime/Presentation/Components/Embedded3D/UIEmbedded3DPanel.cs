using System;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class UIEmbedded3DPanel : MonoBehaviour
    {
        private const int DefaultEmbeddedLayer = 31;
        private const float StageGridSpacing = 100f;
        private const float MinimumNormalizedCoordinate = 0f;
        private const float MaximumNormalizedCoordinate = 1f;

        [SerializeField] private Canvas subCanvas;
        [SerializeField] private RawImage displaySurface;
        [SerializeField] private Camera renderCamera;
        [SerializeField] private Transform stageRoot;
        [SerializeField] private int textureWidth = 512;
        [SerializeField] private int textureHeight = 288;
        [SerializeField] private int textureDepth = 24;
        [SerializeField] private int renderLayer = DefaultEmbeddedLayer;
        [SerializeField] private float clickRotationDegrees = 45f;
        [SerializeField] private float dragDegreesPerUnit = 180f;
        [SerializeField] private UI3DStageConfig stageConfig;
        [SerializeField] private Light keyLight;
        [SerializeField] private Behaviour stageVolumeBehaviour;
        [SerializeField] private Transform rotationTarget;

        private RenderTextureStageSurface surface;
        private Vector3 authoredStagePosition;
        private bool stagePositionCaptured;
        private bool hostVisible = true;

        public bool IsActive =>
            surface != null
            && surface.Status == UIPresentationSurfaceStatus.Active;

        public bool IsPaused => surface == null || surface.IsPaused;

        public RenderTexture TargetTexture =>
            surface != null ? surface.TargetTexture : null;

        public Camera RenderCamera => renderCamera;

        public RawImage DisplaySurface => displaySurface;

        public Canvas SubCanvas => subCanvas;

        public Transform StageRoot => stageRoot;

        public UI3DStageConfig StageConfig => stageConfig;

        public UI3DStageActivationStatus ActivationStatus
        {
            get
            {
                if (surface == null)
                {
                    return UI3DStageActivationStatus.Inactive;
                }

                switch (surface.Status)
                {
                    case UIPresentationSurfaceStatus.Active:
                        return UI3DStageActivationStatus.Active;
                    case UIPresentationSurfaceStatus.Queued:
                        return UI3DStageActivationStatus.Queued;
                    case UIPresentationSurfaceStatus.Rejected:
                        return UI3DStageActivationStatus.Rejected;
                    default:
                        return UI3DStageActivationStatus.Inactive;
                }
            }
        }

        public UI3DStagePool StagePool =>
            surface != null ? surface.StagePool : null;

        public Transform RotationTarget =>
            rotationTarget != null ? rotationTarget : stageRoot;

        public UI3DStageRefreshMode RefreshMode
        {
            get
            {
                if (surface != null)
                {
                    UIPresentationKey mode = surface.RefreshModeKey;
                    if (mode == UIPresentationRefreshModeKeys.DirtyFrame)
                    {
                        return UI3DStageRefreshMode.DirtyFrame;
                    }

                    if (mode == UIPresentationRefreshModeKeys.FrameLimited)
                    {
                        return UI3DStageRefreshMode.FrameLimited;
                    }

                    return UI3DStageRefreshMode.Continuous;
                }

                return stageConfig != null
                    ? stageConfig.RefreshMode
                    : UI3DStageRefreshMode.Continuous;
            }
        }

        public int RefreshCount =>
            surface != null ? surface.RefreshCount : 0;

        public int ClickCount =>
            surface != null ? surface.GetDiagnostics().ClickCount : 0;

        public string LastClickedTarget =>
            surface != null ? surface.LastClickedTarget : null;

        public int TextureWidth => textureWidth;

        public int TextureHeight => textureHeight;

        public int TextureDepth => textureDepth;

        public int RenderLayer => renderLayer;

        internal float ClickRotationDegrees => clickRotationDegrees;

        internal float DragDegreesPerUnit => dragDegreesPerUnit;

        internal bool HostVisible => hostVisible;

        public void SetHostVisible(bool visible)
        {
            if (hostVisible == visible)
            {
                return;
            }

            hostVisible = visible;
            if (surface != null)
            {
                surface.SetHostVisible(visible);
            }
        }

        public bool TryRaycastStage(
            Vector2 normalizedViewportPosition,
            out RaycastHit hit)
        {
            hit = default;
            if (surface == null
                || surface.Status != UIPresentationSurfaceStatus.Active
                || renderCamera == null
                || stageRoot == null)
            {
                return false;
            }

            float x = Mathf.Clamp(
                normalizedViewportPosition.x,
                MinimumNormalizedCoordinate,
                MaximumNormalizedCoordinate);
            float y = Mathf.Clamp(
                normalizedViewportPosition.y,
                MinimumNormalizedCoordinate,
                MaximumNormalizedCoordinate);
            Ray ray = renderCamera.ViewportPointToRay(new Vector3(x, y, 0f));
            Physics.SyncTransforms();
            if (!Physics.Raycast(
                    ray,
                    out hit,
                    renderCamera.farClipPlane,
                    1 << (surface != null ? surface.RenderLayer : renderLayer),
                    QueryTriggerInteraction.Ignore)
                || hit.collider == null)
            {
                return false;
            }

            return hit.collider.transform.IsChildOf(stageRoot);
        }

        internal void BindSurface(RenderTextureStageSurface value)
        {
            surface = value;
            if (value != null && !hostVisible)
            {
                value.SetHostVisible(false);
            }
        }

        internal void UnbindSurface(RenderTextureStageSurface value)
        {
            if (ReferenceEquals(surface, value))
            {
                surface = null;
            }
        }

        internal bool TryValidateRig(out UIPresentationFailure failure)
        {
            if (subCanvas == null
                || subCanvas.transform == transform
                || !subCanvas.transform.IsChildOf(transform))
            {
                failure = InvalidRig(
                    "UIEmbedded3DPanel requires a nested sub-Canvas under the window subtree.");
                return false;
            }

            if (displaySurface == null
                || (displaySurface.transform != subCanvas.transform
                    && !displaySurface.transform.IsChildOf(subCanvas.transform)))
            {
                failure = InvalidRig(
                    "UIEmbedded3DPanel display surface must live under its nested sub-Canvas.");
                return false;
            }

            if (renderCamera == null
                || stageRoot == null
                || !stageRoot.IsChildOf(transform)
                || !renderCamera.transform.IsChildOf(stageRoot))
            {
                failure = InvalidRig(
                    "UIEmbedded3DPanel requires a camera and stage subtree under the window prefab.");
                return false;
            }

            if (textureWidth <= 0 || textureHeight <= 0 || textureDepth <= 0)
            {
                failure = InvalidRig(
                    "UIEmbedded3DPanel RenderTexture dimensions must be positive.");
                return false;
            }

            if (renderLayer < 0 || renderLayer > 31)
            {
                failure = InvalidRig(
                    "UIEmbedded3DPanel render layer must be within 0..31.");
                return false;
            }

            failure = UIPresentationFailure.None;
            return true;
        }

        private static UIPresentationFailure InvalidRig(string detail)
        {
            return new UIPresentationFailure(
                UIPresentationErrorKeys.InvalidConfiguration,
                detail);
        }

        internal void ApplyStageConfiguration(UI3DStageConfig config)
        {
            if (config == null)
            {
                return;
            }

            if (renderCamera != null)
            {
                renderCamera.fieldOfView = config.FieldOfView;
                renderCamera.nearClipPlane = config.NearClipPlane;
                renderCamera.farClipPlane = config.FarClipPlane;
                renderCamera.clearFlags = config.ClearFlags;
                renderCamera.backgroundColor = config.BackgroundColor;
            }

            Light resolvedKeyLight = keyLight;
            if (resolvedKeyLight == null && stageRoot != null)
            {
                resolvedKeyLight = stageRoot.GetComponentInChildren<Light>(true);
            }

            UI3DStageLightingSettings lighting = config.Lighting;
            if (lighting.applyToKeyLight && resolvedKeyLight != null)
            {
                resolvedKeyLight.color = lighting.keyLightColor;
                resolvedKeyLight.intensity = lighting.keyLightIntensity;
                resolvedKeyLight.shadows = lighting.keyLightShadows;
                resolvedKeyLight.transform.localEulerAngles =
                    lighting.keyLightEulerAngles;
            }

            if (stageVolumeBehaviour != null)
            {
                stageVolumeBehaviour.enabled = config.Volume.enabled;
            }
        }

        internal void ApplyStageIsolation()
        {
            CaptureAuthoredStagePosition();
            if (stageRoot == null)
            {
                return;
            }

            // Each instance renders in its own far-away cell beyond standard
            // scene camera far clips, so main cameras and sibling panels never
            // share stage geometry or physics hits.
            int instanceId = UIPresentationObjectId.Of(this);
            float offsetX = ((instanceId & 0x3FF) - 512) * StageGridSpacing;
            float offsetY = (((instanceId >> 10) & 0x3FF) - 512) * StageGridSpacing;
            stageRoot.localPosition = authoredStagePosition
                + new Vector3(offsetX, offsetY, 0f);
        }

        internal void ApplyRenderLayer(int layer)
        {
            int mask = 1 << layer;
            if (renderCamera != null)
            {
                renderCamera.cullingMask = mask;
            }

            if (stageRoot == null)
            {
                return;
            }

            SetLayerRecursive(stageRoot, layer);
            Light[] lights = stageRoot.GetComponentsInChildren<Light>(true);
            for (int index = 0; index < lights.Length; index++)
            {
                lights[index].cullingMask = mask;
            }
        }

        internal void SetLayerRecursive(Transform node, int layer)
        {
            node.gameObject.layer = layer;
            for (int index = 0; index < node.childCount; index++)
            {
                SetLayerRecursive(node.GetChild(index), layer);
            }
        }

        private void Awake()
        {
            CaptureAuthoredStagePosition();
            if (renderCamera != null)
            {
                renderCamera.targetTexture = null;
                renderCamera.enabled = false;
            }

            if (displaySurface != null)
            {
                displaySurface.texture = null;
            }
        }

        private void OnEnable()
        {
            if (surface != null)
            {
                surface.NotifyPanelEnabled();
            }
        }

        private void OnDisable()
        {
            if (renderCamera != null)
            {
                renderCamera.enabled = false;
            }
        }

        private void OnDestroy()
        {
            RenderTextureStageSurface current = surface;
            surface = null;
            if (current != null)
            {
                current.Dispose();
            }

            if (renderCamera != null)
            {
                renderCamera.targetTexture = null;
                renderCamera.enabled = false;
            }

            if (displaySurface != null)
            {
                displaySurface.texture = null;
            }
        }

        private void LateUpdate()
        {
            if (surface != null)
            {
                surface.TickRefresh();
            }
        }

        private void CaptureAuthoredStagePosition()
        {
            if (stagePositionCaptured || stageRoot == null)
            {
                return;
            }

            authoredStagePosition = stageRoot.localPosition;
            stagePositionCaptured = true;
        }
    }
}
