using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public interface IUIPresentationCompositionVisibilityControl
    {
        void SetVisible(bool visible);

        void SetPaused(bool paused);
    }
}
