namespace CycloneGames.AnimationRuntime.Timeline
{
    /// <summary>Compact diagnostics for one Timeline-owned AnimationRuntime subtree.</summary>
    public readonly struct AnimationRuntimeTimelineStats
    {
        public readonly int ScheduledClipCount;
        public readonly int ActivePlaybacks;
        public readonly int PeakPlaybacks;
        public readonly int PlayableCount;
        public readonly long Commits;
        public readonly long Evaluations;
        public readonly long NativeWrites;
        public readonly long BeginRejectedCount;
        public readonly long CapacityRejectedCount;
        public readonly long InvalidLayerCount;
        public readonly long MissingClipCount;
        public readonly long StaleLifecycleCount;
        public readonly long OutputConflictCount;
        public readonly long NativeCacheClearCount;
        public readonly long ClearedPlayableCount;
        public readonly double LastTimelineTime;

        internal AnimationRuntimeTimelineStats(
            int scheduledClipCount,
            int activePlaybacks,
            int peakPlaybacks,
            int playableCount,
            long commits,
            long evaluations,
            long nativeWrites,
            long beginRejectedCount,
            long capacityRejectedCount,
            long invalidLayerCount,
            long missingClipCount,
            long staleLifecycleCount,
            long outputConflictCount,
            long nativeCacheClearCount,
            long clearedPlayableCount,
            double lastTimelineTime)
        {
            ScheduledClipCount = scheduledClipCount;
            ActivePlaybacks = activePlaybacks;
            PeakPlaybacks = peakPlaybacks;
            PlayableCount = playableCount;
            Commits = commits;
            Evaluations = evaluations;
            NativeWrites = nativeWrites;
            BeginRejectedCount = beginRejectedCount;
            CapacityRejectedCount = capacityRejectedCount;
            InvalidLayerCount = invalidLayerCount;
            MissingClipCount = missingClipCount;
            StaleLifecycleCount = staleLifecycleCount;
            OutputConflictCount = outputConflictCount;
            NativeCacheClearCount = nativeCacheClearCount;
            ClearedPlayableCount = clearedPlayableCount;
            LastTimelineTime = lastTimelineTime;
        }
    }
}
