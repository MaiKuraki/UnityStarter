using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/URP Camera Stack Routing Config",
        fileName = "URPCameraStackRoutingConfig")]
    public class URPCameraStackRoutingConfig : UIPresentationBackendConfig
    {
        [SerializeField] private float canvasPlaneDistance = 1f;
        [SerializeField] private int cullingMask = -1;
        [SerializeField] private bool renderPostProcessing;
        [SerializeField] private bool clearDepth = true;

        public URPCameraStackRoutingSettings Settings =>
            new URPCameraStackRoutingSettings(
                canvasPlaneDistance,
                cullingMask,
                renderPostProcessing,
                clearDepth);

        public override UIPresentationResult Validate()
        {
            if (!Settings.TryValidate(out string error))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    error);
            }

            return UIPresentationResult.Success;
        }

        public override UIPresentationParameterSet CollectParameters()
        {
            return Settings.ToParameters();
        }
    }
}
