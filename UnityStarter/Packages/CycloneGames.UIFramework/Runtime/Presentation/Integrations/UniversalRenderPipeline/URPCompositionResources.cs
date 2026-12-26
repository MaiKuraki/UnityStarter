using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/URP Presentation Composition Resources",
        fileName = "URPCompositionResources")]
    public class URPCompositionResources
        : ScriptableObject,
          IUIPresentationResourceProvider
    {
        private const string IncompleteResourceDetail =
            "Composition resource asset is missing the required material.";
        private const string UnsupportedBindingDetail =
            "Composition resource binding is not configured on the default resources asset.";
        private const string UnavailableKeyDetail =
            "Composition resource key is not available from the default resources asset.";

        [SerializeField] private Material stylizeMaterial;

        public Material StylizeMaterial => stylizeMaterial;

        public bool IsAvailable => stylizeMaterial != null;

        public virtual UIPresentationResourceLeaseResult Resolve(
            in UIPresentationResourceRequest request)
        {
            if (!IsAvailable)
            {
                return UIPresentationResourceLeaseResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        IncompleteResourceDetail));
            }

            if (!string.IsNullOrEmpty(request.BindingId))
            {
                return UIPresentationResourceLeaseResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        UnsupportedBindingDetail));
            }

            if (request.ResourceKey != URPCompositionResourceKeys.StylizeMaterial)
            {
                return UIPresentationResourceLeaseResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        UnavailableKeyDetail));
            }

            return UIPresentationResourceLeaseResult.Success(
                new URPCompositionMaterialLease(
                    URPCompositionResourceKeys.StylizeMaterial,
                    stylizeMaterial));
        }
    }
}
