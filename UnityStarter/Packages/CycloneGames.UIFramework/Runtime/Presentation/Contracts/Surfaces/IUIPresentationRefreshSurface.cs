using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationRefreshSurface
    {
        int RefreshCount { get; }

        int RedrawRequestCount { get; }

        void RequestRedraw();
    }
}
