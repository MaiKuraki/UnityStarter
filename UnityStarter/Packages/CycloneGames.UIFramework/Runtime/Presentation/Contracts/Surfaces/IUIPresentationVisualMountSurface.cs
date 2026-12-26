using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationVisualMountSurface
    {
        int VisualAttachCount { get; }

        int VisualCount { get; }

        UIPresentationResult AttachVisual(
            GameObject visual,
            Transform anchor,
            UIPresentationKey role);

        bool DetachVisual(GameObject visual);
    }
}
