using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// One clip request handed to the runtime.
    ///
    /// <see cref="TimeMode"/> selects the effective clock. <see cref="AnimationPlaybackTimeMode.Inherit"/> uses the
    /// graph policy; otherwise the request overrides it for the lifetime of the slot. External playbacks read
    /// <see cref="LocalTime"/> directly. TickDriven playbacks use <see cref="LocalTime"/> as their initial offset,
    /// then advance by commit time, <see cref="Speed"/> and <see cref="Loop"/>. Produced by a timeline adapter
    /// (Choreography) or by gameplay code.
    /// </summary>
    public readonly struct AnimationClipRequest
    {
        public readonly int InstanceId;
        public readonly int PlaybackChannel;

        /// <summary>
        /// Provider sub-channel. Playbacks with the same instance/playback channel/layer but different clip channels
        /// coexist, which is what a cross-fade needs. Clamped to a byte.
        /// </summary>
        public readonly int ClipChannel;

        public readonly int Layer;
        public readonly AnimationClip Clip;
        public readonly double LocalTime;
        public readonly float Weight;

        /// <summary>Playback rate used by <see cref="AnimationPlaybackTimeMode.TickDriven"/>. Ignored in external mode.</summary>
        public readonly float Speed;

        /// <summary>Wrap behaviour used by <see cref="AnimationPlaybackTimeMode.TickDriven"/> and event-window decoding.</summary>
        public readonly AnimationLoopMode Loop;

        /// <summary>Per-playback clock override. The default inherits the graph-level policy.</summary>
        public readonly AnimationPlaybackTimeMode TimeMode;

        public readonly bool HoldLastFrame;

        /// <summary>Optional per-playback root-motion contribution; the layer policy is the default.</summary>
        public readonly AnimationRootMotionPolicy RootMotionPolicy;

        /// <summary>Normalized source window sampled by this playback. The default is the full clip.</summary>
        public readonly AnimationClipRange Range;

        public AnimationClipRequest(
            int instanceId,
            int playbackChannel,
            int layer,
            AnimationClip clip,
            double localTime,
            float weight,
            bool holdLastFrame = false,
            int clipChannel = 0,
            float speed = 1f,
            AnimationLoopMode loop = AnimationLoopMode.Clamp,
            AnimationRootMotionPolicy rootMotionPolicy = default,
            AnimationPlaybackTimeMode timeMode = AnimationPlaybackTimeMode.Inherit,
            AnimationClipRange range = default)
        {
            InstanceId = instanceId;
            PlaybackChannel = playbackChannel;
            ClipChannel = clipChannel < 0 ? 0 : (clipChannel > byte.MaxValue ? byte.MaxValue : clipChannel);
            Layer = layer;
            Clip = clip;
            LocalTime = double.IsNaN(localTime) || double.IsInfinity(localTime) || localTime < 0d ? 0d : localTime;
            Weight = AnimationWeightMath.SanitizeWeight01(weight);
            Speed = float.IsNaN(speed) || float.IsInfinity(speed) ? 1f : speed;
            Loop = loop == AnimationLoopMode.Loop || loop == AnimationLoopMode.PingPong ? loop : AnimationLoopMode.Clamp;
            TimeMode = timeMode == AnimationPlaybackTimeMode.External
                || timeMode == AnimationPlaybackTimeMode.TickDriven
                ? timeMode
                : AnimationPlaybackTimeMode.Inherit;
            HoldLastFrame = holdLastFrame;
            RootMotionPolicy = rootMotionPolicy;
            Range = range;
        }

        public AnimationPlaybackKey Key => new AnimationPlaybackKey(InstanceId, PlaybackChannel, Layer, ClipChannel);
    }
}
