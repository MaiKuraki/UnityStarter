using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationSurfaceSpec
    {
        public UIPresentationSurfaceSpec(
            string windowId,
            UIPresentationProfile profile,
            string slotId,
            RectTransform hostRoot,
            UIPresentationViewportSize viewportSize,
            int renderLayer,
            UIPresentationRefreshPolicy refresh,
            UIPresentationKeySet requiredCapabilities)
        {
            WindowId = windowId ?? string.Empty;
            Profile = profile;
            SlotId = slotId;
            HostRoot = hostRoot;
            ViewportSize = viewportSize;
            RenderLayer = renderLayer;
            Refresh = refresh;
            RequiredCapabilities = requiredCapabilities;
        }

        public string WindowId { get; }

        public UIPresentationProfile Profile { get; }

        public string SlotId { get; }

        public RectTransform HostRoot { get; }

        public UIPresentationViewportSize ViewportSize { get; }

        public int RenderLayer { get; }

        public UIPresentationRefreshPolicy Refresh { get; }

        public UIPresentationKeySet RequiredCapabilities { get; }
    }
}
