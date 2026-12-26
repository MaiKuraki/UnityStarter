using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationResourceRequest
    {
        public UIPresentationResourceRequest(
            string bindingId,
            UIPresentationKey resourceKey)
        {
            BindingId = bindingId ?? string.Empty;
            ResourceKey = resourceKey;
        }

        public string BindingId { get; }

        public UIPresentationKey ResourceKey { get; }
    }
}
