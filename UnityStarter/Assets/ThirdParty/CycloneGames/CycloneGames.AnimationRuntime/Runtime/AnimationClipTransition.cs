using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// Reusable one-clip playback intent. The transition owns no resource or native state; callers may convert it
    /// into a request or hand it to a playback facade without allocating.
    /// </summary>
    public readonly struct AnimationClipTransition
    {
        public readonly AnimationClip Clip;
        public readonly AnimationFade Fade;
        public readonly AnimationClipRange Range;
        public readonly float Speed;
        public readonly AnimationLoopMode Loop;
        public readonly AnimationRootMotionPolicy RootMotionPolicy;
        public readonly AnimationPlaybackTimeMode TimeMode;
        public readonly bool HoldLastFrame;
        public readonly bool HasFade;

        public AnimationClipTransition(
            AnimationClip clip,
            AnimationClipRange range = default,
            float speed = 1f,
            AnimationLoopMode loop = AnimationLoopMode.Clamp,
            AnimationRootMotionPolicy rootMotionPolicy = default,
            AnimationPlaybackTimeMode timeMode = AnimationPlaybackTimeMode.Inherit,
            bool holdLastFrame = false)
        {
            Clip = clip;
            Fade = default;
            Range = range;
            Speed = speed;
            Loop = loop;
            RootMotionPolicy = rootMotionPolicy;
            TimeMode = timeMode;
            HoldLastFrame = holdLastFrame;
            HasFade = false;
        }

        public AnimationClipTransition(
            AnimationClip clip,
            AnimationFade fade,
            AnimationClipRange range = default,
            float speed = 1f,
            AnimationLoopMode loop = AnimationLoopMode.Clamp,
            AnimationRootMotionPolicy rootMotionPolicy = default,
            AnimationPlaybackTimeMode timeMode = AnimationPlaybackTimeMode.Inherit,
            bool holdLastFrame = false)
        {
            Clip = clip;
            Fade = fade;
            Range = range;
            Speed = speed;
            Loop = loop;
            RootMotionPolicy = rootMotionPolicy;
            TimeMode = timeMode;
            HoldLastFrame = holdLastFrame;
            HasFade = true;
        }

        public AnimationClipRequest CreateRequest(
            int instanceId,
            int playbackChannel,
            int layer,
            double localTime = 0d,
            float weight = 1f,
            int clipChannel = 0)
        {
            return new AnimationClipRequest(
                instanceId,
                playbackChannel,
                layer,
                Clip,
                localTime,
                weight,
                HoldLastFrame,
                clipChannel,
                Speed,
                Loop,
                RootMotionPolicy,
                TimeMode,
                Range);
        }
    }
}
