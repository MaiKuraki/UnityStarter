using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationStylingProvider
    {
        bool IsAvailable { get; }

        UIPresentationStyleResult Resolve(
            in UIPresentationStyleRequest request);
    }
}
