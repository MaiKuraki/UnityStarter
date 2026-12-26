using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationPointerListener
    {
        void OnPresentationPointerEvent(
            in UIPresentationPointerEvent pointerEvent);
    }
}
