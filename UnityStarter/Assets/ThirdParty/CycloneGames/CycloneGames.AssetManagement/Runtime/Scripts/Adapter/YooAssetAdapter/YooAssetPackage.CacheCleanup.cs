#if CYCLONEGAMES_HAS_YOOASSET
using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class YooAssetPackage : IAssetPackageCacheCleanup
    {
        UniTask<bool> IAssetPackageCacheCleanup.ClearUnusedCacheAsync(CancellationToken cancellationToken)
        {
            return ClearUnusedCacheFilesAsync(cancellationToken);
        }
    }
}
#endif
