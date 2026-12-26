using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationPointerSurface
    {
        bool HandlePointerEvent(in UIPresentationPointerEvent pointerEvent);

        void SetPointerListener(IUIPresentationPointerListener listener);
    }
}
