using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationPointerEvent
    {
        private readonly int pointerId;
        private readonly UIPresentationKey phase;
        private readonly UIPresentationKey button;
        private readonly UIPresentationTargetToken target;
        private readonly Vector2 normalizedPosition;
        private readonly Vector2 normalizedDelta;
        private readonly float wheelDelta;
        private readonly bool isCancelled;

        public UIPresentationPointerEvent(
            int pointerId,
            UIPresentationKey phase,
            UIPresentationKey button,
            UIPresentationTargetToken target,
            Vector2 normalizedPosition,
            Vector2 normalizedDelta,
            float wheelDelta,
            bool isCancelled)
        {
            this.pointerId = pointerId;
            this.phase = phase;
            this.button = button;
            this.target = target;
            this.normalizedPosition = normalizedPosition;
            this.normalizedDelta = normalizedDelta;
            this.wheelDelta = wheelDelta;
            this.isCancelled = isCancelled;
        }

        public int PointerId => pointerId;

        public UIPresentationKey Phase => phase;

        public UIPresentationKey Button => button;

        public UIPresentationTargetToken Target => target;

        public Vector2 NormalizedPosition => normalizedPosition;

        public Vector2 NormalizedDelta => normalizedDelta;

        public float WheelDelta => wheelDelta;

        public bool IsCancelled => isCancelled;

        public bool IsValid => phase.IsValid && pointerId >= 0;
    }
}
