using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Stage Preview Content",
        fileName = "StagePreviewContent")]
    public sealed class StagePreviewContentProvider
        : ScriptableObject,
          IUIPresentationContentProvider
    {
        private const string ThreadViolationDetail =
            "Sample stage content acquisition requires the Unity main thread.";
        private const string UnavailableDetail =
            "Sample stage content prefab or content id is not configured.";
        private const string UnsupportedKindDetail =
            "Sample stage content provider does not support the requested content kind.";
        private const string UnknownContentDetail =
            "Sample stage content id is not registered on the provider.";
        private const string InvalidRoleDetail =
            "Sample stage content role must be a valid presentation key.";
        private const string CancelledDetail =
            "Sample stage content acquisition was cancelled.";
        private const string InstantiateFailedDetail =
            "Sample stage visual instantiation failed.";

        [SerializeField] private GameObject stageVisualPrefab;
        [SerializeField] private string contentId = "sample.stage.visual";

        public GameObject StageVisualPrefab => stageVisualPrefab;

        public string ContentId => contentId ?? string.Empty;

        public bool IsAvailable =>
            stageVisualPrefab != null
            && !string.IsNullOrWhiteSpace(contentId);

        public async UniTask<UIPresentationContentResult> AcquireAsync(
            UIPresentationContentRequest request,
            CancellationToken cancellationToken)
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

            if (request.ContentKind != StagePreviewKeys.StageContent)
            {
                return Fail(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedKindDetail);
            }

            if (!string.Equals(
                    request.ContentId,
                    contentId,
                    StringComparison.Ordinal))
            {
                return Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    UnknownContentDetail);
            }

            if (!request.Role.IsValid)
            {
                return Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    InvalidRoleDetail);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return Fail(
                    UIPresentationErrorKeys.Cancelled,
                    CancelledDetail);
            }

            try
            {
                await UniTask.SwitchToMainThread(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return Fail(
                    UIPresentationErrorKeys.Cancelled,
                    CancelledDetail);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return Fail(
                    UIPresentationErrorKeys.Cancelled,
                    CancelledDetail);
            }

            GameObject instance = null;
            try
            {
                instance = Instantiate(
                    stageVisualPrefab,
                    request.Parent,
                    false);
                instance.name = "SampleStageVisual";
                return UIPresentationContentResult.Success(
                    new StagePreviewContentSession(contentId, instance));
            }
            catch (Exception)
            {
                DestroyObject(instance);
                return Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    InstantiateFailedDetail);
            }
        }

        private static UIPresentationContentResult Fail(
            UIPresentationKey errorKey,
            string detail)
        {
            return UIPresentationContentResult.Fail(
                new UIPresentationFailure(errorKey, detail));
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
    }
}
