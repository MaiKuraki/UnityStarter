using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    [CreateAssetMenu(fileName = "UIWindow_", menuName = "CycloneGames/UIFramework/Window Configuration")]
    public sealed class UIWindowConfiguration : ScriptableObject
    {
        public enum PrefabSource
        {
            PrefabReference = 0,
            PathLocation = 1,
            AssetReference = 2,
        }

        public enum SubCanvasPolicy
        {
            InheritLayerCanvas = 0,
            IsolatedCanvas = 1,
        }

        [SerializeField] private string windowId;
        [SerializeField] private PrefabSource source = PrefabSource.PrefabReference;
        [SerializeField] private UIWindow windowPrefab;
        [SerializeField] private UIAssetReference prefabAssetRef;
        [SerializeField] private string prefabLocation;
        [SerializeField] private UILayerConfiguration layer;
        [SerializeField, Range(-100, 400)]
        [Tooltip("Ordering within one layer: higher values render later (in front); equal values keep insertion order. The range is an authoring sanity bound for sibling ordering only, not a sorting-slot budget.")]
        private int priority;
        [SerializeField] private bool isSceneBound;
        [SerializeField] private SubCanvasPolicy subCanvasPolicy = SubCanvasPolicy.InheritLayerCanvas;
        [SerializeField]
        [Tooltip("When enabled, SetVisible(false) also deactivates the GameObject so hidden windows are fully culled from rendering instead of only fading their CanvasGroup.")]
        private bool cullWhenHidden;

        public string WindowId => windowId ?? string.Empty;
        public PrefabSource Source => source;
        public UIWindow WindowPrefab => source == PrefabSource.PrefabReference ? windowPrefab : null;
        public UIAssetReference PrefabAssetReference =>
            source == PrefabSource.AssetReference ? prefabAssetRef : default;
        public string PrefabLocation => source == PrefabSource.PathLocation
            ? prefabLocation ?? string.Empty
            : string.Empty;
        public UILayerConfiguration Layer => layer;
        public int Priority => priority;
        public bool IsSceneBound => isSceneBound;
        public SubCanvasPolicy CanvasIsolationPolicy => subCanvasPolicy;
        public bool CullWhenHidden => cullWhenHidden;

        public UIAssetReference EffectiveAssetReference
        {
            get
            {
                switch (source)
                {
                    case PrefabSource.AssetReference:
                        return prefabAssetRef;
                    case PrefabSource.PathLocation:
                        return new UIAssetReference(prefabLocation);
                    default:
                        return default;
                }
            }
        }

        public bool IsConfigured
        {
            get
            {
                if (string.IsNullOrWhiteSpace(windowId) || layer == null || !layer.IsValid)
                {
                    return false;
                }

                switch (source)
                {
                    case PrefabSource.PrefabReference:
                        return windowPrefab != null;
                    case PrefabSource.AssetReference:
                        return prefabAssetRef.IsValid;
                    case PrefabSource.PathLocation:
                        return !string.IsNullOrWhiteSpace(prefabLocation);
                    default:
                        return false;
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            windowId = windowId?.Trim();
            prefabLocation = prefabLocation?.Trim();

            int sourceValue = (int)source;
            if (sourceValue < (int)PrefabSource.PrefabReference || sourceValue > (int)PrefabSource.AssetReference)
            {
                source = PrefabSource.PrefabReference;
            }

            int policyValue = (int)subCanvasPolicy;
            if (policyValue < (int)SubCanvasPolicy.InheritLayerCanvas
                || policyValue > (int)SubCanvasPolicy.IsolatedCanvas)
            {
                subCanvasPolicy = SubCanvasPolicy.InheritLayerCanvas;
            }
        }
#endif
    }
}
