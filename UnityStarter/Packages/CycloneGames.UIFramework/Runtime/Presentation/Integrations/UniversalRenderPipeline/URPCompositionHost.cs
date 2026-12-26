using System;
using System.Collections.Generic;
using CycloneGames.UIFramework.Presentation.Composition;
using UnityEngine;
using UnityEngine.Rendering;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public sealed class URPCompositionHost
        : IUIPresentationCompositionHost,
          IDisposable
    {
        private const int MaximumDimension = 4096;
        private const int MinimumDimension = 16;
        private const int MaxIdleTargetsPerFormat = 2;
        private const int DefaultMaxActiveHandles = 4;
        private const int MaximumActiveHandleBudget = 32;

        private static readonly UIPresentationKeySet SupportedFeatures =
            UIPresentationKeySet.Create(
                UIPresentationFeatureKeys.FullScreenComposition,
                UIPresentationFeatureKeys.SharedPostProcessing,
                UIPresentationFeatureKeys.DepthInterleaving,
                UIPresentationFeatureKeys.ScopedStyling);

        private readonly IUIPresentationResourceProvider resourceProvider;
        private readonly int maxActiveHandles;
        private readonly List<RenderTexture> ldrIdle = new List<RenderTexture>(2);
        private readonly List<RenderTexture> hdrIdle = new List<RenderTexture>(2);
        private int activeHandles;
        private bool disposed;

        public URPCompositionHost(
            IUIPresentationResourceProvider resourceProvider)
            : this(resourceProvider, DefaultMaxActiveHandles)
        {
        }

        public URPCompositionHost(
            IUIPresentationResourceProvider resourceProvider,
            int maxActiveHandles)
        {
            if (maxActiveHandles < 1
                || maxActiveHandles > MaximumActiveHandleBudget)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxActiveHandles),
                    "Composition handle budget must be within 1..32.");
            }

            this.resourceProvider = resourceProvider;
            this.maxActiveHandles = maxActiveHandles;
        }

        public bool IsAvailable =>
            !disposed
            && resourceProvider != null
            && resourceProvider.IsAvailable;

        public int ActiveHandleCount => activeHandles;

        public int MaxActiveHandles => maxActiveHandles;

        public int IdleTargetCount => ldrIdle.Count + hdrIdle.Count;

        public bool Supports(in UIPresentationCompositionRequest request)
        {
            if (!IsAvailable || !request.Validate().Succeeded)
            {
                return false;
            }

            UIPresentationKeySet features = request.Features;
            if (!features.Contains(
                    UIPresentationFeatureKeys.FullScreenComposition))
            {
                return false;
            }

            if (!features.MissingFrom(SupportedFeatures).IsEmpty)
            {
                return false;
            }

            if (features.Contains(UIPresentationFeatureKeys.DepthInterleaving)
                && request.Viewport.Depth < 24)
            {
                return false;
            }

            return true;
        }

        public UIPresentationCompositionHandleResult CreateHandle(
            in UIPresentationCompositionRequest request)
        {
            if (disposed)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.Disposed,
                        "Composition host has been disposed."));
            }

            if (!IsAvailable)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        "Composition resource provider is unavailable."));
            }

            UIPresentationResult validation = request.Validate();
            if (!validation.Succeeded)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        validation.Failure.Detail));
            }

            if (request.Viewport.Width < MinimumDimension
                || request.Viewport.Width > MaximumDimension
                || request.Viewport.Height < MinimumDimension
                || request.Viewport.Height > MaximumDimension)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "Composition viewport dimensions are out of range."));
            }

            UIPresentationKeySet features = request.Features;
            if (!features.Contains(
                    UIPresentationFeatureKeys.FullScreenComposition)
                || !features.MissingFrom(SupportedFeatures).IsEmpty)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.Unsupported,
                        "Composition features are not supported."));
            }

            if (features.Contains(UIPresentationFeatureKeys.DepthInterleaving)
                && request.Viewport.Depth < 24)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "Composition depth interleaving requires a 24-bit depth target."));
            }

            if (activeHandles >= maxActiveHandles)
            {
                return UIPresentationCompositionHandleResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.BudgetRejected,
                        "Active composition handle budget exceeded."));
            }

            activeHandles++;
            var handle = new URPCompositionHandle(
                this,
                resourceProvider,
                in request);
            if (!handle.Initialize(out UIPresentationFailure initializeFailure))
            {
                handle.Dispose();
                return UIPresentationCompositionHandleResult.Fail(
                    initializeFailure.IsFailure
                        ? initializeFailure
                        : new UIPresentationFailure(
                            UIPresentationErrorKeys.InvalidConfiguration,
                            "Composition handle initialization failed."));
            }

            return UIPresentationCompositionHandleResult.Success(handle);
        }

        internal RenderTexture AcquireTarget(
            int width,
            int height,
            int depthBits,
            bool hdr)
        {
            List<RenderTexture> idle = hdr ? hdrIdle : ldrIdle;
            for (int index = idle.Count - 1; index >= 0; index--)
            {
                RenderTexture candidate = idle[index];
                if (candidate != null
                    && candidate.width == width
                    && candidate.height == height
                    && candidate.depth == depthBits)
                {
                    idle.RemoveAt(index);
                    return candidate;
                }
            }

            for (int index = idle.Count - 1; index >= 0; index--)
            {
                RenderTexture stale = idle[index];
                idle.RemoveAt(index);
                DestroyObject(stale);
            }

            RenderTextureFormat format = hdr
                ? RenderTextureFormat.DefaultHDR
                : RenderTextureFormat.ARGB32;
            RenderTextureReadWrite readWrite = hdr
                ? RenderTextureReadWrite.Linear
                : RenderTextureReadWrite.sRGB;
            var target = new RenderTexture(
                width,
                height,
                depthBits,
                format,
                readWrite)
            {
                name = hdr
                    ? "PresentationCompositionHdrTarget"
                    : "PresentationCompositionLdrTarget",
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
            };
            target.Create();
            return target;
        }

        internal void ReleaseTarget(RenderTexture target, bool hdr)
        {
            if (target == null)
            {
                return;
            }

            List<RenderTexture> idle = hdr ? hdrIdle : ldrIdle;
            if (disposed || idle.Count >= MaxIdleTargetsPerFormat)
            {
                DestroyObject(target);
                return;
            }

            idle.Add(target);
        }

        internal void NotifyHandleDisposed()
        {
            if (activeHandles > 0)
            {
                activeHandles--;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            for (int index = 0; index < ldrIdle.Count; index++)
            {
                DestroyObject(ldrIdle[index]);
            }

            for (int index = 0; index < hdrIdle.Count; index++)
            {
                DestroyObject(hdrIdle[index]);
            }

            ldrIdle.Clear();
            hdrIdle.Clear();
        }

        internal static void DestroyObject(UnityEngine.Object target)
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
    }
}
