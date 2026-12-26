using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationContentRequest
    {
        public UIPresentationContentRequest(
            UIPresentationKey contentKind,
            string contentId,
            Transform parent,
            UIPresentationKey role)
        {
            ContentKind = contentKind;
            ContentId = contentId ?? string.Empty;
            Parent = parent;
            Role = role;
        }

        public UIPresentationKey ContentKind { get; }

        public string ContentId { get; }

        public Transform Parent { get; }

        public UIPresentationKey Role { get; }
    }
}
