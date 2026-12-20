using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    /// <summary>
    /// Optional capability for resolving and activating the initial manifest version of a
    /// bootstrap package when product code does not own a known version token yet.
    /// </summary>
    public interface IAssetManifestBootstrap
    {
        UniTask<string> RequestManifestVersionAsync(
            CancellationToken cancellationToken = default);

        UniTask<bool> ActivateManifestVersionAsync(
            string packageVersion,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default);
    }
}
