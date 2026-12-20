using System;
using System.Collections.Generic;
using System.Threading;

using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;

using CycloneGames.Logging;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class AddressablesAssetPackage : IAssetManifestStaging
    {
        private const int MAX_STAGED_CATALOG_COUNT = 1_024;
        private const int MAX_MAINTENANCE_TIMEOUT_SECONDS = 3_600;

        private AddressablesStagedManifest _stagedManifest;

        public async UniTask<IAssetManifestStage> StageManifestAsync(
            string packageVersion,
            int timeoutSeconds = 60,
            CancellationToken cancellationToken = default)
        {
            AssetRuntimeGuard.EnsureMainThread();
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDestroyed();
            if (string.IsNullOrWhiteSpace(packageVersion) || packageVersion.Length > 128)
            {
                throw new ArgumentException("Package version must be a non-empty token of at most 128 characters.", nameof(packageVersion));
            }

            ValidateMaintenanceTimeout(timeoutSeconds);
            if (_stagedManifest != null)
            {
                throw new InvalidOperationException(
                    $"Addressables package '{Name}' owns an unconsumed staged catalog set. Activate or dispose it before staging another version.");
            }

            EnterMaintenanceMutation(nameof(StageManifestAsync));
            try
            {
                AsyncOperationHandle<List<string>> checkOperation = default;
                List<string> catalogs;
                try
                {
                    checkOperation = Addressables.CheckForCatalogUpdates(autoReleaseHandle: false);
                    await checkOperation.ToUniTask();
                    cancellationToken.ThrowIfCancellationRequested();
                    if (checkOperation.Status != AsyncOperationStatus.Succeeded)
                    {
                        Exception operationException = checkOperation.OperationException;
                        if (operationException != null)
                        {
                            Log.Error(operationException, "[AddressablesAssetPackage] Catalog staging check failed.");
                        }

                        throw new InvalidOperationException(
                            $"Addressables package '{Name}' failed to stage catalog updates.");
                    }

                    List<string> result = checkOperation.Result;
                    int count = result == null ? 0 : result.Count;
                    if (count > MAX_STAGED_CATALOG_COUNT)
                    {
                        throw new InvalidOperationException(
                            $"Addressables package '{Name}' reported {count} catalogs for staging; the maximum is {MAX_STAGED_CATALOG_COUNT}.");
                    }

                    catalogs = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        string catalog = result[i];
                        if (string.IsNullOrWhiteSpace(catalog) || catalog.Length > MAX_CATALOG_LOCATION_LENGTH)
                        {
                            throw new InvalidOperationException(
                                "Addressables returned an invalid catalog identifier while staging updates.");
                        }

                        catalogs.Add(catalog);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (InvalidOperationException)
                {
                    throw;
                }
                catch (Exception ex) when (AssetRuntimeGuard.IsRecoverableException(ex))
                {
                    Log.Error(ex, "[AddressablesAssetPackage] Catalog staging check failed.");
                    throw new InvalidOperationException(
                        $"Addressables package '{Name}' failed to stage catalog updates.", ex);
                }
                finally
                {
                    if (checkOperation.IsValid())
                    {
                        Addressables.Release(checkOperation);
                    }
                }

                var stage = new AddressablesStagedManifest(this, packageVersion, catalogs);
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
            ValidateMaintenanceTimeout(timeoutSeconds);
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }

            if (stage is not AddressablesStagedManifest owned || !ReferenceEquals(owned.Owner, this))
            {
                throw new ArgumentException("The staged catalog set does not belong to this Addressables package.", nameof(stage));
            }

            if (owned.IsDisposed || !ReferenceEquals(_stagedManifest, owned))
            {
                throw new InvalidOperationException("The staged catalog set has already been consumed or disposed.");
            }

            EnterMaintenanceMutation(nameof(ActivateManifestAsync), allowStagedManifest: true);
            _stagedManifest = null;
            try
            {
                List<string> catalogs = owned.Catalogs;
                if (catalogs.Count == 0)
                {
                    return true;
                }

                AsyncOperationHandle<List<IResourceLocator>> updateOperation = default;
                bool updateAttempted = false;
                try
                {
                    updateAttempted = true;
                    updateOperation = Addressables.UpdateCatalogs(catalogs, autoReleaseHandle: false);
                    // Addressables catalog activation cannot be rolled back; finish deterministically and
                    // invalidate cached wrapper keys whenever an activation was attempted.
                    await updateOperation.ToUniTask();
                    return updateOperation.Status == AsyncOperationStatus.Succeeded;
                }
                catch (Exception ex) when (AssetRuntimeGuard.IsRecoverableException(ex))
                {
                    Log.Error(ex, "[AddressablesAssetPackage] Staged catalog activation failed.");
                    return false;
                }
                finally
                {
                    try
                    {
                        if (updateOperation.IsValid())
                        {
                            Addressables.Release(updateOperation);
                        }
                    }
                    finally
                    {
                        if (updateAttempted)
                        {
                            _cacheService.AdvanceGeneration();
                        }
                    }
                }
            }
            finally
            {
                ExitMaintenanceMutation();
                owned.DisposeInternal();
            }
        }

        private void DisposeStagedManifest()
        {
            AddressablesStagedManifest stage = _stagedManifest;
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

        private sealed class AddressablesStagedManifest : IAssetManifestStage
        {
            private readonly AddressablesAssetPackage _owner;
            private readonly string _packageVersion;
            private List<string> _catalogs;
            private bool _disposed;

            internal AddressablesStagedManifest(
                AddressablesAssetPackage owner,
                string packageVersion,
                List<string> catalogs)
            {
                _owner = owner;
                _packageVersion = packageVersion;
                _catalogs = catalogs;
            }

            internal AddressablesAssetPackage Owner => _owner;

            internal List<string> Catalogs => _catalogs;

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

            public bool IsUpToDate => _catalogs != null && _catalogs.Count == 0;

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
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _catalogs = null;
            }
        }
    }
}
