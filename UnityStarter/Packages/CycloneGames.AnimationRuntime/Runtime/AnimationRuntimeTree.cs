using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// Fixed-topology runtime subtree embedded in a caller-owned PlayableGraph.
    /// The host owns graph evaluation and the final AnimationPlayableOutput.
    /// </summary>
    public sealed class AnimationRuntimeTree : IDisposable
    {
        private readonly AnimationRuntimeGraph _runtime;

        public AnimationRuntimeTree(
            PlayableGraph graph,
            IReadOnlyList<AnimationLayerDescriptor> layers,
            IAnimationDiagnostics diagnostics = null,
            AnimationTimePolicy timePolicy = AnimationTimePolicy.External,
            bool dispatchClipEvents = true,
            Animator animator = null)
        {
            _runtime = new AnimationRuntimeGraph(
                graph,
                animator,
                layers,
                diagnostics,
                timePolicy,
                dispatchClipEvents);
        }

        public bool IsInitialized => _runtime.IsInitialized;
        public int LayerCount => _runtime.LayerCount;
        public int GraphId => _runtime.GraphId;
        public int PlayableCount => _runtime.PlayableCount;
        public long DroppedClipEvents => _runtime.DroppedClipEvents;
        public AnimationTimePolicy TimePolicy => _runtime.TimePolicy;

        /// <summary>Merged root-motion filter for the caller-owned output to consume.</summary>
        public AnimationRootMotionFilter RootMotionFilter => _runtime.RootMotionFilter;
        public PlayableGraph HostGraph => _runtime.PlayableGraph;
        public AnimationLayerMixerPlayable RootPlayable => _runtime.RootPlayable;
        public bool DispatchClipEvents
        {
            get => _runtime.DispatchClipEvents;
            set => _runtime.DispatchClipEvents = value;
        }

        public event Action<AnimationPlaybackHandle, AnimationTransitionReason> TransitionCompleted
        {
            add => _runtime.TransitionCompleted += value;
            remove => _runtime.TransitionCompleted -= value;
        }

        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
        {
            return _runtime.BeginPlayback(request);
        }

        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request, in AnimationFade fade)
        {
            return _runtime.BeginPlayback(request, fade);
        }

        public AnimationPlaybackResult BeginPlayback(
            int instanceId,
            int playbackChannel,
            int layer,
            in AnimationClipTransition transition,
            double localTime = 0d,
            float weight = 1f,
            int clipChannel = 0)
        {
            return _runtime.BeginPlayback(
                instanceId,
                playbackChannel,
                layer,
                transition,
                localTime,
                weight,
                clipChannel);
        }

        public AnimationOperationStatus UpdatePlayback(in AnimationClipRequest request)
        {
            return _runtime.UpdatePlayback(request);
        }

        public AnimationOperationStatus SeekPlayback(in AnimationPlaybackKey key, double localTime)
        {
            return _runtime.SeekPlayback(key, localTime);
        }

        public AnimationOperationStatus FadePlayback(in AnimationPlaybackKey key, in AnimationFade fade)
        {
            return _runtime.FadePlayback(key, fade);
        }

        public bool SetExitTime(in AnimationPlaybackKey key, in AnimationExitTime exit)
        {
            return _runtime.SetExitTime(key, exit);
        }

        public void ClearExitTime(in AnimationPlaybackKey key)
        {
            _runtime.ClearExitTime(key);
        }

        public AnimationOperationStatus EndPlayback(in AnimationPlaybackKey key)
        {
            return _runtime.EndPlayback(key);
        }

        public AnimationOperationStatus EndPlayback(in AnimationPlaybackKey key, in AnimationFade fade)
        {
            return _runtime.EndPlayback(key, fade);
        }

        public void StopAll()
        {
            _runtime.StopAll();
        }

        /// <summary>Applies runtime state; the host graph evaluates after this call.</summary>
        public void Commit(in AnimationTick tick)
        {
            _runtime.Commit(tick, false);
        }

        public void SetClipEventSink(IAnimationClipEventSink sink)
        {
            _runtime.SetClipEventSink(sink);
        }

        public bool PrewarmClipEvents(AnimationClip clip)
        {
            return _runtime.PrewarmClipEvents(clip);
        }

        public int PrewarmPlayables(AnimationClip clip, int layerIndex, int count = 1)
        {
            return _runtime.PrewarmPlayables(clip, layerIndex, count);
        }

        /// <summary>Destroys inactive cached clip Playables without touching active playback nodes.</summary>
        public int ClearCachedPlayables()
        {
            return _runtime.ClearCachedPlayables();
        }

        public void EnsureClipEventCapacity(int capacity)
        {
            _runtime.EnsureClipEventCapacity(capacity);
        }

        public bool TrimEventBuffers()
        {
            return _runtime.TrimEventBuffers();
        }

        public void SetLayerWeight(int layerIndex, float weight)
        {
            _runtime.SetLayerWeight(layerIndex, weight);
        }

        public void SetLayerWeight(int layerIndex, float weight, in AnimationFade fade)
        {
            _runtime.SetLayerWeight(layerIndex, weight, fade);
        }

        public bool SetLayerSourceWeight(int layerIndex, float weight)
        {
            return _runtime.SetLayerSourceWeight(layerIndex, weight);
        }

        public AnimationOperationStatus SetLayerSource(int layerIndex, Playable source, float weight = 1f)
        {
            return _runtime.SetLayerSource(layerIndex, source, weight);
        }

        public void ClearLayerSource(int layerIndex)
        {
            _runtime.ClearLayerSource(layerIndex);
        }

        public AnimationScriptPlayable CreateJobPlayable<TJob>(in TJob job, int inputCount = 1)
            where TJob : struct, IAnimationJob
        {
            return _runtime.CreateJobPlayable(job, inputCount);
        }

        public void ResetToTick(in AnimationTick tick)
        {
            _runtime.ResetToTick(tick);
        }

        public ulong ComputePoseHash()
        {
            return _runtime.ComputePoseHash();
        }

        public AnimationRuntimeStats GetStats()
        {
            return _runtime.GetStats();
        }

        public int CopyPlaybackSnapshots(int layerIndex, AnimationPlaybackSnapshot[] buffer)
        {
            return _runtime.CopyPlaybackSnapshots(layerIndex, buffer);
        }

        public int GetLayerActivePlaybacks(int layerIndex)
        {
            return _runtime.GetLayerActivePlaybacks(layerIndex);
        }

        public int GetLayerCapacity(int layerIndex)
        {
            return _runtime.GetLayerCapacity(layerIndex);
        }

        public bool IsPlaybackAlive(in AnimationPlaybackHandle handle)
        {
            return _runtime.IsPlaybackAlive(handle);
        }

        public bool IsLayerExternallySourced(int layerIndex)
        {
            return _runtime.IsLayerExternallySourced(layerIndex);
        }

        public void Dispose()
        {
            _runtime.Dispose();
        }
    }
}
