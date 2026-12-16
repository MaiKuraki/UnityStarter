using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    /// <summary>
    /// Optional capability for clearing provider-owned cache artifacts that the current active
    /// state no longer references. The exact artifact classes are provider-defined; providers
    /// that expose manifest or catalog cache cleanup clear those as well. The operation must
    /// not clear assets retained by the active state and must not invoke Unity process-global
    /// cache resets. Main-thread-affine; cancellation is accepted only before provider mutation.
    /// </summary>
    public interface IAssetPackageCacheCleanup
    {
        UniTask<bool> ClearUnusedCacheAsync(CancellationToken cancellationToken = default);
    }
}
