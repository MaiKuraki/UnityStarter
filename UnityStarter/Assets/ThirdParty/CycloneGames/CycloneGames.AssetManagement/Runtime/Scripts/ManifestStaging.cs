using System;
using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    /// <summary>
    /// Provider-neutral hook for verifying raw manifest bytes before a provider accepts a
    /// package manifest. Returning false rejects the manifest without modifying the buffer.
    /// </summary>
    public interface IManifestIntegrityVerifier
    {
        bool VerifyManifest(byte[] bytes, int byteCount);
    }

    /// <summary>
    /// Optional capability for providers that can prepare a versioned package manifest without
    /// switching the active manifest. Stage is caller-owned, single-use, and main-thread-affine.
    /// <see cref="ActivateManifestAsync"/> consumes the stage on success and failure. A failed
    /// activation must leave the previously active manifest unchanged.
    /// </summary>
    public interface IAssetManifestStaging
    {
        UniTask<IAssetManifestStage> StageManifestAsync(
            string packageVersion,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default);

        UniTask<bool> ActivateManifestAsync(
            IAssetManifestStage stage,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Caller-owned staged manifest lease. Disposing an unconsumed stage releases package
    /// ownership; disposing an already consumed stage is an idempotent no-op.
    /// </summary>
    public interface IAssetManifestStage : IDisposable
    {
        string PackageVersion { get; }
        bool IsDisposed { get; }
        bool IsUpToDate { get; }

        /// <summary>
        /// Returns the staged manifest digest when the provider captures raw manifest
        /// bytes during staging. Providers that do not expose manifest bytes return false.
        /// </summary>
        bool TryGetManifestDigest(out string sha256Hex, out int byteLength);
    }

    /// <summary>
    /// Optional capability on a staged manifest to create downloads resolved against the staged
    /// manifest rather than the active one. Downloaders remain caller-owned leases registered
    /// with the package so package shutdown can drain their terminal state.
    /// </summary>
    public interface IAssetStagedManifestDownloader
    {
        IDownloader CreateDownloaderForAll(int downloadingMaxNumber, int failedTryAgain);

        IDownloader CreateDownloaderForTags(
            string[] tags,
            int downloadingMaxNumber,
            int failedTryAgain);
    }
}
