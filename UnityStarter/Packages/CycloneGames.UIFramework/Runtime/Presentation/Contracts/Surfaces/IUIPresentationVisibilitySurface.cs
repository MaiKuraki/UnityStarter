using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationVisibilitySurface
    {
        bool IsHostVisible { get; }

        void SetHostVisible(bool visible);
    }
}
