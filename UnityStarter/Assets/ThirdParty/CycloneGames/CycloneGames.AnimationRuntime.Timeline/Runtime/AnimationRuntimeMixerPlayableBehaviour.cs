using CycloneGames.AnimationRuntime.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CycloneGames.AnimationRuntime.Timeline
{
    /// <summary>
    /// Drives one caller-owned AnimationRuntime tree from Timeline sequence time. Timeline evaluates this script
    /// driver while the tree root feeds the track's single AnimationPlayableOutput.
    /// </summary>
    public sealed class AnimationRuntimeMixerPlayableBehaviour : PlayableBehaviour
    {
        private struct ClipState
        {
            public TimelineClip TimelineClip;
            public AnimationRuntimeClipPlayableAsset Asset;
            public int Layer;
            public bool Active;
        }

        private AnimationRuntimeTrack _track;
        private AnimationRuntimeTree _tree;
        private Animator _animator;
        private ClipState[] _clips;
        private int _layerCount;
        private long _stepIndex;
        private double _lastTimelineTime;
        private bool _hasTimelineTime;
        private bool _clearCacheAfterCommit;
        private bool _outputConflict;
        private bool _animationOutputCreated;
        private bool _runtimeStopped;
        private int _scheduledClipCount;
        private long _beginRejectedCount;
        private long _capacityRejectedCount;
        private long _invalidLayerCount;
        private long _missingClipCount;
        private long _staleLifecycleCount;
        private long _nativeCacheClearCount;
        private long _clearedPlayableCount;

        internal void Initialize(
            AnimationRuntimeTrack track,
            AnimationRuntimeTree tree,
            TimelineClip[] clips,
            int layerCount,
            Animator animator,
            bool outputConflict)
        {
            _track = track;
            _tree = tree;
            _animator = animator;
            _layerCount = layerCount;
            _outputConflict = outputConflict;
            _scheduledClipCount = clips.Length;
            _clips = new ClipState[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                TimelineClip clip = clips[i];
                _clips[i] = new ClipState
                {
                    TimelineClip = clip,
                    Asset = clip != null ? clip.asset as AnimationRuntimeClipPlayableAsset : null
                };
            }
        }

        public override void OnGraphStart(Playable playable)
        {
            if (_tree == null || _animator == null || _outputConflict)
            {
                return;
            }

            _runtimeStopped = false;
            if (_animationOutputCreated)
            {
                return;
            }

            PlayableGraph graph = playable.GetGraph();
            if (!graph.IsValid())
            {
                return;
            }

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(
                graph,
                _track.name + " Animation",
                _animator);
            output.SetSourcePlayable(_tree.RootPlayable);
            _animationOutputCreated = true;
        }

        internal void InitializeConflict(AnimationRuntimeTrack track, int scheduledClipCount)
        {
            _track = track;
            _scheduledClipCount = scheduledClipCount;
            _outputConflict = true;
            _clips = new ClipState[scheduledClipCount];
        }

        public override void OnGraphStop(Playable playable)
        {
            StopRuntimeState();
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (_tree == null || !_tree.IsInitialized || _runtimeStopped)
            {
                if (_outputConflict)
                {
                    PublishConflictStats(playable.GetTime());
                }
                return;
            }

            double timelineTime = playable.GetTime();
            bool backward = _hasTimelineTime && timelineTime < _lastTimelineTime;

            for (int i = 0; i < _clips.Length; i++)
            {
                ref ClipState state = ref _clips[i];
                if (state.Asset == null)
                {
                    EndIfActive(ref state, i);
                    continue;
                }

                state.Layer = state.Asset.Layer;
                if (state.Layer < 0 || state.Layer >= _layerCount)
                {
                    _invalidLayerCount++;
                    EndIfActive(ref state, i);
                    continue;
                }

                AnimationClip clip = state.Asset.Clip;
                if (clip == null)
                {
                    _missingClipCount++;
                    EndIfActive(ref state, i);
                    continue;
                }

                double weight = ResolveWeight(state.TimelineClip, state.Asset, timelineTime);
                bool shouldPlay = weight > 0d
                    && timelineTime >= state.TimelineClip.start
                    && timelineTime < state.TimelineClip.end;
                if (!shouldPlay)
                {
                    EndIfActive(ref state, i);
                    continue;
                }

                double localTime = ResolveLocalTime(state.TimelineClip, state.Asset, clip, timelineTime);
                var request = new AnimationClipRequest(
                    _track.GetInstanceID(),
                    state.Asset.PlaybackChannel,
                    state.Layer,
                    clip,
                    localTime,
                    (float)weight,
                    clipChannel: i);
                if (!state.Active)
                {
                    AnimationPlaybackResult result = _tree.BeginPlayback(request);
                    if (result.Succeeded)
                    {
                        state.Active = true;
                    }
                    else
                    {
                        _beginRejectedCount++;
                        if (result.Status == AnimationOperationStatus.CapacityExceeded)
                        {
                            _capacityRejectedCount++;
                        }
                    }
                }
                else if (_tree.UpdatePlayback(request) == AnimationOperationStatus.StaleHandle)
                {
                    _staleLifecycleCount++;
                    state.Active = false;
                }
            }

            _tree.Commit(new AnimationTick(
                timelineTime,
                timelineTime,
                _stepIndex++,
                AnimationTimeSource.External,
                backward,
                suppressEvents: true));

            if (_clearCacheAfterCommit)
            {
                int cleared = _tree.ClearCachedPlayables();
                _clearedPlayableCount += cleared;
                _nativeCacheClearCount++;
                _clearCacheAfterCommit = false;
            }

            _lastTimelineTime = timelineTime;
            _hasTimelineTime = true;
            PublishStats(timelineTime);
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_tree == null)
            {
                return;
            }

            StopRuntimeState();
            PublishStats(_lastTimelineTime);
            _tree.Dispose();
            _tree = null;
            _track = null;
            _animator = null;
            _clips = null;
        }

        private void StopRuntimeState()
        {
            if (_tree == null || _runtimeStopped)
            {
                return;
            }

            _runtimeStopped = true;
            _clearCacheAfterCommit = false;
            _tree.StopAll();
            int cleared = _tree.ClearCachedPlayables();
            _clearedPlayableCount += cleared;
            _nativeCacheClearCount++;
            PublishStats(_lastTimelineTime);
        }

        private void EndIfActive(ref ClipState state, int clipIndex)
        {
            if (!state.Active)
            {
                return;
            }

            AnimationOperationStatus status = _tree.EndPlayback(new AnimationPlaybackKey(
                _track.GetInstanceID(),
                state.Asset.PlaybackChannel,
                state.Layer,
                clipIndex));
            if (status == AnimationOperationStatus.StaleHandle)
            {
                _staleLifecycleCount++;
            }
            else if (status.Succeeded())
            {
                _clearCacheAfterCommit = true;
            }

            state.Active = false;
        }

        private static double ResolveWeight(
            TimelineClip clip,
            AnimationRuntimeClipPlayableAsset asset,
            double timelineTime)
        {
            double weight = asset.Weight * clip.EvaluateMixIn(timelineTime) * clip.EvaluateMixOut(timelineTime);
            if (double.IsNaN(weight) || double.IsInfinity(weight) || weight <= 0d)
            {
                return 0d;
            }

            return weight > 1d ? 1d : weight;
        }

        private static double ResolveLocalTime(
            TimelineClip timelineClip,
            AnimationRuntimeClipPlayableAsset asset,
            AnimationClip clip,
            double timelineTime)
        {
            double localTime = (timelineTime - timelineClip.start) * timelineClip.timeScale + timelineClip.clipIn;
            double length = clip.length;
            if (length <= 0d || double.IsNaN(localTime) || double.IsInfinity(localTime))
            {
                return 0d;
            }

            if (asset.Loop)
            {
                localTime %= length;
                if (localTime < 0d)
                {
                    localTime += length;
                }
                return localTime;
            }

            return localTime < 0d ? 0d : (localTime > length ? length : localTime);
        }

        private void PublishStats(double timelineTime)
        {
            if (_track == null || _tree == null)
            {
                return;
            }

            AnimationRuntimeStats runtime = _tree.GetStats();
            _track.PublishStats(new AnimationRuntimeTimelineStats(
                _clips != null ? _clips.Length : 0,
                runtime.ActivePlaybacks,
                runtime.PeakPlaybacks,
                runtime.PlayableCount,
                runtime.Commits,
                runtime.Evaluations,
                runtime.NativeWrites,
                _beginRejectedCount,
                _capacityRejectedCount,
                _invalidLayerCount,
                _missingClipCount,
                _staleLifecycleCount,
                0L,
                _nativeCacheClearCount,
                _clearedPlayableCount,
                timelineTime));
        }

        private void PublishConflictStats(double timelineTime)
        {
            if (_track == null)
            {
                return;
            }

            _track.PublishStats(new AnimationRuntimeTimelineStats(
                _scheduledClipCount,
                0,
                0,
                0,
                0L,
                0L,
                0L,
                0L,
                0L,
                0L,
                0L,
                0L,
                1L,
                0L,
                0L,
                timelineTime));
        }
    }
}
