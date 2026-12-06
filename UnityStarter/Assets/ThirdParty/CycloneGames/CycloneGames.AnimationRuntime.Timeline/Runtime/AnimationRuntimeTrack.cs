using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CycloneGames.AnimationRuntime.Timeline
{
    /// <summary>
    /// Timeline track that binds an Animator and owns one fixed-topology AnimationRuntime subtree inside the
    /// PlayableDirector graph. Timeline creates the single AnimationPlayableOutput for this track.
    /// </summary>
    [Serializable]
    [TrackColor(0.35f, 0.75f, 1f)]
    [TrackBindingType(typeof(Animator))]
    [TrackClipType(typeof(AnimationRuntimeClipPlayableAsset))]
    public sealed class AnimationRuntimeTrack : TrackAsset
    {
        [Tooltip("Optional fixed layer profile. Empty uses one full-body layer.")]
        [SerializeField] private AnimationLayerProfile _profile;

        [Range(1, 8)]
        [SerializeField] private int _defaultLayerCapacity = AnimationRuntimeLimits.DefaultLayerCapacity;

        [NonSerialized] private AnimationRuntimeTimelineStats _lastStats;

        public AnimationRuntimeTimelineStats LastStats => _lastStats;

        public void SetProfile(AnimationLayerProfile profile)
        {
            _profile = profile;
        }

        public void SetDefaultLayerCapacity(int capacity)
        {
            _defaultLayerCapacity = capacity < AnimationRuntimeLimits.MinLayerCapacity
                ? AnimationRuntimeLimits.MinLayerCapacity
                : (capacity > AnimationRuntimeLimits.MaxLayerCapacity
                    ? AnimationRuntimeLimits.MaxLayerCapacity
                    : capacity);
        }

        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            ScriptPlayable<AnimationRuntimeMixerPlayableBehaviour> driver =
                ScriptPlayable<AnimationRuntimeMixerPlayableBehaviour>.Create(graph, 0);
            PlayableDirector director = go != null ? go.GetComponent<PlayableDirector>() : null;
            Animator animator = director != null ? director.GetGenericBinding(this) as Animator : null;
            TimelineClip[] clips = CopyClips();
            if (animator == null || HasAnimationOutputConflict(director, animator))
            {
                driver.GetBehaviour().InitializeConflict(this, clips.Length);
                return driver;
            }

            AnimationLayerDescriptor[] descriptors = _profile != null
                ? _profile.ToDescriptors()
                : new[]
                {
                    new AnimationLayerDescriptor(
                        null,
                        false,
                        1f,
                        _defaultLayerCapacity)
                };
            var tree = new AnimationRuntimeTree(
                graph,
                descriptors,
                timePolicy: AnimationTimePolicy.External,
                dispatchClipEvents: false);
            driver.GetBehaviour().Initialize(
                this,
                tree,
                clips,
                descriptors.Length,
                animator,
                outputConflict: false);
            return driver;
        }

        protected override void OnCreateClip(TimelineClip clip)
        {
            if (clip?.asset != null)
            {
                clip.displayName = clip.asset.name;
            }
        }

        internal void PublishStats(in AnimationRuntimeTimelineStats stats)
        {
            _lastStats = stats;
        }

        private TimelineClip[] CopyClips()
        {
            int count = 0;
            foreach (TimelineClip unused in GetClips())
            {
                count++;
            }

            var result = new TimelineClip[count];
            int index = 0;
            foreach (TimelineClip clip in GetClips())
            {
                result[index++] = clip;
            }

            return result;
        }

        private bool HasAnimationOutputConflict(PlayableDirector director, Animator animator)
        {
            TimelineAsset timeline = timelineAsset;
            if (timeline == null)
            {
                return false;
            }

            bool beforeThisTrack = true;
            foreach (TrackAsset candidate in timeline.GetOutputTracks())
            {
                if (ReferenceEquals(candidate, this))
                {
                    beforeThisTrack = false;
                    continue;
                }

                if (candidate == null)
                {
                    continue;
                }

                if (!ReferenceEquals(director.GetGenericBinding(candidate), animator))
                {
                    continue;
                }

                if (candidate is AnimationTrack)
                {
                    return true;
                }

                if (candidate is AnimationRuntimeTrack && beforeThisTrack)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnValidate()
        {
            SetDefaultLayerCapacity(_defaultLayerCapacity);
        }
    }
}
