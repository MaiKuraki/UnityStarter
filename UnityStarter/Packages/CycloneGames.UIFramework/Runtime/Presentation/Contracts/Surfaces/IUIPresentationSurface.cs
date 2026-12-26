using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationSurface : IDisposable
    {
        string SlotId { get; }

        UIPresentationSurfaceStatus Status { get; }

        UIPresentationKeySet Capabilities { get; }

        UIPresentationResult Activate();

        void Release();
    }
}
