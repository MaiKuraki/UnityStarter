using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationContentProvider
    {
        bool IsAvailable { get; }

        Cysharp.Threading.Tasks.UniTask<UIPresentationContentResult> AcquireAsync(
            UIPresentationContentRequest request,
            System.Threading.CancellationToken cancellationToken);
    }
}
