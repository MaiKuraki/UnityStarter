namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>Lifecycle domain that owns a set of animation clip leases.</summary>
    public enum AnimationClipAssetScopeKind : byte
    {
        /// <summary>Shared role or configuration content that outlives individual actors.</summary>
        Profile = 0,

        /// <summary>Content owned by one world or network session.</summary>
        WorldSession = 1,

        /// <summary>Content owned by one live actor or pawn.</summary>
        Actor = 2
    }
}
