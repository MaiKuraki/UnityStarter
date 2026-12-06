using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Choreography.Core;
using UnityEngine;

namespace CycloneGames.Choreography.AnimationRuntime
{
    /// <summary>
    /// Maps scheduler-resolved Choreography samples to one owned, fixed-topology AnimationRuntime graph.
    /// Samples only mutate runtime state; exactly one Commit occurs from <see cref="OnTickEnd"/>.
    /// </summary>
    public sealed class AnimationRuntimeChoreographyProvider :
        IAnimationProvider,
        IChoreographyTickEndProvider,
        IDisposable
    {
        private readonly AnimationRuntimeGraph _runtime;
        private readonly ChoreographyAnimationClipResolver _clips;
        private readonly int[] _channelToLayer;
        private readonly Dictionary<string, int> _clipChannels;
        private long _generatedStepIndex;
        private long _lastCommitStepIndex;
        private double _lastTimelineTime;
        private bool _hasTimelineTime;
        private bool _hasCommittedStep;
        private bool _clearCacheAfterCommit;
        private long _beginRejectedCount;
        private long _capacityRejectedCount;
        private long _missingClipCount;
        private long _unsupportedClipCount;
        private long _invalidChannelCount;
        private long _clipChannelCapacityRejectedCount;
        private long _staleUpdateCount;
        private long _staleEndCount;
        private long _nativeCacheClearCount;
        private long _clearedPlayableCount;
        private bool _disposed;

        public AnimationRuntimeChoreographyProvider(
            Animator animator,
            IUnityChoreographyResourceResolver resources,
            IReadOnlyList<AnimationLayerDescriptor> layers,
            IReadOnlyList<int> channelToLayer = null,
            IAnimationDiagnostics diagnostics = null,
            int initialClipChannelCapacity = 16)
        {
            if (layers == null || layers.Count == 0)
            {
                throw new ArgumentException("At least one layer descriptor is required.", nameof(layers));
            }

            _clips = new ChoreographyAnimationClipResolver(resources);
            _runtime = new AnimationRuntimeGraph(
                animator,
                layers,
                diagnostics,
                AnimationTimePolicy.External,
                dispatchClipEvents: false);

            if (channelToLayer != null && channelToLayer.Count > 0)
            {
                _channelToLayer = new int[channelToLayer.Count];
                for (int i = 0; i < channelToLayer.Count; i++)
                {
                    int layer = channelToLayer[i];
                    if (layer < 0 || layer >= layers.Count)
                    {
                        _runtime.Dispose();
                        throw new ArgumentOutOfRangeException(
                            nameof(channelToLayer),
                            "Every mapped layer must exist in the layer descriptor list.");
                    }

                    _channelToLayer[i] = layer;
                }
            }

            int clipChannelCapacity = initialClipChannelCapacity > 0
                ? Math.Min(initialClipChannelCapacity, byte.MaxValue + 1)
                : 16;
            _clipChannels = new Dictionary<string, int>(
                clipChannelCapacity,
                StringComparer.Ordinal);
        }

        public bool IsRuntimeInitialized => _runtime.IsInitialized;
        public int LayerCount => _runtime.LayerCount;
        public int GraphId => _runtime.GraphId;

        public void BeginClip(in ChoreographyPlaybackSample sample)
        {
            if (_disposed
                || !TryResolveTarget(in sample, out AnimationClip clip, out int layer)
                || !TryGetOrRegisterClipChannel(sample.Clip.Id, out int clipChannel))
            {
                return;
            }

            AnimationPlaybackResult result = _runtime.BeginPlayback(
                new AnimationClipRequest(
                    sample.InstanceId,
                    sample.PlaybackChannel,
                    layer,
                    clip,
                    sample.LocalTime,
                    sample.Weight,
                    clipChannel: clipChannel));
            if (!result.Succeeded)
            {
                _beginRejectedCount++;
                if (result.Status == AnimationOperationStatus.CapacityExceeded)
                {
                    _capacityRejectedCount++;
                }
            }
        }

        public void UpdateClip(in ChoreographyPlaybackSample sample)
        {
            if (_disposed
                || !TryResolveTarget(in sample, out AnimationClip clip, out int layer))
            {
                return;
            }

            if (!_clipChannels.TryGetValue(sample.Clip.Id, out int clipChannel))
            {
                _staleUpdateCount++;
                return;
            }

            AnimationOperationStatus status = _runtime.UpdatePlayback(
                new AnimationClipRequest(
                    sample.InstanceId,
                    sample.PlaybackChannel,
                    layer,
                    clip,
                    sample.LocalTime,
                    sample.Weight,
                    clipChannel: clipChannel));
            if (status == AnimationOperationStatus.StaleHandle)
            {
                _staleUpdateCount++;
            }
        }

        public void EndClip(in ChoreographyClipStop stop)
        {
            if (_disposed)
            {
                return;
            }

            int layer = ResolveLayer(stop.PlaybackChannel);
            if (layer < 0 || stop.ClipId == null || !_clipChannels.TryGetValue(stop.ClipId, out int clipChannel))
            {
                _staleEndCount++;
                return;
            }

            AnimationOperationStatus status = _runtime.EndPlayback(
                new AnimationPlaybackKey(
                    stop.InstanceId,
                    stop.PlaybackChannel,
                    layer,
                    clipChannel));
            if (status == AnimationOperationStatus.StaleHandle)
            {
                _staleEndCount++;
                return;
            }

            if (status.Succeeded())
            {
                _clearCacheAfterCommit = true;
            }
        }

        public void OnTickEnd(in ChoreographyTickEnd tickEnd)
        {
            if (_disposed)
            {
                return;
            }

            long stepIndex = tickEnd.TickIndex >= 0
                ? tickEnd.TickIndex
                : _generatedStepIndex++;
            if (_hasCommittedStep && stepIndex == _lastCommitStepIndex)
            {
                return;
            }

            bool backward = _hasTimelineTime && tickEnd.TimelineTime < _lastTimelineTime;
            _runtime.Commit(new AnimationTick(
                tickEnd.TimelineTime,
                tickEnd.TimelineTime,
                stepIndex,
                AnimationTimeSource.External,
                backward,
                suppressEvents: true));

            _lastTimelineTime = tickEnd.TimelineTime;
            _hasTimelineTime = true;
            _lastCommitStepIndex = stepIndex;
            _hasCommittedStep = true;

            if (_clearCacheAfterCommit)
            {
                int cleared = _runtime.ClearCachedPlayables();
                _clearedPlayableCount += cleared;
                _nativeCacheClearCount++;
                _clearCacheAfterCommit = false;
            }
        }

        public AnimationRuntimeChoreographyStats GetStats()
        {
            AnimationRuntimeStats runtime = _runtime.GetStats();
            return new AnimationRuntimeChoreographyStats(
                runtime.ActivePlaybacks,
                runtime.PeakPlaybacks,
                runtime.PlayableCount,
                _clipChannels.Count,
                _channelToLayer != null ? _channelToLayer.Length : _runtime.LayerCount,
                runtime.Commits,
                runtime.Evaluations,
                runtime.NativeWrites,
                _beginRejectedCount,
                _capacityRejectedCount,
                _missingClipCount,
                _unsupportedClipCount,
                _invalidChannelCount,
                _clipChannelCapacityRejectedCount,
                _staleUpdateCount,
                _staleEndCount,
                _nativeCacheClearCount,
                _clearedPlayableCount);
        }

        public int CopyPlaybackSnapshots(int layerIndex, AnimationPlaybackSnapshot[] buffer)
        {
            return _runtime.CopyPlaybackSnapshots(layerIndex, buffer);
        }

        public void StopAll()
        {
            if (_disposed)
            {
                return;
            }

            _runtime.StopAll();
            int cleared = _runtime.ClearCachedPlayables();
            if (cleared > 0)
            {
                _clearedPlayableCount += cleared;
                _nativeCacheClearCount++;
            }

            _clearCacheAfterCommit = false;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _runtime.Dispose();
            _clipChannels.Clear();
        }

        private bool TryResolveTarget(
            in ChoreographyPlaybackSample sample,
            out AnimationClip clip,
            out int layer)
        {
            clip = null;
            layer = ResolveLayer(sample.PlaybackChannel);
            if (layer < 0)
            {
                _invalidChannelCount++;
                return false;
            }

            if (sample.Clip == null)
            {
                _missingClipCount++;
                return false;
            }

            ChoreographyResourceReference reference = sample.Clip.Resource;
            ChoreographyResourceKind kind = reference.Kind;
            if (kind != ChoreographyResourceKind.Animation
                && kind != ChoreographyResourceKind.Generic)
            {
                _unsupportedClipCount++;
                return false;
            }

            if (!_clips.TryResolve(in reference, out clip))
            {
                _missingClipCount++;
                return false;
            }

            return true;
        }

        private int ResolveLayer(int channel)
        {
            if (channel < 0)
            {
                return -1;
            }

            if (_channelToLayer == null)
            {
                return channel < _runtime.LayerCount ? channel : -1;
            }

            return channel < _channelToLayer.Length ? _channelToLayer[channel] : -1;
        }

        private bool TryGetOrRegisterClipChannel(string clipId, out int clipChannel)
        {
            if (string.IsNullOrEmpty(clipId))
            {
                clipChannel = -1;
                _clipChannelCapacityRejectedCount++;
                return false;
            }

            if (_clipChannels.TryGetValue(clipId, out clipChannel))
            {
                return true;
            }

            if (_clipChannels.Count > byte.MaxValue)
            {
                clipChannel = -1;
                _clipChannelCapacityRejectedCount++;
                return false;
            }

            clipChannel = _clipChannels.Count;
            _clipChannels.Add(clipId, clipChannel);
            return true;
        }
    }
}
