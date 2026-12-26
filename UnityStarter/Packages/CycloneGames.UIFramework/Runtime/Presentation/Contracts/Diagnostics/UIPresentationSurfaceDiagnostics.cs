using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationSurfaceDiagnostics
    {
        public UIPresentationSurfaceDiagnostics(
            string slotId,
            UIPresentationSurfaceStatus status,
            UIPresentationKeySet capabilities,
            bool isHostVisible,
            bool isPaused,
            int refreshCount,
            int redrawRequestCount,
            int pointerDownCount,
            int pointerDragCount,
            int clickCount,
            int visualAttachCount,
            int visualCount,
            UIPresentationTargetToken lastTarget,
            UIPresentationKey lastPointerPhase)
        {
            SlotId = slotId;
            Status = status;
            Capabilities = capabilities;
            IsHostVisible = isHostVisible;
            IsPaused = isPaused;
            RefreshCount = refreshCount;
            RedrawRequestCount = redrawRequestCount;
            PointerDownCount = pointerDownCount;
            PointerDragCount = pointerDragCount;
            ClickCount = clickCount;
            VisualAttachCount = visualAttachCount;
            VisualCount = visualCount;
            LastTarget = lastTarget;
            LastPointerPhase = lastPointerPhase;
        }

        public string SlotId { get; }

        public UIPresentationSurfaceStatus Status { get; }

        public UIPresentationKeySet Capabilities { get; }

        public bool IsHostVisible { get; }

        public bool IsPaused { get; }

        public int RefreshCount { get; }

        public int RedrawRequestCount { get; }

        public int PointerDownCount { get; }

        public int PointerDragCount { get; }

        public int ClickCount { get; }

        public int VisualAttachCount { get; }

        public int VisualCount { get; }

        public UIPresentationTargetToken LastTarget { get; }

        public UIPresentationKey LastPointerPhase { get; }
    }
}
