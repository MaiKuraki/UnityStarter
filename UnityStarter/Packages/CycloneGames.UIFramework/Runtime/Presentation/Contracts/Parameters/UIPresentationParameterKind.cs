using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public enum UIPresentationParameterKind : byte
    {
        None = 0,
        Boolean = 1,
        Int64 = 2,
        Float = 3,
        String = 4,
        Vector2 = 5,
        Vector4 = 6,
        Color = 7,
        Object = 8,
    }
}
