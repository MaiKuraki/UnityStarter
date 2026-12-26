using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationContentSession : IDisposable
    {
        bool IsMounted { get; }

        bool IsReleased { get; }

        GameObject Root { get; }

        UIPresentationResult Mount(Transform anchor, UIPresentationKey role);

        UIPresentationResult SetPaused(bool paused);

        UIPresentationResult Unmount();

        void Release();
    }
}
