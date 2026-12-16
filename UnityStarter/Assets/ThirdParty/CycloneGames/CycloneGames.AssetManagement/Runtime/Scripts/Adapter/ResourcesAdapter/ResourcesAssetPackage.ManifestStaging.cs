using System;
using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    /// <summary>
    /// Resources exposes immutable local content with no manifest or remote version source.
    /// Staging therefore succeeds immediately and activation is a no-op that preserves the
    /// caller-supplied version token for provider-neutral update orchestration.
    /// </summary>
    internal sealed partial class ResourcesAssetPackage : IAssetManifestStaging
    {
        private const int MAX_MAINTENANCE_TIMEOUT_SECONDS = 3_600;

        private ResourcesStagedManifest _stagedManifest;

        public UniTask<IAssetManifestStage> StageManifestAsync(
            string packageVersion,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDestroyed();
            if (string.IsNullOrWhiteSpace(packageVersion) || packageVersion.Length > 128)
            {
                throw new ArgumentException(
                    "Package version must be a non-empty token of at most 128 characters.",
                    nameof(packageVersion));
            }

            ValidateMaintenanceTimeout(timeoutSeconds);
            if (_stagedManifest != null)
            {
                throw new InvalidOperationException(
                    $"Resources package '{Name}' owns an unconsumed staged manifest. Activate or dispose it before staging another version.");
            }

            var stage = new ResourcesStagedManifest(this, packageVersion);
            _stagedManifest = stage;
            return UniTask.FromResult<IAssetManifestStage>(stage);
        }

        public UniTask<bool> ActivateManifestAsync(
            IAssetManifestStage stage,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDestroyed();
            ValidateMaintenanceTimeout(timeoutSeconds);
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }

            if (stage is not ResourcesStagedManifest owned || !ReferenceEquals(owned.Owner, this))
            {
                throw new ArgumentException(
                    "The staged manifest does not belong to this Resources package.",
                    nameof(stage));
            }

            if (owned.IsDisposed || !ReferenceEquals(_stagedManifest, owned))
            {
                throw new InvalidOperationException(
                    "The staged manifest has already been consumed or disposed.");
            }

            _stagedManifest = null;
            owned.DisposeInternal();
            return UniTask.FromResult(true);
        }

        private void DisposeStagedManifest()
        {
            ResourcesStagedManifest stage = _stagedManifest;
            if (stage == null)
            {
                return;
            }

            _stagedManifest = null;
            stage.DisposeInternal();
        }

        private static void ValidateMaintenanceTimeout(int timeoutSeconds)
        {
            if (timeoutSeconds <= 0 || timeoutSeconds > MAX_MAINTENANCE_TIMEOUT_SECONDS)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeoutSeconds),
                    $"Maintenance timeout must be between 1 and {MAX_MAINTENANCE_TIMEOUT_SECONDS} seconds.");
            }
        }

        private sealed class ResourcesStagedManifest : IAssetManifestStage
        {
            private readonly ResourcesAssetPackage _owner;
            private readonly string _packageVersion;
            private bool _disposed;

            internal ResourcesStagedManifest(
                ResourcesAssetPackage owner,
                string packageVersion)
            {
                _owner = owner;
                _packageVersion = packageVersion;
            }

            internal ResourcesAssetPackage Owner => _owner;

            public string PackageVersion
            {
                get
                {
                    if (_disposed)
                    {
                        throw new ObjectDisposedException(nameof(IAssetManifestStage));
                    }

                    return _packageVersion;
                }
            }

            public bool IsDisposed => _disposed;

            public bool IsUpToDate => true;

            public bool TryGetManifestDigest(out string sha256Hex, out int byteLength)
            {
                sha256Hex = string.Empty;
                byteLength = 0;
                return false;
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
                _disposed = true;
            }
        }
    }
}
