using System;
using System.Collections.Generic;
using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    public readonly struct AssetManifestStageRequest
    {
        private const int MAX_TIMEOUT_SECONDS = 3_600;

        public AssetManifestStageRequest(
            IAssetPackage package,
            string packageVersion,
            int timeoutSeconds = 60)
        {
            if (package == null)
            {
                throw new ArgumentNullException(nameof(package));
            }

            if (string.IsNullOrWhiteSpace(packageVersion))
            {
                throw new ArgumentException("Package version is required.", nameof(packageVersion));
            }

            if (timeoutSeconds <= 0 || timeoutSeconds > MAX_TIMEOUT_SECONDS)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeoutSeconds),
                    $"Manifest staging timeout must be between 1 and {MAX_TIMEOUT_SECONDS} seconds.");
            }

            Package = package;
            PackageVersion = packageVersion;
            TimeoutSeconds = timeoutSeconds;
        }

        public IAssetPackage Package { get; }

        public string PackageVersion { get; }

        public int TimeoutSeconds { get; }
    }

    /// <summary>
    /// Caller-owned multi-package release staging plan. Stages are prepared and owned in the
    /// caller-supplied order. Activation is fail-fast and single-use; providers do not offer a
    /// cross-package transaction, so product-level last-known-good recovery remains required.
    /// </summary>
    public sealed class AssetManifestReleasePlan : IDisposable
    {
        private const int MAX_TIMEOUT_SECONDS = 3_600;

        private readonly IAssetManifestStaging[] _owners;
        private IAssetManifestStage[] _stages;
        private bool _disposed;
        private bool _activationActive;

        private AssetManifestReleasePlan(
            IAssetManifestStaging[] owners,
            IAssetManifestStage[] stages)
        {
            _owners = owners;
            _stages = stages;
        }

        public bool IsDisposed => _disposed;

        public int PackageCount => _disposed ? 0 : _stages.Length;

        public IAssetManifestStage GetStage(int index)
        {
            AssetRuntimeGuard.EnsureMainThread();
            ThrowIfDisposed();
            if ((uint)index >= (uint)_stages.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _stages[index];
        }

        public static async UniTask<AssetManifestReleasePlan> StageAllAsync(
            IReadOnlyList<AssetManifestStageRequest> requests,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            if (requests == null)
            {
                throw new ArgumentNullException(nameof(requests));
            }

            int count = requests.Count;
            if (count == 0)
            {
                throw new ArgumentException("At least one package staging request is required.", nameof(requests));
            }

            var owners = new IAssetManifestStaging[count];
            var stages = new IAssetManifestStage[count];
            for (int i = 0; i < count; i++)
            {
                AssetManifestStageRequest request = requests[i];
                if (request.Package == null)
                {
                    throw new ArgumentException($"Staging request at index {i} has no package.", nameof(requests));
                }

                if (request.Package is not IAssetManifestStaging owner)
                {
                    throw new ArgumentException(
                        $"Package '{request.Package.Name}' does not implement {nameof(IAssetManifestStaging)}.",
                        nameof(requests));
                }

                for (int previous = 0; previous < i; previous++)
                {
                    if (ReferenceEquals(owners[previous], owner))
                    {
                        throw new ArgumentException(
                            $"Package '{request.Package.Name}' appears more than once in the staging group.",
                            nameof(requests));
                    }
                }

                if (string.IsNullOrWhiteSpace(request.PackageVersion))
                {
                    throw new ArgumentException(
                        $"Staging request at index {i} has no package version.",
                        nameof(requests));
                }

                owners[i] = owner;
                if (request.TimeoutSeconds <= 0 || request.TimeoutSeconds > MAX_TIMEOUT_SECONDS)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(requests),
                        $"Staging request at index {i} has an out-of-range timeout.");
                }
            }

            bool success = false;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    AssetManifestStageRequest request = requests[i];
                    IAssetManifestStage stage = await owners[i].StageManifestAsync(
                        request.PackageVersion,
                        request.TimeoutSeconds,
                        cancellationToken);
                    if (stage == null)
                    {
                        throw new InvalidOperationException(
                            $"Package '{request.Package.Name}' returned no staged manifest.");
                    }

                    stages[i] = stage;
                }

                success = true;
                return new AssetManifestReleasePlan(owners, stages);
            }
            finally
            {
                if (!success)
                {
                    DisposeStages(stages);
                }
            }
        }

        /// <summary>
        /// Activates prepared stages in order. Cancellation is honored only before the first
        /// activation starts; once activation begins the sequence runs to a terminal result.
        /// The plan is consumed whether activation succeeds, fails, or throws.
        /// </summary>
        public async UniTask<bool> ActivateAllAsync(
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (timeoutSeconds <= 0 || timeoutSeconds > MAX_TIMEOUT_SECONDS)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeoutSeconds),
                    $"Manifest activation timeout must be between 1 and {MAX_TIMEOUT_SECONDS} seconds.");
            }

            if (_activationActive)
            {
                throw new InvalidOperationException("A staged release plan can only be activated once.");
            }

            _activationActive = true;
            try
            {
                for (int i = 0; i < _stages.Length; i++)
                {
                    IAssetManifestStage stage = _stages[i];
                    if (stage == null)
                    {
                        continue;
                    }

                    bool activated = await _owners[i].ActivateManifestAsync(
                        stage,
                        timeoutSeconds,
                        CancellationToken.None);
                    _stages[i] = null;
                    if (!activated)
                    {
                        return false;
                    }
                }

                return true;
            }
            finally
            {
                _activationActive = false;
                DisposeCore();
            }
        }

        public void Dispose()
        {
            AssetRuntimeGuard.EnsureMainThread();
            if (_disposed)
            {
                return;
            }

            if (_activationActive)
            {
                throw new InvalidOperationException(
                    "A staged release plan cannot be disposed while activation is in progress.");
            }

            DisposeCore();
        }

        private void DisposeCore()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            IAssetManifestStage[] stages = _stages;
            _stages = null;
            if (stages != null)
            {
                DisposeStages(stages);
            }
        }

        private static void DisposeStages(IAssetManifestStage[] stages)
        {
            for (int i = 0; i < stages.Length; i++)
            {
                IAssetManifestStage stage = stages[i];
                if (stage == null)
                {
                    continue;
                }

                stages[i] = null;
                try
                {
                    stage.Dispose();
                }
                catch (Exception ex) when (AssetRuntimeGuard.IsRecoverableException(ex))
                {
                    // Cleanup must not mask the primary staging or activation failure.
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(AssetManifestReleasePlan));
            }
        }
    }
}
