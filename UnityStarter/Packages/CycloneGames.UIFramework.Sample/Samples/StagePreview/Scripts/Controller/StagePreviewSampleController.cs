using CycloneGames.Logging;
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class StagePreviewSampleController : MonoBehaviour
    {
        private static readonly LogChannel Log = UIFrameworkSamplesLog.Channel;

        [SerializeField] private UIEmbedded3DPanel panel;
        [SerializeField] private UIEmbedded3DInputBridge inputBridge;
        [SerializeField] private UIStage3DOrbitController orbitController;
        [SerializeField] private UI3DStageHost stageHost;

        public UIEmbedded3DPanel Panel => panel;

        public UIEmbedded3DInputBridge InputBridge => inputBridge;

        public UIStage3DOrbitController OrbitController => orbitController;

        public UI3DStageHost StageHost => stageHost;

        public bool IsReady => panel != null && panel.IsActive;

        private void Start()
        {
            if (Application.isPlaying)
            {
                Activate();
            }
        }

        public UI3DStageActivationStatus Activate()
        {
            if (panel == null)
            {
                Log.Error(
                    "StagePreviewSampleController requires a UIEmbedded3DPanel reference.");
                return UI3DStageActivationStatus.Failed;
            }

            if (inputBridge != null && orbitController != null)
            {
                inputBridge.SetPointerHandler(orbitController);
            }

            UI3DStageActivationStatus status = panel.Activate();
            if (status == UI3DStageActivationStatus.Active && orbitController != null)
            {
                Transform ownedTarget = panel.OwnedModelInstance != null
                    ? panel.OwnedModelInstance.transform
                    : null;
                orbitController.SetTarget(ownedTarget);
            }

            return status;
        }

        public void Release()
        {
            if (orbitController != null)
            {
                orbitController.SetTarget(null);
            }

            if (panel != null)
            {
                panel.Release();
            }
        }

        public void SetHostVisible(bool visible)
        {
            if (panel != null)
            {
                panel.SetHostVisible(visible);
            }
        }

        public void SetPaused(bool paused)
        {
            if (panel != null)
            {
                panel.SetPaused(paused);
            }
        }

        public void RequestRedraw()
        {
            if (panel != null)
            {
                panel.RequestRedraw();
            }
        }

        private void OnDestroy()
        {
            Release();
        }
    }
}
