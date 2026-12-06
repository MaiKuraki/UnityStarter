using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>Read-only counters for telemetry and the inspector. Never allocates.</summary>
    public readonly struct AnimationRuntimeStats
    {
        public readonly int ActivePlaybacks;
        public readonly int PeakPlaybacks;
        public readonly int LayerCount;
        public readonly int PlayableCount;
        public readonly long DroppedPlaybacks;
        public readonly long RecreatedPlayables;
        public readonly long ReusedPlayables;
        public readonly long Commits;
        public readonly long Evaluations;
        public readonly long NativeWrites;

        /// <summary>Current retained capacity of the clip-event dispatch queue.</summary>
        public readonly int ClipEventQueueCapacity;

        /// <summary>Largest number of clip events queued during one commit for this graph instance.</summary>
        public readonly int ClipEventQueueHighWater;

        /// <summary>Number of successful explicit trim operations.</summary>
        public readonly long ClipEventBufferTrimCount;
        public readonly AnimationTimePolicy TimePolicy;

        /// <summary>Layers currently using the exact soft-mask job path. Native coarse/generated masks are excluded.</summary>
        public readonly int SoftMaskLayerCount;

        /// <summary>Exact capture/apply job count. Each exact layer contributes two.</summary>
        public readonly int SoftMaskJobCount;

        /// <summary>Zero and fractional bones present in compact exact binding arrays.</summary>
        public readonly int SoftMaskActiveBoneCount;

        /// <summary>Full-weight bones omitted from exact binding arrays across soft-mask layers.</summary>
        public readonly int SoftMaskOmittedFullWeightBoneCount;

        /// <summary>Bytes held by compact exact binding arrays, excluding graph-owned AvatarMask objects.</summary>
        public readonly long SoftMaskNativeBytes;

        public AnimationRuntimeStats(
            int activePlaybacks,
            int peakPlaybacks,
            int layerCount,
            int playableCount,
            long droppedPlaybacks,
            long recreatedPlayables,
            long reusedPlayables,
            long commits,
            long evaluations,
            long nativeWrites,
            int clipEventQueueCapacity,
            int clipEventQueueHighWater,
            long clipEventBufferTrimCount,
            AnimationTimePolicy timePolicy,
            int softMaskLayerCount,
            int softMaskJobCount,
            int softMaskActiveBoneCount,
            int softMaskOmittedFullWeightBoneCount,
            long softMaskNativeBytes)
        {
            ActivePlaybacks = activePlaybacks;
            PeakPlaybacks = peakPlaybacks;
            LayerCount = layerCount;
            PlayableCount = playableCount;
            DroppedPlaybacks = droppedPlaybacks;
            RecreatedPlayables = recreatedPlayables;
            ReusedPlayables = reusedPlayables;
            Commits = commits;
            Evaluations = evaluations;
            NativeWrites = nativeWrites;
            ClipEventQueueCapacity = clipEventQueueCapacity;
            ClipEventQueueHighWater = clipEventQueueHighWater;
            ClipEventBufferTrimCount = clipEventBufferTrimCount;
            TimePolicy = timePolicy;
            SoftMaskLayerCount = softMaskLayerCount;
            SoftMaskJobCount = softMaskJobCount;
            SoftMaskActiveBoneCount = softMaskActiveBoneCount;
            SoftMaskOmittedFullWeightBoneCount = softMaskOmittedFullWeightBoneCount;
            SoftMaskNativeBytes = softMaskNativeBytes;
        }
    }

    /// <summary>Zero-allocation snapshot of one playback, consumed by editor tooling only.</summary>
    public readonly struct AnimationPlaybackSnapshot
    {
        public readonly int InstanceId;
        public readonly int PlaybackChannel;
        public readonly int ClipChannel;
        public readonly double Time;
        public readonly float Weight;
        public readonly float Length;
        public readonly bool Connected;

        public AnimationPlaybackSnapshot(
            int instanceId,
            int playbackChannel,
            int clipChannel,
            double time,
            float weight,
            float length,
            bool connected)
        {
            InstanceId = instanceId;
            PlaybackChannel = playbackChannel;
            ClipChannel = clipChannel;
            Time = time;
            Weight = weight;
            Length = length;
            Connected = connected;
        }
    }
}
