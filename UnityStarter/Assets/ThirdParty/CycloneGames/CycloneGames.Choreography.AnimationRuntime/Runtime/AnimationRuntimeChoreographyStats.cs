namespace CycloneGames.Choreography.AnimationRuntime
{
    /// <summary>Diagnostics snapshot for one Choreography-to-AnimationRuntime adapter.</summary>
    public readonly struct AnimationRuntimeChoreographyStats
    {
        public readonly int ActivePlaybacks;
        public readonly int PeakPlaybacks;
        public readonly int PlayableCount;
        public readonly int RegisteredClipChannels;
        public readonly int MappedChannelCount;
        public readonly long Commits;
        public readonly long Evaluations;
        public readonly long NativeWrites;
        public readonly long BeginRejectedCount;
        public readonly long CapacityRejectedCount;
        public readonly long MissingClipCount;
        public readonly long UnsupportedClipCount;
        public readonly long InvalidChannelCount;
        public readonly long ClipChannelCapacityRejectedCount;
        public readonly long StaleUpdateCount;
        public readonly long StaleEndCount;
        public readonly long NativeCacheClearCount;
        public readonly long ClearedPlayableCount;

        internal AnimationRuntimeChoreographyStats(
            int activePlaybacks,
            int peakPlaybacks,
            int playableCount,
            int registeredClipChannels,
            int mappedChannelCount,
            long commits,
            long evaluations,
            long nativeWrites,
            long beginRejectedCount,
            long capacityRejectedCount,
            long missingClipCount,
            long unsupportedClipCount,
            long invalidChannelCount,
            long clipChannelCapacityRejectedCount,
            long staleUpdateCount,
            long staleEndCount,
            long nativeCacheClearCount,
            long clearedPlayableCount)
        {
            ActivePlaybacks = activePlaybacks;
            PeakPlaybacks = peakPlaybacks;
            PlayableCount = playableCount;
            RegisteredClipChannels = registeredClipChannels;
            MappedChannelCount = mappedChannelCount;
            Commits = commits;
            Evaluations = evaluations;
            NativeWrites = nativeWrites;
            BeginRejectedCount = beginRejectedCount;
            CapacityRejectedCount = capacityRejectedCount;
            MissingClipCount = missingClipCount;
            UnsupportedClipCount = unsupportedClipCount;
            InvalidChannelCount = invalidChannelCount;
            ClipChannelCapacityRejectedCount = clipChannelCapacityRejectedCount;
            StaleUpdateCount = staleUpdateCount;
            StaleEndCount = staleEndCount;
            NativeCacheClearCount = nativeCacheClearCount;
            ClearedPlayableCount = clearedPlayableCount;
        }
    }
}
