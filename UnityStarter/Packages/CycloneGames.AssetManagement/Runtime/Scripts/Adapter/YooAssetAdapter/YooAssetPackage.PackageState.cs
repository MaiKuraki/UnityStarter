#if CYCLONEGAMES_HAS_YOOASSET
using System;
using System.Threading;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class YooAssetPackage
        : IAssetPackageState,
          IAssetManifestBootstrap
    {
        public bool IsInitialized =>
            _initialized
            && Volatile.Read(ref _destroyed) == 0
            && Volatile.Read(ref _providerDestroyed) == 0
            && !_destroying;

        public string ActiveManifestVersion
        {
            get
            {
                if (!IsInitialized)
                {
                    return string.Empty;
                }

                try
                {
                    return _rawPackage.GetPackageVersion() ?? string.Empty;
                }
                catch (Exception exception)
                    when (AssetRuntimeGuard.IsRecoverableException(exception))
                {
                    return string.Empty;
                }
            }
        }

        UniTask<string> IAssetManifestBootstrap.RequestManifestVersionAsync(
            CancellationToken cancellationToken)
        {
            return RequestPackageVersionAsync(cancellationToken);
        }

        UniTask<bool> IAssetManifestBootstrap.ActivateManifestVersionAsync(
            string packageVersion,
            int timeoutSeconds,
            CancellationToken cancellationToken)
        {
            return UpdatePackageManifestAsync(
                packageVersion,
                timeoutSeconds,
                cancellationToken);
        }
    }
}
#endif
