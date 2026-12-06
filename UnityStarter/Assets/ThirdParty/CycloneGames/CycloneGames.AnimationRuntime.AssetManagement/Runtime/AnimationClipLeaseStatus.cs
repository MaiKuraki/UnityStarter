namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>Result of adding one local retain to an animation clip lease set.</summary>
    public enum AnimationClipLeaseStatus : byte
    {
        /// <summary>A backend request was created and one local lease now owns it.</summary>
        Acquired = 0,

        /// <summary>An existing backend request was reused by another local lease.</summary>
        Reused = 1,

        /// <summary>The asset reference has no runtime location.</summary>
        InvalidReference = 2,

        /// <summary>The scope has started closing or is already disposed.</summary>
        ScopeUnavailable = 3,

        /// <summary>The asset package returned no handle for the request.</summary>
        BackendRejected = 4
    }
}
