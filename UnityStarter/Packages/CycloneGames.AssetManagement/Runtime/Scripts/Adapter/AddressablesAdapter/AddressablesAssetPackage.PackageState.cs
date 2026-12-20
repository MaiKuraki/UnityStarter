using System.Threading;

namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class AddressablesAssetPackage : IAssetPackageState
    {
        public bool IsInitialized =>
            _initialized
            && Volatile.Read(ref _destroyed) == 0
            && !_destroying;

        public string ActiveManifestVersion => string.Empty;
    }
}
