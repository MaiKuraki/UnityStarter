using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationResourcePreloader
    {
        Cysharp.Threading.Tasks.UniTask<UIPresentationResourceLeaseResult> PreloadAsync(
            UIPresentationResourceRequest request,
            System.Threading.CancellationToken cancellationToken);
    }
}
