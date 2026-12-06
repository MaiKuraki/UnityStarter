using System;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Networking;
using CycloneGames.Networking.Replication;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Networking
{
    public enum AnimationNetworkPresentationStatus : byte
    {
        Invalid = 0,
        Ignored = 1,
        Applied = 2,
        Stopped = 3,
        MissingDefinition = 4,
        MissingClip = 5,
        BeginRejected = 6,
        UpdateRejected = 7,
        EndRejected = 8
    }

    /// <summary>Narrow lifecycle seam consumed by host adapters without exposing graph-local state.</summary>
    public interface IAnimationNetworkPresentationControl
    {
        bool ResetEpoch(uint streamEpoch);
        void Stop();
    }

    /// <summary>
    /// Applies role-projected authoritative intent to one existing AnimationRuntimeGraph. It does not own the graph,
    /// clips or assets. Local clip resolution remains a caller-owned cold-path responsibility.
    /// </summary>
    public sealed class AnimationRuntimeNetworkPresenter : IAnimationNetworkPresentationControl
    {
        private readonly AnimationRuntimeGraph _graph;
        private readonly AnimationNetworkRuntimeContentCatalog _content;
        private readonly IAnimationClipResolver _clipResolver;
        private readonly NetworkTickRate _tickRate;
        private readonly AnimationNetworkProjectionPolicy _policy;
        private readonly int _instanceId;
        private AnimationPlaybackKey _currentKey;
        private AnimationDefinitionId _currentDefinition;
        private uint _currentEpoch;

        public AnimationRuntimeNetworkPresenter(
            AnimationRuntimeGraph graph,
            AnimationNetworkRuntimeContentCatalog content,
            IAnimationClipResolver clipResolver,
            AnimationNetworkRole role,
            NetworkTickRate tickRate,
            int instanceId = 1)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _clipResolver = clipResolver ?? throw new ArgumentNullException(nameof(clipResolver));
            if (!graph.IsInitialized)
                throw new ArgumentException("AnimationRuntimeNetworkPresenter requires an initialized graph.", nameof(graph));
            if (role < AnimationNetworkRole.Authority || role > AnimationNetworkRole.DedicatedServer)
                throw new ArgumentOutOfRangeException(nameof(role));
            if (instanceId == 0)
                throw new ArgumentOutOfRangeException(nameof(instanceId));

            Role = role;
            _tickRate = tickRate;
            _instanceId = instanceId;
            _policy = AnimationNetworkProjectionPolicy.DefaultFor(role);
            _graph.DispatchClipEvents = _policy.AllowGameplayEvents;
        }

        public AnimationNetworkRole Role { get; }
        public uint CurrentEpoch => _currentEpoch;
        public AnimationPlaybackKey CurrentKey => _currentKey;

        /// <summary>
        /// Stops every runtime playback owned by the previous stream before accepting the replacement epoch. The graph
        /// and warmed native caches remain reusable.
        /// </summary>
        public bool ResetEpoch(uint streamEpoch)
        {
            if (streamEpoch == 0u)
                throw new ArgumentOutOfRangeException(nameof(streamEpoch));
            if (_currentEpoch == streamEpoch)
                return false;

            _graph.StopAll();
            _currentKey = default;
            _currentDefinition = default;
            _currentEpoch = streamEpoch;
            return true;
        }

        /// <summary>Stops network-presented playback without taking ownership of the graph.</summary>
        public void Stop()
        {
            _graph.StopAll();
            _currentKey = default;
            _currentDefinition = default;
        }

        public AnimationNetworkPresentationStatus Apply(
            in AnimationNetworkProjectedIntent projected,
            in AnimationNetworkTimeSnapshot networkTime,
            in AnimationTick commitTick)
        {
            AnimationNetworkIntent intent = projected.Intent;
            if (!projected.IsActive)
            {
                if (!_currentKey.Equals(default))
                {
                    AnimationOperationStatus end = _graph.EndPlayback(in _currentKey);
                    _currentKey = default;
                    _currentDefinition = default;
                    if (end != AnimationOperationStatus.Success &&
                        end != AnimationOperationStatus.StaleHandle &&
                        end != AnimationOperationStatus.NotInitialized)
                    {
                        return AnimationNetworkPresentationStatus.EndRejected;
                    }
                }

                return AnimationNetworkPresentationStatus.Stopped;
            }

            if (!projected.ShouldPresent || Role == AnimationNetworkRole.DedicatedServer)
                return AnimationNetworkPresentationStatus.Ignored;
            if (!_content.TryGetEntry(intent.DefinitionId, out AnimationNetworkContentEntry entry))
                return AnimationNetworkPresentationStatus.MissingDefinition;
            if (entry.Kind != AnimationNetworkDefinitionKind.Clip ||
                !_content.TryGetReference(intent.DefinitionId, out AnimationClipReference reference) ||
                !_clipResolver.TryResolve(in reference, out AnimationClip clip) ||
                clip == null)
            {
                return AnimationNetworkPresentationStatus.MissingClip;
            }

            bool epochChanged = _currentEpoch != 0u && _currentEpoch != intent.StreamEpoch;
            bool resync = intent.Operation == AnimationNetworkIntentOperation.Resync;
            if (epochChanged || resync)
            {
                _graph.StopAll();
                _currentKey = default;
                _currentDefinition = default;
                _currentEpoch = intent.StreamEpoch;
                if (resync)
                    _graph.ResetToTick(in commitTick);
            }

            double localTime = ComputeLocalTime(
                in intent,
                in networkTime,
                clip.length,
                _tickRate);
            AnimationRootMotionPolicy rootMotionPolicy = ResolveRootMotionPolicy(
                in entry,
                projected.AllowRootMotion);
            var request = new AnimationClipRequest(
                instanceId: _instanceId,
                playbackChannel: 0,
                layer: entry.Layer,
                clip: clip,
                localTime: localTime,
                weight: intent.WeightQ8 / 255f,
                holdLastFrame: false,
                clipChannel: 0,
                speed: intent.SpeedQ16 / 65536f,
                loop: intent.Loop,
                rootMotionPolicy: rootMotionPolicy,
                timeMode: AnimationPlaybackTimeMode.External);

            bool samePlayback = _currentEpoch == intent.StreamEpoch &&
                                _currentDefinition == intent.DefinitionId &&
                                !_currentKey.Equals(default);
            _currentEpoch = intent.StreamEpoch;
            _currentDefinition = intent.DefinitionId;
            _currentKey = request.Key;

            if (samePlayback && intent.Operation == AnimationNetworkIntentOperation.Update)
            {
                AnimationOperationStatus update = _graph.UpdatePlayback(in request);
                if (update == AnimationOperationStatus.Success)
                    return AnimationNetworkPresentationStatus.Applied;
                if (update != AnimationOperationStatus.StaleHandle)
                    return AnimationNetworkPresentationStatus.UpdateRejected;
            }

            AnimationPlaybackResult begin = _graph.BeginPlayback(in request);
            return begin.Succeeded
                ? AnimationNetworkPresentationStatus.Applied
                : AnimationNetworkPresentationStatus.BeginRejected;
        }

        /// <summary>Computes clip-local time from integer network ticks without sampling the transport.</summary>
        public static double ComputeLocalTime(
            in AnimationNetworkIntent intent,
            in AnimationNetworkTimeSnapshot current,
            float clipLength,
            NetworkTickRate tickRate)
        {
            long tickDelta = NetworkTickMath.Delta(current.Tick, intent.AuthoritativeStartTick);
            long deltaQ16 = tickDelta * 65536L +
                            current.FractionQ16 -
                            intent.StartTickFractionQ16;
            double seconds = deltaQ16 <= 0L
                ? 0d
                : deltaQ16 / (65536d * tickRate.TicksPerSecond);
            double speed = intent.SpeedQ16 / 65536d;
            double local = seconds * speed;
            if (clipLength <= AnimationRuntimeLimits.MinClipLength)
                return 0d;

            if (intent.Loop == AnimationLoopMode.Loop)
            {
                local %= clipLength;
            }
            else if (intent.Loop == AnimationLoopMode.PingPong)
            {
                double span = clipLength * 2d;
                double folded = local % span;
                local = folded > clipLength ? span - folded : folded;
            }
            else
            {
                local = Math.Min(local, clipLength);
            }

            return local < 0d ? 0d : local;
        }

        private static AnimationRootMotionPolicy ResolveRootMotionPolicy(
            in AnimationNetworkContentEntry entry,
            bool allowRootMotion)
        {
            if (!allowRootMotion)
            {
                return new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Suppress,
                    RootMotionAxis.All);
            }

            AnimationRootMotionMode mode = entry.RootMotionMode switch
            {
                1 => AnimationRootMotionMode.Suppress,
                2 => AnimationRootMotionMode.Provide,
                _ => AnimationRootMotionMode.External
            };
            return new AnimationRootMotionPolicy(
                mode,
                (RootMotionAxis)entry.RootMotionAxes,
                entry.PositionScaleQ16 / 65536f,
                entry.RotationScaleQ16 / (float)ushort.MaxValue,
                entry.RootMotionStartQ16 / (float)ushort.MaxValue,
                entry.RootMotionEndQ16 / (float)ushort.MaxValue);
        }
    }
}
