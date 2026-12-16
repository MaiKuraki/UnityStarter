using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class AddressablesAssetPackage : IAssetPackageCacheCleanup
    {
        UniTask<bool> IAssetPackageCacheCleanup.ClearUnusedCacheAsync(CancellationToken cancellationToken)
        {
            return CleanUnusedBundleCacheAsync(cancellationToken);
        }
    }
}
