using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Stage Preview Resources",
        fileName = "StagePreviewResources")]
    public sealed class StagePreviewResourceProvider
        : ScriptableObject,
          IUIPresentationResourceProvider,
          IUIPresentationResourcePreloader
    {
        private const string ThreadViolationDetail =
            "Sample stage resource resolution requires the Unity main thread.";
        private const string UnavailableDetail =
            "Sample stage resource material or binding id is not configured.";
        private const string UnsupportedBindingDetail =
            "Sample stage resource binding id is not configured on this provider.";
        private const string UnavailableKeyDetail =
            "Sample stage resource key is not available from this provider.";
        private const string CancelledDetail =
            "Sample stage resource prefetch was cancelled.";

        [SerializeField] private string bindingId = "sample-stage";
        [SerializeField] private Material stageMaterial;

        public string BindingId => bindingId ?? string.Empty;

        public Material StageMaterial => stageMaterial;

        public bool IsAvailable =>
            stageMaterial != null
            && !string.IsNullOrWhiteSpace(bindingId);

        public UIPresentationResourceLeaseResult Resolve(
            in UIPresentationResourceRequest request)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                return Fail(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (!IsAvailable)
            {
                return Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    UnavailableDetail);
            }

            if (!string.IsNullOrEmpty(request.BindingId)
                && !string.Equals(
                    request.BindingId,
                    bindingId,
                    StringComparison.Ordinal))
            {
                return Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    UnsupportedBindingDetail);
            }

            if (request.ResourceKey != StagePreviewKeys.StageMaterial)
            {
                return Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    UnavailableKeyDetail);
            }

            return UIPresentationResourceLeaseResult.Success(
                new StagePreviewMaterialLease(
                    StagePreviewKeys.StageMaterial,
                    stageMaterial));
        }

        public UniTask<UIPresentationResourceLeaseResult> PreloadAsync(
            UIPresentationResourceRequest request,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return UniTask.FromResult(Fail(
                    UIPresentationErrorKeys.Cancelled,
                    CancelledDetail));
            }

            return UniTask.FromResult(Resolve(in request));
        }

        private static UIPresentationResourceLeaseResult Fail(
            UIPresentationKey errorKey,
            string detail)
        {
            return UIPresentationResourceLeaseResult.Fail(
                new UIPresentationFailure(errorKey, detail));
        }
    }
}
