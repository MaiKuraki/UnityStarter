using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Stage3D
{
    public enum UI3DStageActivationStatus
    {
        Inactive = 0,
        Active = 1,
        Rejected = 2,
        Queued = 3,
        Failed = 4,
        Disposed = 5,
    }
}
