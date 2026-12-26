using System;
using System.Threading;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.URPComposition
{
    public sealed class URPCompositionSampleController : MonoBehaviour
    {
        private static readonly LogChannel Log = URPCompositionSampleLog.Channel;

        [SerializeField] private RectTransform hostRoot;
        [SerializeField] private UIPresentationProfile profile;
        [SerializeField] private URPCompositionResources resources;
        [SerializeField] private GameObject visualPrefab;
        [SerializeField] private int viewportWidth = 512;
        [SerializeField] private int viewportHeight = 288;
        [SerializeField] private int viewportDepth = 24;
        [SerializeField] private float rotationSpeedDegreesPerSecond = 45f;

        private URPCompositionHost host;
        private UIPresentationBackendRegistry registry;
        private UIPresentationSurfaceFactory factory;
        private IUIPresentationSurface surface;
        private GameObject visualInstance;
        private bool initialized;
        private bool disposed;

        public IUIPresentationSurface Surface => surface;

        public bool IsActive =>
            initialized
            && !disposed
            && surface != null
            && surface.Status == UIPresentationSurfaceStatus.Active;

        public URPCompositionHost Host => host;

        public GameObject VisualInstance => visualInstance;

        private void Start()
        {
            if (Application.isPlaying)
            {
                InitializeAsync(this.GetCancellationTokenOnDestroy()).Forget();
            }
        }

        public async UniTask<bool> InitializeAsync(
            CancellationToken cancellationToken)
        {
            if (disposed || initialized)
            {
                return IsActive;
            }

            if (hostRoot == null
                || profile == null
                || resources == null
                || visualPrefab == null)
            {
                Log.Error(
                    "[URPCompositionSample] Composition sample requires host root, profile, resources and visual prefab references.");
                return false;
            }

            try
            {
                await UniTask.SwitchToMainThread(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            var createdHost = new URPCompositionHost(resources);
            var createdRegistry = new UIPresentationBackendRegistry();
            UIPresentationSurfaceFactory createdFactory = null;
            IUIPresentationSurface createdSurface = null;
            GameObject createdVisual = null;
            bool ownershipTransferred = false;
            try
            {
                var failureSink = new SampleURPFailureSink();
                var backend = new UIPresentationCompositionBackend(createdHost);
                UIPresentationResult registration =
                    createdRegistry.Register(backend);
                if (!registration.Succeeded)
                {
                    Log.Error(
                        "[URPCompositionSample] Failed to register composition backend.");
                    return false;
                }

                createdFactory = new UIPresentationSurfaceFactory(
                    createdRegistry,
                    failureSink);
                var spec = new UIPresentationSurfaceSpec(
                    "URPCompositionWindow",
                    profile,
                    "sample.ui.urp.composition",
                    hostRoot,
                    new UIPresentationViewportSize(
                        viewportWidth,
                        viewportHeight,
                        viewportDepth),
                    5,
                    new UIPresentationRefreshPolicy(
                        UIPresentationRefreshModeKeys.Continuous,
                        1),
                    UIPresentationKeySet.Empty);
                UIPresentationSurfaceResult createResult =
                    createdFactory.CreateSurface(in spec);
                if (!createResult.Succeeded)
                {
                    Log.Error(
                        "[URPCompositionSample] Composition surface creation failed.");
                    return false;
                }

                createdSurface = createResult.Surface;
                UIPresentationResult activation =
                    createdFactory.ActivateSurface(in spec, createdSurface);
                if (!activation.Succeeded)
                {
                    Log.Error(
                        "[URPCompositionSample] Composition surface activation failed.");
                    return false;
                }

                createdVisual = UnityEngine.Object.Instantiate(
                    visualPrefab);
                createdVisual.name = "URPCompositionVisual";
                createdVisual.transform.position = new Vector3(0f, 1.2f, 0f);
                createdVisual.transform.rotation = Quaternion.identity;
                createdVisual.transform.localScale = Vector3.one * 1.4f;

                surface = createdSurface;
                host = createdHost;
                registry = createdRegistry;
                factory = createdFactory;
                visualInstance = createdVisual;
                initialized = true;
                ownershipTransferred = true;
                Log.Info(
                    profile.ProfileId,
                    static (profileId, builder) => builder
                        .Append("[URPCompositionSample] Composition ready for profile '")
                        .Append(profileId)
                        .Append("'."));
                return true;
            }
            catch (Exception exception)
            {
                Log.Error(
                    exception,
                    "[URPCompositionSample] Composition initialization failed.");
                return false;
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    DestroyObject(createdVisual);
                    createdSurface?.Dispose();
                    createdRegistry.Clear();
                    createdHost.Dispose();
                }
            }
        }

        private void Update()
        {
            if (!IsActive
                || visualInstance == null
                || rotationSpeedDegreesPerSecond == 0f)
            {
                return;
            }

            visualInstance.transform.Rotate(
                0f,
                rotationSpeedDegreesPerSecond * Time.deltaTime,
                0f,
                Space.Self);
        }

        public bool RotateVisual(float yawDegrees)
        {
            if (!IsActive || visualInstance == null || yawDegrees == 0f)
            {
                return false;
            }

            visualInstance.transform.Rotate(
                0f,
                yawDegrees,
                0f,
                Space.Self);
            return true;
        }

        public void SetPaused(bool paused)
        {
            if (surface is IUIPresentationPauseSurface pauseSurface)
            {
                pauseSurface.SetPaused(paused);
            }
        }

        public void SetHostVisible(bool visible)
        {
            if (surface is IUIPresentationVisibilitySurface visibilitySurface)
            {
                visibilitySurface.SetHostVisible(visible);
            }
        }

        public void Shutdown()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            initialized = false;
            GameObject currentVisual = visualInstance;
            visualInstance = null;
            IUIPresentationSurface currentSurface = surface;
            surface = null;
            UIPresentationBackendRegistry currentRegistry = registry;
            registry = null;
            URPCompositionHost currentHost = host;
            host = null;
            factory = null;
            DestroyObject(currentVisual);
            try
            {
                currentSurface?.Dispose();
            }
            finally
            {
                currentRegistry?.Clear();
                currentHost?.Dispose();
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        private static void DestroyObject(GameObject target)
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

        private sealed class SampleURPFailureSink : IUIPresentationFailureSink
        {
            public void Report(in UIPresentationFailureReport report)
            {
                Log.Error(
                    report,
                    static (value, builder) => builder
                        .Append("[URPCompositionSample] Presentation failed: profile='")
                        .Append(value.ProfileId)
                        .Append("' backend='")
                        .Append(value.BackendKey.Value)
                        .Append("' slot='")
                        .Append(value.SlotId)
                        .Append("' error='")
                        .Append(value.Failure.IsFailure
                            ? value.Failure.ErrorKey.Value
                            : string.Empty)
                        .Append("'."));
            }
        }
    }
}
