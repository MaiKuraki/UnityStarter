using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationResourceProvider
    {
        bool IsAvailable { get; }

        UIPresentationResourceLeaseResult Resolve(
            in UIPresentationResourceRequest request);
    }
}
