using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    public interface IUIAssetLease<out TAsset> : IDisposable where TAsset : UnityEngine.Object
    {
        TAsset Asset { get; }
    }

    public interface IUIWindowAssetProvider
    {
        UniTask<IUIAssetLease<UIWindowConfiguration>> AcquireConfigurationAsync(
            string windowId,
            UIAssetLoadContext context,
            CancellationToken cancellationToken);

        UniTask<IUIAssetLease<GameObject>> AcquirePrefabAsync(
            UIAssetReference reference,
            UIAssetLoadContext context,
            CancellationToken cancellationToken);
    }
}
