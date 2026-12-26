using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    [CreateAssetMenu(fileName = "UILayer_", menuName = "CycloneGames/UIFramework/Layer Configuration")]
    public sealed class UILayerConfiguration : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Stable layer identity shared by UILayer, UIWindowConfiguration and runtime lookup. Keep this value immutable after authoring; draw order comes from the UIRoot hierarchy and layerList, not from this id or Canvas.sortingOrder.")]
        private string layerID;

        [SerializeField]
        [Tooltip("Optional human-readable label for inspectors and diagnostics. Renaming this label does not change layer routing.")]
        private string displayName;

        public string LayerID => layerID ?? string.Empty;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? LayerID : displayName;
        public bool IsValid => !string.IsNullOrWhiteSpace(layerID);

#if UNITY_EDITOR
        private void OnValidate()
        {
            layerID = layerID?.Trim();
            displayName = displayName?.Trim();
        }
#endif
    }
}
