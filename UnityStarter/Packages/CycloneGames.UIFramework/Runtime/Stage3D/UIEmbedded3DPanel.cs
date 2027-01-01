using System;
using CycloneGames.Logging;
using CycloneGames.UnityObjectIdentity;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Stage3D
{
    public sealed class UIEmbedded3DPanel : MonoBehaviour, IUI3DStageActivationClient
    {
        private const float MinimumNormalizedCoordinate = 0f;
        private const float MaximumNormalizedCoordinate = 1f;
        private const string CloneSuffix = "(Clone)";
        private const string MissingConfigDetail =
            "UIEmbedded3DPanel requires a valid UI3DStageConfig.";
        private const string MissingPoolDetail =
            "UIEmbedded3DPanel could not resolve an available UI3DStageHost pool.";
        private const string ActivationFailedDetail =
            "UIEmbedded3DPanel failed to acquire or bind stage resources.";

        private static readonly LogChannel Log = Stage3DLog.Channel;

        [SerializeField] private Canvas subCanvas;
        [SerializeField] private RawImage displaySurface;
        [SerializeField] private Camera renderCamera;
        [SerializeField] private Transform stageRoot;
        [SerializeField, Tooltip("Render layer override (0-31); -1 keeps authored layers and camera culling mask.")] private int renderLayer = -1;
        [SerializeField] private UI3DStageConfig stageConfig;
        [SerializeField] private Light keyLight;
        [SerializeField] private Behaviour stageVolumeBehaviour;
        [SerializeField] private UI3DStageHost stageHost;
        [SerializeField] private int preferredTierIndex;

        private readonly List<GameObject> attachedVisuals = new List<GameObject>(4);
        private UI3DStagePool pool;
        private UI3DStageHost resolvedHost;
        private RenderTexture renderTexture;
        private UI3DStageTextureTier acquiredTier;
        private UI3DStageActivationStatus activationStatus =
            UI3DStageActivationStatus.Inactive;
        private string stageKey;
        private string lastFailureReason = string.Empty;
        private Vector3 authoredStagePosition;
        private GameObject ownedModelInstance;
        private bool stagePositionCaptured;
        private bool hostVisible = true;
        private bool renderPaused;
        private bool dirtyPending;
        private bool budgetHeld;
        private bool failureLogged;
        private bool destroyed;
        private int lastRenderFrame;
        private int refreshCount;
        private int redrawRequestCount;
        private int visualAttachCount;

        public bool IsActive => activationStatus == UI3DStageActivationStatus.Active;

        public bool IsPaused =>
            activationStatus != UI3DStageActivationStatus.Active
            || renderPaused
            || !hostVisible
            || !isActiveAndEnabled;

        public RenderTexture TargetTexture => renderTexture;

        public Camera RenderCamera => renderCamera;

        public RawImage DisplaySurface => displaySurface;

        public Canvas SubCanvas => subCanvas;

        public Transform StageRoot => stageRoot;

        public UI3DStageConfig StageConfig => stageConfig;

        public UI3DStageActivationStatus ActivationStatus => activationStatus;

        public UI3DStagePool StagePool => pool;

        public UI3DStageHost StageHost =>
            stageHost != null ? stageHost : resolvedHost;

        public UI3DStageRefreshMode RefreshMode =>
            stageConfig != null
                ? stageConfig.RefreshMode
                : UI3DStageRefreshMode.Continuous;

        public int RefreshCount => refreshCount;

        public int RedrawRequestCount => redrawRequestCount;

        public string LastFailureReason => lastFailureReason;

        public bool IsHostVisible => hostVisible;

        public int TextureWidth => ResolveTier().width;

        public int TextureHeight => ResolveTier().height;

        public int TextureDepth => ResolveTier().depth;

        public int RenderLayer => renderLayer;

        public int VisualCount => attachedVisuals.Count;

        public int VisualAttachCount => visualAttachCount;

        public GameObject OwnedModelInstance => ownedModelInstance;

        private void Awake()
        {
            CaptureAuthoredStagePosition();
            if (stageConfig != null)
            {
                ApplyStageConfiguration(stageConfig);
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

        private void OnEnable()
        {
            if (activationStatus == UI3DStageActivationStatus.Active)
            {
                ApplySuppression();
            }
        }

        private void LateUpdate()
        {
            TickRefresh();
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
            destroyed = true;
            Release();
            resolvedHost = null;
            pool = null;
        }

        public UI3DStageActivationStatus Activate()
        {
            StageThread.Check();
            return Activate(null);
        }

        public UI3DStageActivationStatus Activate(UI3DStagePool poolOverride)
        {
            StageThread.Check();
            if (destroyed || this == null)
            {
                activationStatus = UI3DStageActivationStatus.Disposed;
                return activationStatus;
            }

            if ((activationStatus == UI3DStageActivationStatus.Active
                || activationStatus == UI3DStageActivationStatus.Queued) && pool != null && pool.IsDisposed)
            {
                Release();
            }

            if (activationStatus == UI3DStageActivationStatus.Active)
            {
                ApplySuppression();
                return activationStatus;
            }

            if (activationStatus == UI3DStageActivationStatus.Queued)
            {
                return activationStatus;
            }

            if (stageConfig == null || !stageConfig.IsValid)
            {
                return FailActivation(MissingConfigDetail);
            }

            if (!TryValidateRig(out string rigFailure))
            {
                return FailActivation(rigFailure);
            }

            UI3DStagePool targetPool = poolOverride;
            if (targetPool == null)
            {
                UI3DStageHost host = ResolveHost();
                targetPool = host != null ? host.Pool : null;
            }

            if (targetPool == null || targetPool.IsDisposed)
            {
                return FailActivation(MissingPoolDetail);
            }

            pool = targetPool;
            stageKey = stageConfig.StageId;

            UI3DStageActivationStatus decision;
            try
            {
                decision = targetPool.RequestActivation(
                    this,
                    stageKey,
                    stageConfig.MaxActiveInstances,
                    stageConfig.OverflowPolicy);
            }
            catch (ObjectDisposedException)
            {
                pool = null;
                return FailActivation(MissingPoolDetail);
            }

            if (decision == UI3DStageActivationStatus.Rejected)
            {
                budgetHeld = false;
                activationStatus = UI3DStageActivationStatus.Rejected;
                lastFailureReason = string.Empty;
                failureLogged = false;
                return activationStatus;
            }

            if (decision == UI3DStageActivationStatus.Queued)
            {
                budgetHeld = false;
                activationStatus = UI3DStageActivationStatus.Queued;
                lastFailureReason = string.Empty;
                failureLogged = false;
                return activationStatus;
            }

            budgetHeld = true;
            if (TryActivateGranted())
            {
                return UI3DStageActivationStatus.Active;
            }

            ReleaseBudgetLease();
            return FailActivation(
                string.IsNullOrEmpty(lastFailureReason)
                    ? ActivationFailedDetail
                    : lastFailureReason);
        }

        public void Release()
        {
            StageThread.Check();
            if (activationStatus == UI3DStageActivationStatus.Queued
                && pool != null
                && !pool.IsDisposed)
            {
                pool.CancelPending(this);
            }

            activationStatus = destroyed
                ? UI3DStageActivationStatus.Disposed
                : UI3DStageActivationStatus.Inactive;
            try
            {
                ReleaseResourcesOnly(-1);
                attachedVisuals.Clear();
                dirtyPending = false;
            }
            finally
            {
                // A queued panel may acquire the returned texture synchronously.
                ReleaseBudgetLease();
            }
        }

        public void SetHostVisible(bool visible)
        {
            StageThread.Check();
            if (hostVisible == visible)
            {
                return;
            }

            hostVisible = visible;
            ApplySuppression();
        }

        public void SetPaused(bool paused)
        {
            StageThread.Check();
            if (renderPaused == paused)
            {
                return;
            }

            renderPaused = paused;
            ApplySuppression();
        }

        public void RequestRedraw()
        {
            StageThread.Check();
            if (activationStatus != UI3DStageActivationStatus.Active
                || RefreshMode != UI3DStageRefreshMode.DirtyFrame)
            {
                return;
            }

            dirtyPending = true;
            redrawRequestCount++;
        }

        public bool AttachVisual(GameObject visual, Transform anchor = null)
        {
            StageThread.Check();
            if (destroyed
                || visual == null
                || activationStatus != UI3DStageActivationStatus.Active
                || stageRoot == null
                || visual.transform == stageRoot
                || stageRoot.IsChildOf(visual.transform))
            {
                return false;
            }

            Transform parent = anchor != null
                && (anchor == stageRoot || anchor.IsChildOf(stageRoot))
                ? anchor
                : stageRoot;
            Transform visualTransform = visual.transform;
            visualTransform.SetParent(parent, false);
            ResetVisualLocalTransform(visualTransform);
            StripCloneSuffix(visualTransform);
            SetLayerRecursive(visualTransform, ResolveEffectiveLayer());
            MarkDirtyForRedraw();
            if (!ContainsVisual(visual))
            {
                attachedVisuals.Add(visual);
            }

            visualAttachCount++;
            return true;
        }

        // Detach only untracks an externally owned visual; hierarchy and destruction stay with its caller.
        public bool DetachVisual(GameObject visual)
        {
            StageThread.Check();
            if (destroyed || visual == null)
            {
                return false;
            }

            for (int index = 0; index < attachedVisuals.Count; index++)
            {
                if (ReferenceEquals(attachedVisuals[index], visual))
                {
                    attachedVisuals.RemoveAt(index);
                    MarkDirtyForRedraw();
                    return true;
                }
            }

            return false;
        }

        public bool TryRaycastStage(
            Vector2 normalizedViewportPosition,
            out RaycastHit hit)
        {
            StageThread.Check();
            hit = default;
            if (activationStatus != UI3DStageActivationStatus.Active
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
            // Shift counts are masked by 31 in C# (1 << -1 aliases 1 << 31), so branch before shifting.
            int mask = renderLayer >= 0
                ? (1 << renderLayer)
                : renderCamera.cullingMask;
            if (!Physics.Raycast(
                    ray,
                    out hit,
                    renderCamera.farClipPlane,
                    mask,
                    QueryTriggerInteraction.Ignore)
                || hit.collider == null
                || !hit.collider.transform.IsChildOf(stageRoot))
            {
                hit = default;
                return false;
            }

            return true;
        }

        public bool TryGetNormalizedViewportPosition(
            Vector2 screenPosition,
            Camera eventCamera,
            out Vector2 normalizedViewportPosition)
        {
            StageThread.Check();
            normalizedViewportPosition = default;
            RawImage surface = displaySurface;
            if (surface == null)
            {
                return false;
            }

            RectTransform area = surface.rectTransform;
            if (area == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    area,
                    screenPosition,
                    eventCamera,
                    out Vector2 local))
            {
                return false;
            }

            Rect rect = area.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            float u = Mathf.Clamp(
                (local.x - rect.xMin) / rect.width,
                MinimumNormalizedCoordinate,
                MaximumNormalizedCoordinate);
            float v = Mathf.Clamp(
                (local.y - rect.yMin) / rect.height,
                MinimumNormalizedCoordinate,
                MaximumNormalizedCoordinate);
            Rect uv = surface.uvRect;
            normalizedViewportPosition = new Vector2(
                Mathf.Clamp(uv.x + u * uv.width, MinimumNormalizedCoordinate, MaximumNormalizedCoordinate),
                Mathf.Clamp(uv.y + v * uv.height, MinimumNormalizedCoordinate, MaximumNormalizedCoordinate));
            return true;
        }

        public bool TryValidateRig(out string detail)
        {
            StageThread.Check();
            if (subCanvas == null
                || subCanvas.transform == transform
                || !subCanvas.transform.IsChildOf(transform))
            {
                detail = "UIEmbedded3DPanel requires a nested sub-Canvas under the window subtree.";
                return false;
            }

            if (displaySurface == null
                || (displaySurface.transform != subCanvas.transform
                    && !displaySurface.transform.IsChildOf(subCanvas.transform)))
            {
                detail = "UIEmbedded3DPanel display surface must live under its nested sub-Canvas.";
                return false;
            }

            if (renderCamera == null
                || stageRoot == null
                || !stageRoot.IsChildOf(transform)
                || !renderCamera.transform.IsChildOf(stageRoot))
            {
                detail = "UIEmbedded3DPanel requires a camera and stage subtree under the panel.";
                return false;
            }

            if (renderLayer < -1 || renderLayer > 31)
            {
                detail = "UIEmbedded3DPanel render layer must be -1 or within 0..31.";
                return false;
            }

            detail = string.Empty;
            return true;
        }

        internal void TickRefresh()
        {
            if (activationStatus != UI3DStageActivationStatus.Active
                || renderCamera == null)
            {
                return;
            }

            if (IsRenderingSuppressed())
            {
                if (renderCamera.enabled)
                {
                    renderCamera.enabled = false;
                }

                return;
            }

            UI3DStageRefreshMode mode = RefreshMode;
            if (mode == UI3DStageRefreshMode.Continuous)
            {
                if (!renderCamera.enabled)
                {
                    renderCamera.enabled = true;
                }

                refreshCount++;
                return;
            }

            if (renderCamera.enabled)
            {
                renderCamera.enabled = false;
            }

            if (mode == UI3DStageRefreshMode.DirtyFrame)
            {
                if (!dirtyPending)
                {
                    return;
                }

                dirtyPending = false;
                lastRenderFrame = Time.frameCount;
                renderCamera.Render();
                refreshCount++;
                return;
            }

            int interval = ResolveRefreshInterval();
            if (Time.frameCount - lastRenderFrame < interval)
            {
                return;
            }

            lastRenderFrame = Time.frameCount;
            renderCamera.Render();
            refreshCount++;
        }

        bool IUI3DStageActivationClient.TryGrantQueuedActivation()
        {
            // The pool owns the provisional budget slot during this callback and rolls it back on false.
            if (destroyed
                || this == null
                || activationStatus != UI3DStageActivationStatus.Queued
                || pool == null
                || pool.IsDisposed)
            {
                if (activationStatus == UI3DStageActivationStatus.Queued)
                {
                    activationStatus = UI3DStageActivationStatus.Inactive;
                }

                return false;
            }

            if (stageConfig == null || !stageConfig.IsValid || stageConfig.StageId != stageKey)
            {
                FailActivation(MissingConfigDetail);
                return false;
            }
            if (!TryValidateRig(out string rigFailure))
            {
                FailActivation(rigFailure);
                return false;
            }

            if (TryActivateGranted())
            {
                budgetHeld = true;
                return true;
            }

            FailActivation(
                string.IsNullOrEmpty(lastFailureReason)
                    ? ActivationFailedDetail
                    : lastFailureReason);
            return false;
        }

        private UI3DStageHost ResolveHost()
        {
            if (stageHost != null)
            {
                return stageHost;
            }

            if (resolvedHost != null)
            {
                return resolvedHost;
            }

            resolvedHost = GetComponentInParent<UI3DStageHost>(true);
            if (resolvedHost == null)
            {
                Transform root = transform.root;
                if (root != null && root != transform)
                {
                    resolvedHost = root.GetComponentInChildren<UI3DStageHost>(true);
                }
            }

            return resolvedHost;
        }

        private UI3DStageTextureTier ResolveTier()
        {
            if (stageConfig != null
                && stageConfig.TextureTiers != null
                && stageConfig.TextureTiers.Length > 0)
            {
                UI3DStageTextureTier[] tiers = stageConfig.TextureTiers;
                int index = preferredTierIndex;
                if (index < 0 || index >= tiers.Length)
                {
                    index = 0;
                }

                return tiers[index];
            }

            return new UI3DStageTextureTier(512, 288, 24);
        }

        private bool TryActivateGranted()
        {
            UI3DStageTextureTier tier = ResolveTier();
            try
            {
                RenderTexture acquired = pool.AcquireTexture(
                    tier,
                    unchecked((int)UnityObjectId.Of(gameObject)),
                    stageConfig.AntiAliasing,
                    stageConfig.UseHdrFormat);
                if (acquired == null)
                {
                    lastFailureReason = ActivationFailedDetail;
                    return false;
                }

                renderTexture = acquired;
                acquiredTier = tier;
                ApplyStageConfiguration(stageConfig);
                ApplyStageIsolation();
                if (renderLayer >= 0)
                {
                    ApplyRenderLayer(renderLayer);
                }

                if (displaySurface != null)
                {
                    displaySurface.texture = acquired;
                }

                if (renderCamera != null)
                {
                    renderCamera.targetTexture = acquired;
                    renderCamera.enabled = false;
                }

                SpawnOwnedModelIfNeeded();
                attachedVisuals.Clear();
                refreshCount = 0;
                redrawRequestCount = 0;
                visualAttachCount = 0;
                dirtyPending = true;
                lastRenderFrame = Time.frameCount - ResolveRefreshInterval();
                activationStatus = UI3DStageActivationStatus.Active;
                lastFailureReason = string.Empty;
                failureLogged = false;
                ApplySuppression();
                return true;
            }
            catch (Exception exception)
            {
                lastFailureReason = exception.Message;
                ReleaseResourcesOnly(0);
                return false;
            }
        }

        private void ReleaseResourcesOnly(int retentionOverride)
        {
            RenderTexture released = renderTexture;
            renderTexture = null;
            if (renderCamera != null)
            {
                renderCamera.enabled = false;
                renderCamera.targetTexture = null;
            }

            if (displaySurface != null)
            {
                displaySurface.texture = null;
            }

            if (released != null)
            {
                if (pool != null && !pool.IsDisposed)
                {
                    int retention = retentionOverride >= 0
                        ? retentionOverride
                        : stageConfig != null
                            ? stageConfig.IdleTextureRetentionPerTier
                            : 0;
                    pool.ReleaseTexture(acquiredTier, released, retention);
                }
                else
                {
                    DestroyStageObject(released);
                }
            }

            acquiredTier = default;
            if (ownedModelInstance != null)
            {
                DestroyStageObject(ownedModelInstance);
                ownedModelInstance = null;
            }
        }

        private void ReleaseBudgetLease()
        {
            if (!budgetHeld)
            {
                return;
            }

            budgetHeld = false;
            UI3DStagePool current = pool;
            if (current != null
                && !current.IsDisposed
                && !string.IsNullOrEmpty(stageKey))
            {
                current.CompleteRelease(this, stageKey);
            }
        }

        private UI3DStageActivationStatus FailActivation(string detail)
        {
            lastFailureReason = detail;
            activationStatus = UI3DStageActivationStatus.Failed;
            if (!failureLogged)
            {
                failureLogged = true;
                Log.Error(detail);
            }

            return activationStatus;
        }

        private void SpawnOwnedModelIfNeeded()
        {
            if (stageConfig == null
                || stageConfig.StageModelPrefab == null
                || ownedModelInstance != null
                || stageRoot == null)
            {
                return;
            }

            GameObject instance = UnityEngine.Object.Instantiate(
                stageConfig.StageModelPrefab,
                stageRoot,
                false);
            Transform instanceTransform = instance.transform;
            ResetVisualLocalTransform(instanceTransform);
            StripCloneSuffix(instanceTransform);
            SetLayerRecursive(instanceTransform, ResolveEffectiveLayer());
            ownedModelInstance = instance;
        }

        private int ResolveEffectiveLayer()
        {
            if (renderLayer >= 0)
            {
                return renderLayer;
            }

            return stageRoot != null ? stageRoot.gameObject.layer : 0;
        }

        private void ApplyStageConfiguration(UI3DStageConfig config)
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

        private void ApplyStageIsolation()
        {
            CaptureAuthoredStagePosition();
            if (stageRoot == null)
            {
                return;
            }

            stageRoot.localPosition = authoredStagePosition + pool.GetOffset(this);
        }

        private void ApplyRenderLayer(int layer)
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

        private static void SetLayerRecursive(Transform node, int layer)
        {
            if (node == null)
            {
                return;
            }

            node.gameObject.layer = layer;
            for (int index = 0; index < node.childCount; index++)
            {
                SetLayerRecursive(node.GetChild(index), layer);
            }
        }

        private void ApplySuppression()
        {
            if (activationStatus != UI3DStageActivationStatus.Active
                || renderCamera == null)
            {
                return;
            }

            if (IsRenderingSuppressed())
            {
                renderCamera.enabled = false;
                return;
            }

            UI3DStageRefreshMode mode = RefreshMode;
            if (mode == UI3DStageRefreshMode.Continuous)
            {
                renderCamera.enabled = true;
                return;
            }

            renderCamera.enabled = false;
            if (mode == UI3DStageRefreshMode.DirtyFrame)
            {
                dirtyPending = true;
                return;
            }

            lastRenderFrame = Time.frameCount - ResolveRefreshInterval();
        }

        private bool IsRenderingSuppressed()
        {
            return renderPaused
                || !hostVisible
                || !isActiveAndEnabled;
        }

        private void MarkDirtyForRedraw()
        {
            if (RefreshMode == UI3DStageRefreshMode.DirtyFrame)
            {
                dirtyPending = true;
            }
        }

        private int ResolveRefreshInterval()
        {
            int interval = stageConfig != null
                ? stageConfig.RefreshIntervalFrames
                : 1;
            return Mathf.Max(1, interval);
        }

        private bool ContainsVisual(GameObject visual)
        {
            for (int index = 0; index < attachedVisuals.Count; index++)
            {
                if (ReferenceEquals(attachedVisuals[index], visual))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ResetVisualLocalTransform(Transform visualTransform)
        {
            visualTransform.localPosition = Vector3.zero;
            visualTransform.localRotation = Quaternion.identity;
            visualTransform.localScale = Vector3.one;
        }

        private static void StripCloneSuffix(Transform visualTransform)
        {
            if (visualTransform.name.EndsWith(
                    CloneSuffix,
                    StringComparison.Ordinal))
            {
                visualTransform.name = visualTransform.name.Substring(
                    0,
                    visualTransform.name.Length - CloneSuffix.Length);
            }
        }

        private static void DestroyStageObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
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
