using UnityEngine;
using UnityEngine.EventSystems;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class UIEmbedded3DInputBridge
        : MonoBehaviour,
          IPointerDownHandler,
          IPointerUpHandler,
          IPointerClickHandler,
          IDragHandler
    {
        private const int PrimaryPointerId = 0;

        [SerializeField] private UIEmbedded3DPanel panel;
        [SerializeField] private RectTransform displayArea;

        private IUIPresentationSurface surface;
        private IUIPresentationPointerSurface pointerSurface;
        private bool pointerDown;
        private Vector2 lastNormalized;

        public UIEmbedded3DPanel Panel => panel;

        public RectTransform DisplayArea => displayArea;

        public void BindPresentationSurface(IUIPresentationSurface value)
        {
            surface = value;
            pointerSurface = value as IUIPresentationPointerSurface;
            pointerDown = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerSurface == null
                || !TryGetNormalized(eventData, out Vector2 normalized)
                || !TryResolveTarget(normalized, out UIPresentationTargetToken target))
            {
                return;
            }

            lastNormalized = normalized;
            var pointerEvent = new UIPresentationPointerEvent(
                PrimaryPointerId,
                UIPresentationPointerKeys.PhaseDown,
                UIPresentationPointerKeys.ButtonPrimary,
                target,
                normalized,
                default,
                0f,
                false);
            pointerDown = pointerSurface.HandlePointerEvent(in pointerEvent);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pointerDown = false;
            if (pointerSurface != null)
            {
                var pointerEvent = new UIPresentationPointerEvent(
                    PrimaryPointerId,
                    UIPresentationPointerKeys.PhaseUp,
                    UIPresentationPointerKeys.ButtonPrimary,
                    UIPresentationTargetToken.None,
                    lastNormalized,
                    default,
                    0f,
                    false);
                pointerSurface.HandlePointerEvent(in pointerEvent);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!pointerDown
                || pointerSurface == null
                || !TryGetNormalized(eventData, out Vector2 normalized))
            {
                return;
            }

            var pointerEvent = new UIPresentationPointerEvent(
                PrimaryPointerId,
                UIPresentationPointerKeys.PhaseDrag,
                UIPresentationPointerKeys.ButtonPrimary,
                UIPresentationTargetToken.None,
                normalized,
                normalized - lastNormalized,
                0f,
                false);
            pointerSurface.HandlePointerEvent(in pointerEvent);
            lastNormalized = normalized;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (pointerSurface == null
                || !TryGetNormalized(eventData, out Vector2 normalized)
                || !TryResolveTarget(normalized, out UIPresentationTargetToken target))
            {
                return;
            }

            var pointerEvent = new UIPresentationPointerEvent(
                PrimaryPointerId,
                UIPresentationPointerKeys.PhaseClick,
                UIPresentationPointerKeys.ButtonPrimary,
                target,
                normalized,
                default,
                0f,
                false);
            pointerSurface.HandlePointerEvent(in pointerEvent);
        }

        private bool TryResolveTarget(
            Vector2 normalized,
            out UIPresentationTargetToken target)
        {
            target = UIPresentationTargetToken.None;
            if (panel == null
                || surface == null
                || surface.Status != UIPresentationSurfaceStatus.Active)
            {
                return false;
            }

            if (!panel.TryRaycastStage(
                    normalized,
                    out RaycastHit raycastHit)
                || raycastHit.collider == null)
            {
                return false;
            }

            Transform hitTransform = raycastHit.collider.transform;
            if (hitTransform == null)
            {
                return false;
            }

            ulong value = UIPresentationObjectId.TokenValueOf(hitTransform.gameObject);
            if (value == 0UL)
            {
                return false;
            }

            target = new UIPresentationTargetToken(value);
            return true;
        }

        private bool TryGetNormalized(
            PointerEventData eventData,
            out Vector2 normalized)
        {
            normalized = default;
            if (eventData == null || displayArea == null)
            {
                return false;
            }

            Camera eventCamera = eventData.pressEventCamera != null
                ? eventData.pressEventCamera
                : eventData.enterEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    displayArea,
                    eventData.position,
                    eventCamera,
                    out Vector2 local))
            {
                return false;
            }

            Rect rect = displayArea.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            float u = (local.x - rect.xMin) / rect.width;
            float v = (local.y - rect.yMin) / rect.height;
            if (u < 0f || u > 1f || v < 0f || v > 1f)
            {
                return false;
            }

            normalized = new Vector2(u, v);
            return true;
        }
    }
}
