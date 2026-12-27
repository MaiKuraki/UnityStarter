using UnityEngine;
using UnityEngine.EventSystems;

namespace CycloneGames.UIFramework.Stage3D
{
    public readonly struct StagePointerEvent
    {
        public StagePointerEvent(
            int pointerId,
            PointerEventData.InputButton button,
            Stage3DPointerPhase phase,
            Vector2 normalizedPosition,
            Vector2 normalizedDelta,
            Vector2 scrollDelta,
            Vector2 screenPosition,
            Vector2 screenDelta)
        {
            PointerId = pointerId;
            Button = button;
            Phase = phase;
            NormalizedPosition = normalizedPosition;
            NormalizedDelta = normalizedDelta;
            ScrollDelta = scrollDelta;
            ScreenPosition = screenPosition;
            ScreenDelta = screenDelta;
        }

        public int PointerId { get; }

        public PointerEventData.InputButton Button { get; }

        public Stage3DPointerPhase Phase { get; }

        public Vector2 NormalizedPosition { get; }

        // Scales x and y by independent axis extents; use ScreenDelta for aspect-preserving angles.
        public Vector2 NormalizedDelta { get; }

        public Vector2 ScrollDelta { get; }

        public Vector2 ScreenPosition { get; }

        public Vector2 ScreenDelta { get; }
    }
}
