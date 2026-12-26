using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationPauseSurface
    {
        bool IsPaused { get; }

        void SetPaused(bool paused);
    }
}
