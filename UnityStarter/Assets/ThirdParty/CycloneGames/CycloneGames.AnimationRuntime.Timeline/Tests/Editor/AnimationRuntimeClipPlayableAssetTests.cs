using NUnit.Framework;
using UnityEngine;
using UnityEngine.Timeline;

namespace CycloneGames.AnimationRuntime.Timeline.Tests
{
    public sealed class AnimationRuntimeClipPlayableAssetTests
    {
        [Test]
        public void ClipAssetExposesTimelineBlendTimeAndSpeedCaps()
        {
            AnimationRuntimeClipPlayableAsset asset =
                ScriptableObject.CreateInstance<AnimationRuntimeClipPlayableAsset>();
            try
            {
                ClipCaps caps = asset.clipCaps;
                Assert.AreNotEqual(0, caps & ClipCaps.Blending);
                Assert.AreNotEqual(0, caps & ClipCaps.ClipIn);
                Assert.AreNotEqual(0, caps & ClipCaps.SpeedMultiplier);
                Assert.AreNotEqual(0, caps & ClipCaps.Looping);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TrackCreatesRuntimeDataClips()
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            TimelineAsset runtimeTimeline = timeline;
            AnimationRuntimeTrack track = null;
            try
            {
                track = runtimeTimeline.CreateTrack<AnimationRuntimeTrack>(null, "Runtime");
                TimelineClip clip = track.CreateDefaultClip();
                Assert.IsNotNull(clip);
            }
            finally
            {
                if (track != null)
                {
                    runtimeTimeline.DeleteTrack(track);
                }

                Object.DestroyImmediate(timeline);
            }
        }
    }
}
