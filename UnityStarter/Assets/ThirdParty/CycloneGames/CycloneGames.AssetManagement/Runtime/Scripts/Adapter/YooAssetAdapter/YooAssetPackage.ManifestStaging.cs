#if CYCLONEGAMES_HAS_YOOASSET
using System;
using System.Threading;

using Cysharp.Threading.Tasks;
using YooAsset;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class YooAssetPackage : IAssetManifestStaging
    {
        private YooStagedManifest _stagedManifest;
        private YooAssetManifestObservation _manifestObservation;

        public async UniTask<IAssetManifestStage> StageManifestAsync(
            string packageVersion,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDestroyed();
            YooAssetStableToken.ValidatePackageVersion(packageVersion, nameof(packageVersion));
            ValidateTimeoutSeconds(timeoutSeconds);
            if (_stagedManifest != null)
            {
                throw new InvalidOperationException(
                    $"YooAsset package '{Name}' owns an unconsumed staged manifest. Activate or dispose it before staging another version.");
            }

            EnterMaintenanceMutation(nameof(StageManifestAsync));
            try
            {
                bool isUpToDate = TryReadActivePackageVersion(out string activeVersion)
                    && string.Equals(activeVersion, packageVersion, StringComparison.Ordinal);
                YooAssetManifestObservation observation = _manifestObservation;
                observation?.BeginCapture();
                PrefetchManifestOperation operation = _rawPackage.PrefetchManifestAsync(
                    new PrefetchManifestOptions(packageVersion, timeoutSeconds));
                string digest = string.Empty;
                int digestLength = 0;
                bool hasDigest = false;
                try
                {
                    // Manifest prefetch cannot be cancelled in YooAsset. Once started, resolve the
                    // provider operation before returning a staged lease or reporting failure.
                    await operation;
                }
                finally
                {
                    if (observation != null)
                    {
                        hasDigest = observation.EndCapture(out digest, out digestLength);
                    }
                }

                if (operation.Status != EOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"YooAsset package '{Name}' failed to stage manifest '{packageVersion}': {operation.Error}");
                }

                var stage = new YooStagedManifest(
                    this,
                    packageVersion,
                    operation,
                    isUpToDate,
                    hasDigest ? digest : string.Empty,
                    hasDigest ? digestLength : 0);
                _stagedManifest = stage;
                return stage;
            }
            finally
            {
                ExitMaintenanceMutation();
            }
        }

        public async UniTask<bool> ActivateManifestAsync(
            IAssetManifestStage stage,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDestroyed();
            ValidateTimeoutSeconds(timeoutSeconds);
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }

            if (stage is not YooStagedManifest owned || !ReferenceEquals(owned.Owner, this))
            {
                throw new ArgumentException(
                    "The staged manifest does not belong to this YooAsset package.",
                    nameof(stage));
            }

            if (owned.IsDisposed || !ReferenceEquals(_stagedManifest, owned))
            {
                throw new InvalidOperationException(
                    "The staged manifest has already been consumed or disposed.");
            }

            EnterMaintenanceMutation(nameof(ActivateManifestAsync), allowStagedManifest: true);
            _stagedManifest = null;
            try
            {
                string packageVersion = owned.PackageVersion;
                LoadPackageManifestOperation operation = _rawPackage.LoadPackageManifestAsync(
                    new LoadPackageManifestOptions(packageVersion, timeoutSeconds));
                // Active-manifest activation cannot be rolled back in YooAsset. Finish the
                // provider mutation before publishing the stage as consumed.
                await operation;
                if (operation.Status != EOperationStatus.Succeeded)
                {
                    return false;
                }

                _cacheService.AdvanceGeneration();
                return string.Equals(
                    _rawPackage.GetPackageVersion(),
                    packageVersion,
                    StringComparison.Ordinal);
            }
            finally
            {
                ExitMaintenanceMutation();
                owned.DisposeInternal();
            }
        }

        private IDownloader CreateStagedDownloader(
            YooStagedManifest stage,
            string[] tags,
            int downloadingMaxNumber,
            int failedTryAgain)
        {
            AssetRuntimeGuard.EnsureMainThread();
            ThrowIfDestroyed();
            ValidateDownloadControls(downloadingMaxNumber, failedTryAgain);
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }

            if (!ReferenceEquals(stage.Owner, this)
                || stage.IsDisposed
                || !ReferenceEquals(_stagedManifest, stage))
            {
                throw new InvalidOperationException(
                    "Downloads can only be created from the current unconsumed staged manifest.");
            }

            EnsureDownloaderAdmission(0);
            if (tags == null)
            {
                ResourceDownloaderOperation operation = stage.Operation.CreateResourceDownloader(
                    new ResourceDownloaderOptions(downloadingMaxNumber, failedTryAgain));
                return RegisterDownloader(new YooDownloader(operation, _onDownloaderDisposed, 0));
            }

            string[] validatedTags = CloneAndValidateScopeValues(tags, nameof(tags));
            EnsureDownloaderAdmission(validatedTags.Length);
            ResourceDownloaderOperation taggedOperation = stage.Operation.CreateResourceDownloader(
                new ResourceDownloaderOptions(validatedTags, downloadingMaxNumber, failedTryAgain));
            return RegisterDownloader(
                new YooDownloader(taggedOperation, _onDownloaderDisposed, validatedTags.Length));
        }

        private bool TryReadActivePackageVersion(out string packageVersion)
        {
            try
            {
                packageVersion = _rawPackage.GetPackageVersion();
                return !string.IsNullOrEmpty(packageVersion);
            }
            catch (Exception ex) when (AssetRuntimeGuard.IsRecoverableException(ex))
            {
                packageVersion = string.Empty;
                return false;
            }
        }

        private void DisposeStagedManifest()
        {
            YooStagedManifest stage = _stagedManifest;
            if (stage != null)
            {
                _stagedManifest = null;
                stage.DisposeInternal();
            }

            _manifestObservation = null;
        }

        private sealed class YooStagedManifest : IAssetManifestStage, IAssetStagedManifestDownloader
        {
            private readonly YooAssetPackage _owner;
            private readonly string _packageVersion;
            private readonly string _manifestSha256;
            private readonly int _manifestByteLength;
            private readonly bool _isUpToDate;
            private PrefetchManifestOperation _operation;
            private bool _disposed;

            internal YooStagedManifest(
                YooAssetPackage owner,
                string packageVersion,
                PrefetchManifestOperation operation,
                bool isUpToDate,
                string manifestSha256,
                int manifestByteLength)
            {
                _owner = owner;
                _packageVersion = packageVersion;
                _operation = operation;
                _isUpToDate = isUpToDate;
                _manifestSha256 = manifestSha256 ?? string.Empty;
                _manifestByteLength = manifestByteLength;
            }

            internal YooAssetPackage Owner => _owner;

            internal PrefetchManifestOperation Operation => _operation;

            public string PackageVersion
            {
                get
                {
                    ThrowIfDisposed();
                    return _packageVersion;
                }
            }

            public bool IsDisposed => _disposed;

            public bool IsUpToDate => _isUpToDate;

            public bool TryGetManifestDigest(out string sha256Hex, out int byteLength)
            {
                ThrowIfDisposed();
                if (_manifestSha256.Length == 0)
                {
                    sha256Hex = string.Empty;
                    byteLength = 0;
                    return false;
                }

                sha256Hex = _manifestSha256;
                byteLength = _manifestByteLength;
                return true;
            }

            public IDownloader CreateDownloaderForAll(int downloadingMaxNumber, int failedTryAgain)
            {
                return _owner.CreateStagedDownloader(this, null, downloadingMaxNumber, failedTryAgain);
            }

            public IDownloader CreateDownloaderForTags(
                string[] tags,
                int downloadingMaxNumber,
                int failedTryAgain)
            {
                if (tags == null)
                {
                    throw new ArgumentNullException(nameof(tags));
                }

                return _owner.CreateStagedDownloader(this, tags, downloadingMaxNumber, failedTryAgain);
            }

            public void Dispose()
            {
                AssetRuntimeGuard.EnsureMainThread();
                if (_disposed)
                {
                    return;
                }

                if (ReferenceEquals(_owner._stagedManifest, this))
                {
                    _owner._stagedManifest = null;
                }

                DisposeInternal();
            }

            internal void DisposeInternal()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _operation = null;
            }

            private void ThrowIfDisposed()
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(IAssetManifestStage));
                }
            }
        }
    }
}
#endif
