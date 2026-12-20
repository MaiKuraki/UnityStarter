namespace CycloneGames.AssetManagement.Runtime
{
    internal sealed partial class ResourcesAssetPackage : IAssetPackageState
    {
        public bool IsInitialized =>
            _initialized && !_destroyed && !_destroying;

        public string ActiveManifestVersion => string.Empty;
    }
}
