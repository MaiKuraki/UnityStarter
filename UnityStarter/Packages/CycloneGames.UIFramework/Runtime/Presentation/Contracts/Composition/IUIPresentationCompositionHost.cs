using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public interface IUIPresentationCompositionHost
    {
        bool IsAvailable { get; }

        int ActiveHandleCount { get; }

        int MaxActiveHandles { get; }

        bool Supports(in UIPresentationCompositionRequest request);

        UIPresentationCompositionHandleResult CreateHandle(
            in UIPresentationCompositionRequest request);
    }
}
