using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public interface IUIPresentationCompositionHandle : IDisposable
    {
        bool IsActive { get; }

        RectTransform ViewportRoot { get; }

        Transform ContentRoot { get; }

        UIPresentationViewportSize Viewport { get; }

        void Release();
    }
}
