namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>Compact point-in-time diagnostics for one animation clip asset scope.</summary>
    public readonly struct AnimationClipAssetScopeSnapshot
    {
        public readonly AnimationClipAssetScopeKind Kind;
        public readonly int LocalLeaseCount;
        public readonly int DistinctClipCount;
        public readonly int PendingClipCount;
        public readonly int ReadyClipCount;
        public readonly int FailedClipCount;
        public readonly int PeakLocalLeaseCount;
        public readonly int PeakDistinctClipCount;
        public readonly long RetainRequestCount;
        public readonly long BackendRequestCount;
        public readonly long ReusedLeaseCount;
        public readonly long RejectedRequestCount;
        public readonly long ReleasedBackendCount;
        public readonly long ReleaseFailureCount;
        public readonly bool IsClosing;
        public readonly bool IsDisposed;

        internal AnimationClipAssetScopeSnapshot(
            AnimationClipAssetScopeKind kind,
            int localLeaseCount,
            int distinctClipCount,
            int pendingClipCount,
            int readyClipCount,
            int failedClipCount,
            int peakLocalLeaseCount,
            int peakDistinctClipCount,
            long retainRequestCount,
            long backendRequestCount,
            long reusedLeaseCount,
            long rejectedRequestCount,
            long releasedBackendCount,
            long releaseFailureCount,
            bool isClosing,
            bool isDisposed)
        {
            Kind = kind;
            LocalLeaseCount = localLeaseCount;
            DistinctClipCount = distinctClipCount;
            PendingClipCount = pendingClipCount;
            ReadyClipCount = readyClipCount;
            FailedClipCount = failedClipCount;
            PeakLocalLeaseCount = peakLocalLeaseCount;
            PeakDistinctClipCount = peakDistinctClipCount;
            RetainRequestCount = retainRequestCount;
            BackendRequestCount = backendRequestCount;
            ReusedLeaseCount = reusedLeaseCount;
            RejectedRequestCount = rejectedRequestCount;
            ReleasedBackendCount = releasedBackendCount;
            ReleaseFailureCount = releaseFailureCount;
            IsClosing = isClosing;
            IsDisposed = isDisposed;
        }
    }
}
