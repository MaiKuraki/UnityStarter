using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationResourceLease : IDisposable
    {
        UIPresentationKey ResourceKey { get; }

        UnityEngine.Object Resource { get; }

        bool IsReleased { get; }

        void Release();
    }
}
