using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Stage3D
{
    public sealed class UIEmbedded3DInputBridge
        : MonoBehaviour,
          IPointerDownHandler,
          IPointerUpHandler,
          IPointerClickHandler,
          IDragHandler,
          IScrollHandler,
          IPointerMoveHandler
    {
        [SerializeField] private UIEmbedded3DPanel panel;
        [SerializeField] private RectTransform displayArea;
        [SerializeField] private MonoBehaviour pointerHandler;

        private IUIStage3DPointerHandler runtimeHandler;
        private IUIStage3DPointerHandler localHandler;

        public UIEmbedded3DPanel Panel => panel;

        public RectTransform DisplayArea
        {
            get
            {
                if (displayArea != null)
                {
                    return displayArea;
                }

                return panel != null && panel.DisplaySurface != null
                    ? panel.DisplaySurface.rectTransform
                    : null;
            }
        }

        public IUIStage3DPointerHandler PointerHandler => ResolveHandler();

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            localHandler = pointerHandler == null && runtimeHandler == null
                ? GetComponent<IUIStage3DPointerHandler>()
                : null;
        }

        public void SetPointerHandler(IUIStage3DPointerHandler handler)
        {
            StageThread.Check();
            runtimeHandler = handler;
            pointerHandler = handler as MonoBehaviour;
            if (handler == null)
            {
                localHandler = null;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            StageThread.Check();
            Dispatch(eventData, Stage3DPointerPhase.Down, Vector2.zero, Vector2.zero);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            StageThread.Check();
            Dispatch(eventData, Stage3DPointerPhase.Up, Vector2.zero, Vector2.zero);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            StageThread.Check();
            Dispatch(eventData, Stage3DPointerPhase.Click, Vector2.zero, Vector2.zero);
        }

        public void OnDrag(PointerEventData eventData)
        {
            StageThread.Check();
            if (eventData == null)
            {
                return;
            }

            Dispatch(eventData, Stage3DPointerPhase.Drag, eventData.delta, Vector2.zero);
        }

        public void OnScroll(PointerEventData eventData)
        {
            StageThread.Check();
            if (eventData == null)
            {
                return;
            }

            Dispatch(eventData, Stage3DPointerPhase.Scroll, Vector2.zero, eventData.scrollDelta);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            StageThread.Check();
            if (eventData == null)
            {
                return;
            }

            Dispatch(eventData, Stage3DPointerPhase.Move, eventData.delta, Vector2.zero);
        }

        private void Dispatch(
            PointerEventData eventData,
            Stage3DPointerPhase phase,
            Vector2 screenDelta,
            Vector2 scrollDelta)
        {
            IUIStage3DPointerHandler handler = ResolveHandler();
            if (eventData == null || handler == null || panel == null)
            {
                return;
            }

            Camera eventCamera = eventData.pressEventCamera != null
                ? eventData.pressEventCamera
                : eventData.enterEventCamera;
            if (!panel.TryGetNormalizedViewportPosition(
                    eventData.position,
                    eventCamera,
                    out Vector2 normalizedPosition))
            {
                return;
            }

            Vector2 normalizedDelta = Vector2.zero;
            if (screenDelta != Vector2.zero)
            {
                RectTransform area = DisplayArea;
                if (area == null)
                {
                    return;
                }

                Rect rect = area.rect;
                if (rect.width <= 0f || rect.height <= 0f)
                {
                    return;
                }

                normalizedDelta = new Vector2(
                    screenDelta.x / rect.width,
                    screenDelta.y / rect.height);
            }

            // UGUI can emit Move then Drag in one frame with equal deltas; deduplication belongs to consumers.
            var pointerEvent = new StagePointerEvent(
                eventData.pointerId,
                eventData.button,
                phase,
                normalizedPosition,
                normalizedDelta,
                scrollDelta,
                eventData.position,
                screenDelta);
            handler.OnStagePointer(in pointerEvent);
        }

        private IUIStage3DPointerHandler ResolveHandler()
        {
            if (pointerHandler != null)
            {
                return pointerHandler as IUIStage3DPointerHandler;
            }

            return runtimeHandler != null ? runtimeHandler : localHandler;
        }

        private void ResolveReferences()
        {
            if (panel == null)
            {
                panel = GetComponentInParent<UIEmbedded3DPanel>(true);
            }
        }
    }
}
