using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationStyleRequest
    {
        public UIPresentationStyleRequest(
            UIPresentationKey styleKey,
            UIPresentationParameterSet parameters)
        {
            StyleKey = styleKey;
            Parameters = parameters;
        }

        public UIPresentationKey StyleKey { get; }

        public UIPresentationParameterSet Parameters { get; }
    }
}
