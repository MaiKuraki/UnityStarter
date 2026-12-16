namespace CycloneGames.AssetManagement.Runtime
{
    /// <summary>
    /// Optional provider capability exposing package initialization and active manifest state.
    /// Providers without versioned manifests return an empty active version.
    /// </summary>
    public interface IAssetPackageState
    {
        bool IsInitialized { get; }

        string ActiveManifestVersion { get; }
    }
}
