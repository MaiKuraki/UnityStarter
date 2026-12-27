using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class UIStage3DOrbitController : MonoBehaviour, IUIStage3DPointerHandler
    {
        [SerializeField] private UIEmbedded3DPanel panel;
        [SerializeField] private Transform target;
        [SerializeField] private float dragDegreesPerUnit = 180f;
        [SerializeField] private bool rotateOnClickTarget;
        [SerializeField] private float clickRotationDegrees = 45f;

        public UIEmbedded3DPanel Panel => panel;

        public Transform Target => target;

        public void SetTarget(Transform value)
        {
            target = value;
        }

        public float DragDegreesPerUnit => dragDegreesPerUnit;

        public bool RotateOnClickTarget => rotateOnClickTarget;

        public float ClickRotationDegrees => clickRotationDegrees;

        private void Awake()
        {
            if (panel == null)
            {
                panel = GetComponentInParent<UIEmbedded3DPanel>(true);
            }
        }

        public void OnStagePointer(in StagePointerEvent pointerEvent)
        {
            if (!isActiveAndEnabled || target == null)
            {
                return;
            }

            switch (pointerEvent.Phase)
            {
                case Stage3DPointerPhase.Drag:
                    target.Rotate(
                        0f,
                        -pointerEvent.NormalizedDelta.x * dragDegreesPerUnit,
                        0f,
                        Space.Self);
                    if (panel != null)
                    {
                        panel.RequestRedraw();
                    }
                    break;
                case Stage3DPointerPhase.Click:
                    if (rotateOnClickTarget
                        && panel != null
                        && panel.TryRaycastStage(
                            pointerEvent.NormalizedPosition,
                            out RaycastHit _))
                    {
                        target.Rotate(
                            0f,
                            clickRotationDegrees,
                            0f,
                            Space.Self);
                        panel.RequestRedraw();
                    }
                    break;
            }
        }
    }
}
