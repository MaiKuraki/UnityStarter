using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CycloneGames.AnimationRuntime.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>Turns clip requests into a skeleton pose through one <see cref="UnityEngine.Playables.PlayableGraph"/>.</summary>
    /// <remarks>
    /// Topology is fixed at construction: each layer has a fixed playback capacity and one reserved
    /// external source input. Input counts never change. Native writes are epsilon-gated and commits
    /// are idempotent per <see cref="AnimationTick.StepIndex"/>.
    /// </remarks>
    public sealed class AnimationRuntimeGraph : IDisposable
    {
        private const byte PlaybackInUse = 1 << 0;
        private const byte PlaybackConnected = 1 << 1;
        private const byte PlaybackPendingRelease = 1 << 2;
        private const byte PlaybackReleaseAfterFade = 1 << 3;
        private const byte PlaybackFadeInProgress = 1 << 4;
        private const byte PlaybackFadeRewindable = 1 << 5;
        private const byte PlaybackTimeDirty = 1 << 6;
        private const byte PlaybackFadeMask = PlaybackFadeInProgress | PlaybackFadeRewindable;
        private const byte FadeInProgressBit = 1 << 0;
        private const byte FadeRewindableBit = 1 << 1;
        private const byte FadeStateMask = FadeInProgressBit | FadeRewindableBit;
        private const byte ExitArmed = 1 << 0;
        private const byte ExitFired = 1 << 1;
        private const byte ExitEveryCrossing = 1 << 2;
        private const byte TransitionFadeBit = 1 << 0;
        private const byte TransitionExitBit = 1 << 1;
        private const byte ClockLoopMask = 0b11;
        private const byte ClockTickDrivenBit = 1 << 2;
        private const byte NoRootMotionPolicy = byte.MaxValue;
        private const byte NoRange = byte.MaxValue;

        private static readonly ProfilerMarker CommitMarker = new ProfilerMarker("AnimationRuntime.Commit");

        private struct Playback
        {
            public Playable Playable;
            public AnimationClip Clip;
            public AnimationClip BoundClip;
            public int InstanceId;
            public int PlaybackChannel;
            public double Time;
            public float Weight;
            public float AppliedWeight;
            public float Length;
            public byte Flags;
            public byte ClipChannel;
        }

        /// <summary>Folding parameters for one slot, kept outside <see cref="Playback"/> to preserve its 64-byte layout.</summary>
        private struct PlaybackClock
        {
            public double StartLocalTime;

            /// <summary>Tick the fold is anchored to; NaN until the first commit that sees the playback.</summary>
            public double StartTick;

            public float Speed;

            /// <summary>Bits 0-1 hold <see cref="AnimationLoopMode"/>; bit 2 holds TickDriven mode.</summary>
            public byte Loop;

            /// <summary>Index into the optional contiguous policy table; <see cref="NoRootMotionPolicy"/> is External.</summary>
            public byte RootMotionPolicySlot;

            /// <summary>Index into the optional contiguous range table; <see cref="NoRange"/> is full clip.</summary>
            public byte RangeSlot;
        }

        /// <summary>Cold per-slot ramp state, kept out of <see cref="Playback"/> so the pose struct stays 64 B.</summary>
        private struct PlaybackTransition
        {
            public float FromWeight;
            public float TargetWeight;
            public float Duration;
            public double StartTransitionTime;
            public double FadeAbsoluteStart;
            public byte FadeFired;
            public byte Easing;
            public byte ExitFlags;

            /// <summary>Set by <c>UpdatePlayback</c> and <c>SeekPlayback</c>; cleared by the commit that consumes it.</summary>
            public byte Seeked;

            public float ExitNormalized;
            public float ExitLastNormalized;
            public double AppliedTime;

            /// <summary>Unfolded clock at the previous commit; stays zero under the external policy.</summary>
            public double LastUnwrapped;

            public AnimationClipEvent[] ClipEvents;
        }

        /// <summary>Cold range and event-slice state allocated only after a non-full range is used.</summary>
        private struct PlaybackRangeState
        {
            public AnimationClipRange Range;
            public int EventStart;
            public int EventCount;
        }

        /// <summary>The unfolded clock readings of two consecutive commits.</summary>
        private readonly struct SweepWindow
        {
            public readonly bool ClockDriven;
            public readonly double From;
            public readonly double To;

            public SweepWindow(bool clockDriven, double from, double to)
            {
                ClockDriven = clockDriven;
                From = from;
                To = to;
            }
        }

        private struct RootMotionAccumulator
        {
            private RootMotionAxis _provideAxes;
            private RootMotionAxis _suppressAxes;
            private float _positionWeightedScale;
            private float _positionWeight;
            private float _rotationWeightedScale;
            private float _rotationWeight;
            private bool _hasPolicy;

            public void Add(in AnimationRootMotionPolicy policy, float weight)
            {
                if (policy.IsExternal || weight <= AnimationRuntimeLimits.WeightEpsilon || policy.Axes == RootMotionAxis.None)
                {
                    return;
                }

                _hasPolicy = true;
                if (policy.Mode == AnimationRootMotionMode.Suppress)
                {
                    _suppressAxes |= policy.Axes;
                    return;
                }

                _provideAxes |= policy.Axes;
                if ((policy.Axes & (RootMotionAxis.X | RootMotionAxis.Y | RootMotionAxis.Z)) != 0)
                {
                    _positionWeightedScale += policy.PositionScale * weight;
                    _positionWeight += weight;
                }

                if ((policy.Axes & RootMotionAxis.Rotation) != 0)
                {
                    _rotationWeightedScale += policy.RotationScale * weight;
                    _rotationWeight += weight;
                }
            }

            public AnimationRootMotionFilter Build()
            {
                if (!_hasPolicy)
                {
                    return default;
                }

                RootMotionAxis axes = _provideAxes & ~_suppressAxes;
                float positionScale = _positionWeight > 0f
                    ? _positionWeightedScale / _positionWeight
                    : 0f;
                float rotationScale = _rotationWeight > 0f
                    ? _rotationWeightedScale / _rotationWeight
                    : 0f;
                return new AnimationRootMotionFilter(true, axes, positionScale, rotationScale);
            }
        }

        private struct ClipEventDispatch
        {
            public AnimationPlaybackHandle Handle;
            public AnimationClipEvent Event;

            public ClipEventDispatch(AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                Handle = handle;
                Event = clipEvent;
            }
        }

        /// <summary>
        /// One slot's transition deliveries for the current commit. A playback can complete a fade and cross
        /// its exit point in the same commit, so both reasons are held as bits in one queue entry. Indexing
        /// the queue by (layer, slot) makes overflow structurally impossible: there is exactly one entry per
        /// possible playback and at most two reasons per entry.
        /// </summary>
        private struct TransitionEvent
        {
            public AnimationPlaybackHandle Handle;
            public byte Reasons;
        }

        /// <summary>
        /// One cache-local exact-mask record. UnityEngine math values are intentional: each record performs
        /// scalar stream-handle I/O, so cross-bone SIMD is not available from changing the math type.
        /// </summary>
        private struct SoftMaskBinding
        {
            public TransformStreamHandle Bone;
            public float Weight;
            public Vector3 BasePosition;
            public Quaternion BaseRotation;
        }

#if UNITY_EDITOR
        [BurstCompile(OptimizeFor = OptimizeFor.FastCompilation, FloatMode = FloatMode.Strict)]
#else
        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Strict)]
#endif
        private struct SoftMaskCaptureJob : IAnimationJob
        {
            [NativeDisableParallelForRestriction] public NativeArray<SoftMaskBinding> Bindings;

            public void ProcessRootMotion(AnimationStream stream)
            {
            }

            public void ProcessAnimation(AnimationStream stream)
            {
                AnimationStream input = stream.GetInputStream(0);
                if (!input.isValid || !Bindings.IsCreated)
                {
                    return;
                }

                int count = Bindings.Length;
                for (int i = 0; i < count; i++)
                {
                    SoftMaskBinding binding = Bindings[i];
                    TransformStreamHandle bone = binding.Bone;
                    if (!bone.IsValid(input))
                    {
                        continue;
                    }

                    binding.BasePosition = bone.GetLocalPosition(input);
                    binding.BaseRotation = bone.GetLocalRotation(input);
                    Bindings[i] = binding;
                }
            }
        }

#if UNITY_EDITOR
        [BurstCompile(OptimizeFor = OptimizeFor.FastCompilation, FloatMode = FloatMode.Strict)]
#else
        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Strict)]
#endif
        private struct SoftMaskApplyJob : IAnimationJob
        {
            [ReadOnly] public NativeArray<SoftMaskBinding> Bindings;

            public void ProcessRootMotion(AnimationStream stream)
            {
            }

            public void ProcessAnimation(AnimationStream stream)
            {
                AnimationStream input = stream.GetInputStream(0);
                if (!input.isValid || !Bindings.IsCreated)
                {
                    return;
                }

                int count = Bindings.Length;
                for (int i = 0; i < count; i++)
                {
                    SoftMaskBinding binding = Bindings[i];
                    TransformStreamHandle bone = binding.Bone;
                    if (!bone.IsValid(stream) || !bone.IsValid(input))
                    {
                        continue;
                    }

                    float weight = binding.Weight;
                    if (weight <= AnimationRuntimeLimits.WeightEpsilon)
                    {
                        bone.SetLocalPosition(stream, binding.BasePosition);
                        bone.SetLocalRotation(stream, binding.BaseRotation);
                        continue;
                    }

                    Vector3 position = bone.GetLocalPosition(input);
                    Quaternion rotation = bone.GetLocalRotation(input);
                    bone.SetLocalPosition(stream, Vector3.Lerp(binding.BasePosition, position, weight));
                    bone.SetLocalRotation(stream, Quaternion.Slerp(binding.BaseRotation, rotation, weight));
                }
            }
        }

        private struct Layer
        {
            public AnimationMixerPlayable Mixer;
            public Playable ExternalSource;
            public AvatarMask Mask;
            public AvatarMask OwnedMask;
            public Playback[] Playbacks;
            public PlaybackClock[] Clocks;
            public PlaybackTransition[] Transitions;
            public uint[] Generations;
            public Playable[] CachedPlayables;
            public AnimationClip[] CachedClips;
            public float Weight;
            public float AppliedWeight;
            public float ExternalWeight;
            public float AppliedExternalWeight;
            public float LayerFadeFrom;
            public float LayerFadeTarget;
            public float LayerFadeDuration;
            public double LayerFadeStart;
            public byte LayerFadeFlags;
            public byte LayerFadeEasing;
            public byte Capacity;
            public byte ActivePlaybacks;

            /// <summary>Bit per in-use playback slot; capacity is at most 8.</summary>
            public byte ActiveMask;
            public bool Additive;
            public bool ApplyFootIK;
            public bool ApplyPlayableIK;
            public AnimationRootMotionPolicy RootMotionPolicy;
            public bool HasExternalSource;
            public bool ExternalConnected;
            public AnimationLayerMixerPlayable PortMixer;
            public AnimationScriptPlayable SoftMaskCapture;
            public AnimationScriptPlayable SoftMaskApply;
            public NativeArray<SoftMaskBinding> SoftMaskBindings;
            public int OmittedFullWeightBoneCount;
            public bool HasExactSoftMask;
        }

        private Animator _animator;
        private readonly bool _ownsGraph;
        private readonly PlayableGraph _providedGraph;
        private readonly IAnimationDiagnostics _diagnostics;
        private readonly AnimationTimePolicy _timePolicy;
        private Layer[] _layers;
        private readonly int _layerCount;
        private readonly int _slotCapacity;
        private readonly AnimationLayerDescriptor[] _descriptors;

        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _topMixer;
        private readonly long[] _droppedClipEventsByLayer;
        private bool _initialized;
        private bool _dirty = true;
        private int _graphId;
        private long _lastStepIndex = long.MinValue;
        private double _lastTickTime;
        private double _lastTransitionTime = double.NaN;
        private long _droppedPlaybacks;
        private long _droppedClipEvents;
        private long _recreatedPlayables;
        private long _reusedPlayables;
        private long _commits;
        private long _evaluations;
        private long _nativeWrites;
        private int _activePlaybacks;
        private int _clockDrivenPlaybackCount;
        private int _peakPlaybacks;
#if DEBUG
        private bool _warnedRigMismatch;
#endif
        private bool _warnedClipMismatch;
        private bool _warnedWeightConflict;
        private bool _warnedClipEventOverflow;
        private bool _hasPendingRelease;
        private bool _dispatchClipEvents;
        private IAnimationClipEventSink _clipEventSink;
        private readonly ConditionalWeakTable<AnimationClip, AnimationClipEvent[]> _clipEventCache =
            new ConditionalWeakTable<AnimationClip, AnimationClipEvent[]>();

        /// <summary>Marker dispatch queue; retained after growth until explicitly trimmed.</summary>
        private ClipEventDispatch[] _pendingClipEvents = Array.Empty<ClipEventDispatch>();
        private int _pendingClipEventCount;
        private int _clipEventQueueHighWater;
        private long _clipEventBufferTrimCount;
        private bool _dispatchingEvents;
        private bool _warnedEventSinkError;
        private bool _warnedReentrantCommit;
        private AnimationRootMotionFilter _rootMotionFilter;
        private AnimationRootMotionPolicy[] _rootMotionPolicies;
        private PlaybackRangeState[] _rangeStates;

        /// <summary>Indexed by layer * MaxLayerCapacity + slot; never overflows, never allocates on the hot path.</summary>
        private readonly TransitionEvent[] _pendingTransitions;
        private bool _hasPendingTransitions;

        /// <summary>
        /// Raised after a commit, once per completed fade. Handlers run on the main thread after the graph has
        /// evaluated; they must not call <see cref="Commit"/> re-entrantly.
        /// </summary>
        public event Action<AnimationPlaybackHandle, AnimationTransitionReason> TransitionCompleted;

        public AnimationRuntimeGraph(
            Animator animator,
            IReadOnlyList<AnimationLayerDescriptor> layers,
            IAnimationDiagnostics diagnostics = null,
            AnimationTimePolicy timePolicy = AnimationTimePolicy.External,
            bool dispatchClipEvents = true)
            : this(animator, default, true, layers, diagnostics, timePolicy, dispatchClipEvents)
        {
        }

        internal AnimationRuntimeGraph(
            PlayableGraph graph,
            Animator animator,
            IReadOnlyList<AnimationLayerDescriptor> layers,
            IAnimationDiagnostics diagnostics = null,
            AnimationTimePolicy timePolicy = AnimationTimePolicy.External,
            bool dispatchClipEvents = true)
            : this(animator, graph, false, layers, diagnostics, timePolicy, dispatchClipEvents)
        {
        }

        private AnimationRuntimeGraph(
            Animator animator,
            PlayableGraph providedGraph,
            bool ownsGraph,
            IReadOnlyList<AnimationLayerDescriptor> layers,
            IAnimationDiagnostics diagnostics,
            AnimationTimePolicy timePolicy,
            bool dispatchClipEvents)
        {
            if (ownsGraph && animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            if (!ownsGraph && !providedGraph.IsValid())
            {
                throw new ArgumentException("A valid caller-owned PlayableGraph is required.", nameof(providedGraph));
            }

            _animator = animator;
            _ownsGraph = ownsGraph;
            _providedGraph = providedGraph;
            _diagnostics = diagnostics ?? NullAnimationDiagnostics.Instance;
            _timePolicy = timePolicy == AnimationTimePolicy.TickDriven
                ? AnimationTimePolicy.TickDriven
                : AnimationTimePolicy.External;
            _dispatchClipEvents = dispatchClipEvents;

            int count = layers != null ? layers.Count : 0;
            if (count <= 0)
            {
                _descriptors = new[] { AnimationLayerDescriptor.Default };
            }
            else
            {
                if (count > AnimationRuntimeLimits.MaxLayers)
                {
                    count = AnimationRuntimeLimits.MaxLayers;
                }

                _descriptors = new AnimationLayerDescriptor[count];
                for (int i = 0; i < count; i++)
                {
                    _descriptors[i] = layers[i];
                }
            }

            _layerCount = _descriptors.Length;
            int policyCapacity = 0;
            bool hasLayerPolicy = false;
            for (int i = 0; i < _layerCount; i++)
            {
                policyCapacity += _descriptors[i].Capacity;
                hasLayerPolicy |= !_descriptors[i].RootMotionPolicy.IsExternal;
            }

            _slotCapacity = policyCapacity;
            if (hasLayerPolicy)
            {
                EnsureRootMotionPolicyStorage();
            }

            _layers = Array.Empty<Layer>();
            _droppedClipEventsByLayer = new long[_layerCount];
            _pendingTransitions = new TransitionEvent[
                AnimationRuntimeLimits.MaxLayers * AnimationRuntimeLimits.MaxLayerCapacity];
            if (ownsGraph)
            {
                InitializeOwned();
            }
            else
            {
                InitializeBorrowed();
            }
        }

        /// <summary>False before <see cref="Initialize"/> or after <see cref="Dispose"/>.</summary>
        public bool IsInitialized => _initialized && _graph.IsValid();

        public int LayerCount => _layerCount;

        /// <summary>Default clock for <see cref="AnimationPlaybackTimeMode.Inherit"/> playbacks. Fixed at construction.</summary>
        public AnimationTimePolicy TimePolicy => _timePolicy;
        /// <summary>Merged root-motion contribution from the latest applied commit.</summary>
        public AnimationRootMotionFilter RootMotionFilter => _rootMotionFilter;

        /// <summary>The Animator this graph writes to. Changes only through <see cref="TryRebind"/>.</summary>
        public Animator TargetAnimator => _animator;

        /// <summary>Instance id of the current graph. Bumped on every rebuild.</summary>
        public int GraphId => _graphId;

        public int PlayableCount => _graph.IsValid() ? _graph.GetPlayableCount() : 0;

        /// <summary>
        /// Clip markers discarded because one commit exceeded <see cref="AnimationRuntimeLimits.MaxPendingClipEventsPerCommit"/>.
        /// </summary>
        public long DroppedClipEvents => _droppedClipEvents;

        /// <summary>
        /// Reserves clip-event queue capacity for a known scene/profile peak. This cold-path operation never shrinks
        /// the buffer and clamps the request to <see cref="AnimationRuntimeLimits.MaxPendingClipEventsPerCommit"/>.
        /// </summary>
        public void EnsureClipEventCapacity(int capacity)
        {
            if (!_initialized || capacity <= 0)
            {
                return;
            }

            int bounded = capacity > AnimationRuntimeLimits.MaxPendingClipEventsPerCommit
                ? AnimationRuntimeLimits.MaxPendingClipEventsPerCommit
                : capacity;
            if (bounded > _pendingClipEvents.Length)
            {
                Array.Resize(ref _pendingClipEvents, bounded);
            }
        }

        /// <summary>
        /// Releases retained clip-event capacity down to the initial steady allocation. Pending or dispatching
        /// markers make this a no-op. Returns whether capacity changed.
        /// </summary>
        public bool TrimEventBuffers()
        {
            if (!_initialized
                || _dispatchingEvents
                || _pendingClipEventCount != 0
                || _pendingClipEvents.Length <= AnimationRuntimeLimits.InitialClipEventQueueCapacity)
            {
                return false;
            }

            _pendingClipEvents = new ClipEventDispatch[AnimationRuntimeLimits.InitialClipEventQueueCapacity];
            _clipEventBufferTrimCount++;
            return true;
        }

        /// <summary>
        /// The underlying graph. Exposed so a host can create an auxiliary node (a locomotion blend) and hand it
        /// to <see cref="SetLayerSource"/>, which requires both nodes to live in the same graph. Treat it as
        /// read-only: connecting or destroying nodes outside this API breaks the fixed-topology contract.
        /// </summary>
        public PlayableGraph PlayableGraph => _graph;

        /// <summary>The runtime-owned layer mixer that can be connected into a caller-owned graph.</summary>
        public AnimationLayerMixerPlayable RootPlayable => _topMixer;

        /// <summary>Size of the internal playback struct. Guarded by a test so layout regressions fail CI.</summary>
        internal static int PlaybackStructSize => Unsafe.SizeOf<Playback>();

        private void InitializeOwned()
        {
            if (!AnimationRuntimeRegistry.TryClaimAnimator(_animator, this))
            {
                throw new InvalidOperationException(
                    "[AnimationRuntime] Another graph already drives Animator '"
                    + (_animator != null ? _animator.name : "<null>")
                    + "'. One Animator supports one animation output; dispose the other graph first.");
            }

            try
            {
                GraphBuildResult build = CreateOwnedGraph(_animator);
                AdoptGraph(build, true);
            }
            catch
            {
                // A half-built graph must not keep the Animator claimed forever.
                AnimationRuntimeRegistry.ReleaseAnimator(_animator, this);
                throw;
            }
        }

        private void InitializeBorrowed()
        {
            ValidateDescriptors();
            GraphBuildResult build = BuildTopology(_providedGraph, _animator, false);
            AdoptGraph(build, false);
        }

        private GraphBuildResult CreateOwnedGraph(Animator animator)
        {
            if (_dispatchClipEvents && animator.fireEvents)
            {
                Warn("Animator.fireEvents is enabled and clip-event dispatch is on: every AnimationClip event will "
                    + "fire twice (native Animator + AnimationRuntime). Disable Animator.fireEvents or turn off "
                    + "DispatchClipEvents.");
            }

            if (animator.runtimeAnimatorController != null)
            {
                Warn("The Animator already has a RuntimeAnimatorController. A Playable output bypasses it, so that "
                    + "controller will not be evaluated. Move it into a layer or clear the field.");
            }

            ValidateDescriptors();

            PlayableGraph graph = default;
            try
            {
                graph = UnityEngine.Playables.PlayableGraph.Create("CycloneGames.AnimationRuntime");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                return BuildTopology(graph, animator, true);
            }
            catch
            {
                if (graph.IsValid())
                {
                    graph.Destroy();
                }

                throw;
            }
        }

        private GraphBuildResult BuildTopology(PlayableGraph graph, Animator animator, bool playGraph)
        {
            AnimationLayerMixerPlayable topMixer = default;
            Layer[] layers = null;
            try
            {
                layers = new Layer[_layerCount];
                bool hasExactSoftMask = HasExactSoftMaskPath(animator);
                if (!hasExactSoftMask)
                {
                    topMixer = AnimationLayerMixerPlayable.Create(graph, _layerCount);
                }

                for (int i = 0; i < _layerCount; i++)
                {
                    AnimationLayerDescriptor descriptor = _descriptors[i];
                    int capacity = descriptor.Capacity;
                    bool exactLayer = ShouldUseExactSoftMask(animator, descriptor);
                    AvatarMask ownedMask = null;
                    bool suppressSoftMask = false;
                    AvatarMask nativeMask = exactLayer
                        ? descriptor.Mask
                        : ResolveNativeMask(animator, descriptor, i, out ownedMask, out suppressSoftMask);
                    var layer = new Layer
                    {
                        Capacity = descriptor.Capacity,
                        Playbacks = new Playback[capacity],
                        Clocks = new PlaybackClock[capacity],
                        Transitions = new PlaybackTransition[capacity],
                        Generations = new uint[capacity],
                        CachedPlayables = new Playable[capacity],
                        CachedClips = new AnimationClip[capacity],
                        Mixer = AnimationMixerPlayable.Create(graph, capacity + 1),
                        Mask = nativeMask,
                        OwnedMask = ownedMask,
                        Weight = suppressSoftMask || (i == 0 && descriptor.SoftMask != null) ? 0f : descriptor.Weight,
                        AppliedWeight = -1f,
                        ExternalWeight = 1f,
                        AppliedExternalWeight = -1f,
                        Additive = descriptor.Additive,
                        ApplyFootIK = descriptor.ApplyFootIK,
                        ApplyPlayableIK = descriptor.ApplyPlayableIK,
                        RootMotionPolicy = descriptor.RootMotionPolicy,
                        OmittedFullWeightBoneCount = descriptor.SoftMask != null
                            ? descriptor.SoftMask.OmittedFullWeightCount
                            : 0
                    };

                    if (i == 0 && descriptor.SoftMask != null)
                    {
                        layer.OmittedFullWeightBoneCount = 0;
                        Warn("Layer 0 cannot use a per-bone soft mask because it has no lower-stack pose. "
                            + "The layer is muted; use a native AvatarMask on the base layer instead.");
                    }

                    if (!hasExactSoftMask)
                    {
                        if (nativeMask != null)
                        {
                            topMixer.SetLayerMaskFromAvatarMask((uint)i, nativeMask);
                        }

                        topMixer.SetLayerAdditive((uint)i, descriptor.Additive);
                        topMixer.ConnectInput(i, layer.Mixer, 0);
                        topMixer.SetInputWeight(i, 0f);
                    }

                    layers[i] = layer;
                }

                if (hasExactSoftMask)
                {
                    if (animator == null)
                    {
                        Warn("Exact per-bone masks require an Animator binding. Soft mask layers are muted.");
                        for (int i = 0; i < layers.Length; i++)
                        {
                            if (_descriptors[i].SoftMask != null)
                            {
                                layers[i].Weight = 0f;
                            }
                        }
                    }

                    Playable lowerStack = default;
                    for (int i = 0; i < _layerCount; i++)
                    {
                        ref Layer layer = ref layers[i];
                        AnimationLayerDescriptor descriptor = _descriptors[i];
                        layer.PortMixer = i == 0
                            ? AnimationLayerMixerPlayable.Create(graph, 1, false)
                            : AnimationLayerMixerPlayable.Create(graph, 2, false);

                        if (i == 0)
                        {
                            graph.Connect(layer.Mixer, 0, layer.PortMixer, 0);
                            layer.PortMixer.SetInputWeight(0, layer.Weight);
                            lowerStack = layer.PortMixer;
                            continue;
                        }

                        bool exact = ShouldUseExactSoftMask(animator, descriptor)
                            && TryBuildSoftMaskBinding(
                                graph,
                                animator,
                                i,
                                lowerStack,
                                ref layer);
                        Playable lowerInput = exact ? layer.SoftMaskCapture : lowerStack;
                        graph.Connect(lowerInput, 0, layer.PortMixer, 0);
                        layer.PortMixer.SetInputWeight(0, 1f);

                        AvatarMask portMask = exact ? null : layer.Mask;
                        if (portMask != null)
                        {
                            layer.PortMixer.SetLayerMaskFromAvatarMask(1, portMask);
                        }

                        layer.PortMixer.SetLayerAdditive(1, descriptor.Additive);
                        graph.Connect(layer.Mixer, 0, layer.PortMixer, 1);
                        layer.PortMixer.SetInputWeight(1, layer.Weight);

                        if (exact)
                        {
                            AnimationScriptPlayable apply = layer.SoftMaskApply;
                            graph.Connect(layer.PortMixer, 0, apply, 0);
                            apply.SetInputWeight(0, 1f);
                            lowerStack = apply;
                        }
                        else
                        {
                            lowerStack = layer.PortMixer;
                        }
                    }

                    topMixer = AnimationLayerMixerPlayable.Create(graph, 1, false);
                    graph.Connect(lowerStack, 0, topMixer, 0);
                    topMixer.SetInputWeight(0, 1f);
                }

                if (playGraph && animator != null)
                {
                    AnimationPlayableOutput output =
                        AnimationPlayableOutput.Create(graph, "AnimationRuntime", animator);
                    output.SetSourcePlayable(topMixer);
                }

                if (playGraph)
                {
                    graph.Play();
                }

                return new GraphBuildResult(graph, topMixer, layers);
            }
            catch
            {
                if (graph.IsValid())
                {
                    DestroyTopologyPlayables(graph, layers, topMixer);
                }

                DisposeSoftMaskBuffers(layers);
                throw;
            }
        }

        private bool HasExactSoftMaskPath(Animator animator)
        {
            for (int i = 1; i < _layerCount; i++)
            {
                if (ShouldUseExactSoftMask(animator, _descriptors[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ShouldUseExactSoftMask(
            Animator animator,
            in AnimationLayerDescriptor descriptor)
        {
            WeightedBoneMask mask = descriptor.SoftMask;
            if (mask == null || !mask.HasExactBindings)
            {
                return false;
            }

            if (mask.IsBinary && mask.OmittedFullWeightCount == 0)
            {
                return false;
            }

            if (descriptor.SoftMaskQuality == AnimationSoftMaskQuality.Coarse
                && mask.CoarseMask != null)
            {
                return false;
            }

            return !mask.IsBinary
                || (mask.CoarseMask == null && (animator == null || animator.isHuman));
        }

        private AvatarMask ResolveNativeMask(
            Animator animator,
            in AnimationLayerDescriptor descriptor,
            int layerIndex,
            out AvatarMask ownedMask,
            out bool suppressSoftMask)
        {
            ownedMask = null;
            suppressSoftMask = false;
            WeightedBoneMask softMask = descriptor.SoftMask;
            if (layerIndex == 0 || softMask == null)
            {
                return descriptor.Mask;
            }

            if (softMask.IsBinary && softMask.OmittedFullWeightCount == 0)
            {
                suppressSoftMask = true;
                return null;
            }

            if (descriptor.SoftMaskQuality == AnimationSoftMaskQuality.Coarse
                && softMask.CoarseMask != null)
            {
                return softMask.CoarseMask;
            }

            if (!softMask.IsBinary)
            {
                return descriptor.Mask;
            }

            if (softMask.CoarseMask != null)
            {
                return softMask.CoarseMask;
            }

            if (animator == null || animator.isHuman)
            {
                return descriptor.Mask;
            }

            if (softMask.ExactBindingCount == 0)
            {
                return null;
            }

            int count = softMask.WeightCount;
            for (int i = 0; i < count; i++)
            {
                WeightedBoneMask.BoneWeight entry = softMask.GetWeight(i);
                if (entry.Weight >= 1f - AnimationRuntimeLimits.WeightEpsilon
                    && ResolveTransform(animator, entry.TransformPath) == null)
                {
                    suppressSoftMask = true;
                    Warn("A generated native soft mask on layer " + layerIndex
                        + " references a missing transform; the layer is muted.");
                    return null;
                }
            }

            var generated = new AvatarMask
            {
                name = "AnimationRuntimeSoftMask" + layerIndex,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int i = 0; i < count; i++)
            {
                WeightedBoneMask.BoneWeight entry = softMask.GetWeight(i);
                if (entry.Weight >= 1f - AnimationRuntimeLimits.WeightEpsilon)
                {
                    generated.AddTransformPath(ResolveTransform(animator, entry.TransformPath), false);
                }
            }

            ownedMask = generated;
            return generated;
        }

        private bool TryBuildSoftMaskBinding(
            PlayableGraph graph,
            Animator animator,
            int layerIndex,
            Playable lowerStack,
            ref Layer layer)
        {
            WeightedBoneMask mask = _descriptors[layerIndex].SoftMask;
            if (animator == null || mask == null || mask.WeightCount == 0 || !lowerStack.IsValid())
            {
                layer.Weight = 0f;
                Warn("An exact per-bone mask could not bind its Animator or weight list; layer " + layerIndex
                    + " is muted.");
                return false;
            }

            int count = mask.ExactBindingCount;
            if (count <= 0)
            {
                return false;
            }

            layer.OmittedFullWeightBoneCount = mask.OmittedFullWeightCount;
            layer.SoftMaskBindings = new NativeArray<SoftMaskBinding>(
                count,
                Allocator.Persistent,
                NativeArrayOptions.UninitializedMemory);

            bool missingTransform = false;
            int destination = 0;
            int sourceCount = mask.WeightCount;
            for (int i = 0; i < sourceCount; i++)
            {
                WeightedBoneMask.BoneWeight entry = mask.GetWeight(i);
                if (entry.Weight >= 1f - AnimationRuntimeLimits.WeightEpsilon)
                {
                    continue;
                }

                Transform transform = ResolveTransform(animator, entry.TransformPath);
                if (transform == null)
                {
                    missingTransform = true;
                    layer.SoftMaskBindings[destination] = default;
                }
                else
                {
                    layer.SoftMaskBindings[destination] = new SoftMaskBinding
                    {
                        Bone = animator.BindStreamTransform(transform),
                        Weight = entry.Weight
                    };
                }

                destination++;
            }

            if (missingTransform)
            {
                DisposeSoftMaskBuffers(ref layer);
                layer.Weight = 0f;
                Warn("An exact per-bone mask references a missing transform on layer " + layerIndex
                    + "; the layer is muted.");
                return false;
            }

            var captureJob = new SoftMaskCaptureJob
            {
                Bindings = layer.SoftMaskBindings
            };
            var applyJob = new SoftMaskApplyJob
            {
                Bindings = layer.SoftMaskBindings
            };

            layer.SoftMaskCapture = AnimationScriptPlayable.Create(graph, captureJob, 1);
            layer.SoftMaskApply = AnimationScriptPlayable.Create(graph, applyJob, 1);
            graph.Connect(lowerStack, 0, layer.SoftMaskCapture, 0);
            layer.SoftMaskCapture.SetInputWeight(0, 1f);
            layer.SoftMaskCapture.Play();
            layer.SoftMaskApply.Play();
            layer.HasExactSoftMask = true;
            return true;
        }

        private static Transform ResolveTransform(Animator animator, string path)
        {
            if (animator == null)
            {
                return null;
            }

            return string.IsNullOrEmpty(path) ? animator.transform : animator.transform.Find(path);
        }

        private static void DestroyTopologyPlayables(
            PlayableGraph graph,
            Layer[] layers,
            AnimationLayerMixerPlayable topMixer)
        {
            if (layers != null)
            {
                for (int i = layers.Length - 1; i >= 0; i--)
                {
                    ref Layer layer = ref layers[i];
                    if (layer.SoftMaskCapture.IsValid())
                    {
                        graph.DestroyPlayable(layer.SoftMaskCapture);
                    }

                    if (layer.SoftMaskApply.IsValid())
                    {
                        graph.DestroyPlayable(layer.SoftMaskApply);
                    }

                    if (layer.PortMixer.IsValid())
                    {
                        graph.DestroyPlayable(layer.PortMixer);
                    }

                    if (layer.Mixer.IsValid())
                    {
                        graph.DestroyPlayable(layer.Mixer);
                    }
                }
            }

            if (topMixer.IsValid())
            {
                graph.DestroyPlayable(topMixer);
            }

            DestroyOwnedMasks(layers);
        }

        private static void DestroyOwnedMasks(Layer[] layers)
        {
            if (layers == null)
            {
                return;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                AvatarMask mask = layers[i].OwnedMask;
                if (mask == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(mask);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(mask);
                }

                layers[i].OwnedMask = null;
            }
        }

        private static void DisposeSoftMaskBuffers(Layer[] layers)
        {
            if (layers == null)
            {
                return;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                DisposeSoftMaskBuffers(ref layers[i]);
            }
        }

        private static void DisposeSoftMaskBuffers(ref Layer layer)
        {
            if (layer.SoftMaskBindings.IsCreated)
            {
                layer.SoftMaskBindings.Dispose();
            }

            layer.SoftMaskBindings = default;
            layer.OmittedFullWeightBoneCount = 0;
            layer.HasExactSoftMask = false;
        }

        private void AdoptGraph(GraphBuildResult build, bool countAsNewLiveGraph)
        {
            _graph = build.Graph;
            _topMixer = build.TopMixer;
            _layers = build.Layers;

            BumpGraphId();

            _lastStepIndex = long.MinValue;
            _lastTickTime = 0d;
            _lastTransitionTime = double.NaN;
            _clockDrivenPlaybackCount = 0;
            _dirty = true;
#if DEBUG
            _warnedRigMismatch = false;
#endif
            _warnedClipMismatch = false;
            _warnedWeightConflict = false;
            _warnedClipEventOverflow = false;
            _warnedEventSinkError = false;
            _warnedReentrantCommit = false;
            _initialized = true;
            if (countAsNewLiveGraph)
            {
                AnimationRuntimeRegistry.OnGraphCreated();
            }
        }

        /// <summary>Ends every playback, disconnects external sources and destroys the graph.</summary>
        public void Dispose()
        {
            if (!_initialized)
            {
                return;
            }

            TearDownGraph();
            if (_ownsGraph)
            {
                AnimationRuntimeRegistry.ReleaseAnimator(_animator, this);
                AnimationRuntimeRegistry.OnGraphDisposed();
            }
        }

        /// <summary>
        /// Ends every playback, destroys the graph and rebuilds it against another Animator. On failure the graph
        /// keeps driving the previous Animator, so a pooled actor can never end up with the component and the
        /// graph pointing at two different targets.
        /// </summary>
        public bool TryRebind(Animator animator)
        {
            if (!_ownsGraph)
            {
                return false;
            }

            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            if (!_initialized)
            {
                _animator = animator;
                InitializeOwned();
                return _initialized;
            }

            if (ReferenceEquals(animator, _animator))
            {
                return true;
            }

            if (!AnimationRuntimeRegistry.TryClaimAnimator(animator, this))
            {
                return false;
            }

            GraphBuildResult replacement;
            try
            {
                replacement = CreateOwnedGraph(animator);
            }
            catch
            {
                AnimationRuntimeRegistry.ReleaseAnimator(animator, this);
                throw;
            }

            Animator previousAnimator = _animator;
            PlayableGraph previousGraph = _graph;
            Layer[] previousLayers = _layers;
            int previousActivePlaybacks = _activePlaybacks;

            ClearPendingEventsForGraphSwitch();
            _activePlaybacks = 0;
            _clockDrivenPlaybackCount = 0;
            _rootMotionFilter = default;
            _hasPendingRelease = false;
            AnimationRuntimeRegistry.OnPlaybackCountChanged(-previousActivePlaybacks);

            _animator = animator;
            AdoptGraph(replacement, false);

            AnimationRuntimeRegistry.ReleaseAnimator(previousAnimator, this);
            if (previousGraph.IsValid())
            {
                previousGraph.Destroy();
            }

            DisposeSoftMaskBuffers(previousLayers);
            DestroyOwnedMasks(previousLayers);

            return true;
        }

        private void ClearPendingEventsForGraphSwitch()
        {
            _pendingClipEventCount = 0;
            _hasPendingTransitions = false;
            Array.Clear(_pendingTransitions, 0, _pendingTransitions.Length);
        }

        private void TearDownGraph()
        {
            StopAllInternal(true);

            ClearPendingEventsForGraphSwitch();

            if (_ownsGraph)
            {
                DisposeSoftMaskBuffers(_layers);
                DestroyOwnedMasks(_layers);
                if (_graph.IsValid())
                {
                    _graph.Destroy();
                }
            }
            else
            {
                DestroyRuntimeTopology();
            }

            _graph = default;
            _topMixer = default;
            _initialized = false;
            _activePlaybacks = 0;
            _clockDrivenPlaybackCount = 0;
            _dirty = true;
            _pendingClipEvents = Array.Empty<ClipEventDispatch>();
            _rangeStates = null;
            _rootMotionPolicies = null;
            BumpGraphId();
        }

        private void DestroyRuntimeTopology()
        {
            if (!_graph.IsValid())
            {
                DisposeSoftMaskBuffers(_layers);
                DestroyOwnedMasks(_layers);
                return;
            }

            DestroyTopologyPlayables(_graph, _layers, _topMixer);
            DisposeSoftMaskBuffers(_layers);
        }

        private readonly struct GraphBuildResult
        {
            public readonly PlayableGraph Graph;
            public readonly AnimationLayerMixerPlayable TopMixer;
            public readonly Layer[] Layers;

            public GraphBuildResult(
                PlayableGraph graph,
                AnimationLayerMixerPlayable topMixer,
                Layer[] layers)
            {
                Graph = graph;
                TopMixer = topMixer;
                Layers = layers;
            }
        }

        private void BumpGraphId()
        {
            _graphId++;
            if (_graphId == 0)
            {
                _graphId = 1;
            }
        }

        /// <summary>Starts or replaces a playback. Native work happens at <see cref="Commit"/>.</summary>
        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
        {
            return BeginPlaybackCore(request, default, false);
        }

        /// <summary>
        /// Starts or replaces a playback and ramps its weight from the current value to
        /// <see cref="AnimationFade.TargetWeight"/>. When a fade is supplied, the request's weight is ignored.
        /// </summary>
        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request, in AnimationFade fade)
        {
            return BeginPlaybackCore(request, fade, true);
        }

        /// <summary>Starts one playback from a reusable transition intent.</summary>
        public AnimationPlaybackResult BeginPlayback(
            int instanceId,
            int playbackChannel,
            int layer,
            in AnimationClipTransition transition,
            double localTime = 0d,
            float weight = 1f,
            int clipChannel = 0)
        {
            AnimationClipRequest request = transition.CreateRequest(
                instanceId,
                playbackChannel,
                layer,
                localTime,
                weight,
                clipChannel);
            return BeginPlaybackCore(request, transition.Fade, transition.HasFade);
        }

        private AnimationPlaybackResult BeginPlaybackCore(
            in AnimationClipRequest request,
            in AnimationFade fade,
            bool hasFade)
        {
            if (!_initialized)
            {
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.NotInitialized,
                    AnimationPlaybackHandle.Invalid);
            }

            if (request.Clip == null)
            {
                Warn("BeginPlayback rejected: clip is null.");
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.InvalidClip,
                    AnimationPlaybackHandle.Invalid);
            }

#if DEBUG
            ValidateClipForAnimator(request.Clip);
#endif

            int layerIndex = ResolveLayer(request.Layer);
            if (layerIndex < 0)
            {
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.LayerOutOfRange,
                    AnimationPlaybackHandle.Invalid);
            }

            ref Layer layer = ref _layers[layerIndex];

            if (layer.HasExternalSource)
            {
                Warn("BeginPlayback rejected: layer is owned by an external source.");
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.ExternallySourced,
                    AnimationPlaybackHandle.Invalid);
            }

            int slot = FindPlayback(ref layer, request.InstanceId, request.PlaybackChannel, request.ClipChannel);
            bool isNew = slot < 0;
            if (isNew)
            {
                slot = FindFreeSlot(ref layer);
            }

            if (slot < 0)
            {
                _droppedPlaybacks++;
                Warn("BeginPlayback dropped: layer playback capacity exhausted.");
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.CapacityExceeded,
                    AnimationPlaybackHandle.Invalid);
            }

            ref Playback playback = ref layer.Playbacks[slot];
            uint generation = layer.Generations[slot];

            if (isNew)
            {
                generation = AnimationPlaybackGeneration.Next(generation, out bool wrapped);
                layer.Generations[slot] = generation;
                if (wrapped)
                {
                    // A generation wrap invalidates every outstanding handle.
                    BumpGraphId();
                }

                playback.Flags |= PlaybackInUse;
                layer.ActiveMask |= (byte)(1 << slot);
                layer.ActivePlaybacks++;
                _activePlaybacks++;
                AnimationRuntimeRegistry.OnPlaybackCountChanged(1);
                if (_activePlaybacks > _peakPlaybacks)
                {
                    _peakPlaybacks = _activePlaybacks;
                }
            }

            CancelTransition(ref layer, ref playback, slot);

            playback.InstanceId = request.InstanceId;
            playback.PlaybackChannel = request.PlaybackChannel;
            playback.ClipChannel = (byte)request.ClipChannel;
            playback.Clip = request.Clip;
            double clipLength = request.Clip.length;
            double logicalLength = request.Range.GetLogicalLength(clipLength);
            playback.Length = logicalLength > float.MaxValue ? float.MaxValue : (float)logicalLength;
            playback.Time = ClampTime(request.LocalTime, playback.Length);
            playback.Weight = hasFade ? (isNew ? 0f : playback.Weight) : request.Weight;
            playback.Flags |= PlaybackTimeDirty;
            playback.Flags &= unchecked((byte)~PlaybackPendingRelease);

            ref PlaybackClock clock = ref layer.Clocks[slot];
            clock.StartLocalTime = playback.Time;
            clock.StartTick = double.NaN;
            clock.Speed = request.Speed;
            clock.Loop = (byte)((byte)request.Loop & ClockLoopMask);
            SetRange(ref clock, layerIndex, slot, request.Range);
            SetClockTimeMode(ref clock, ResolveTimeMode(request.TimeMode));
            SetRootMotionPolicy(
                layerIndex,
                slot,
                ref clock,
                request.RootMotionPolicy.IsExternal
                ? layer.RootMotionPolicy
                : request.RootMotionPolicy);
            layer.Transitions[slot].AppliedTime = -1d;
            layer.Transitions[slot].ExitLastNormalized = 0f;

            if (request.HoldLastFrame && playback.Length > AnimationRuntimeLimits.MinClipLength)
            {
                playback.Time = playback.Length;
                clock.StartLocalTime = playback.Time;
                clock.StartTick = double.NaN;
                clock.Speed = 0f;
            }

            if (hasFade)
            {
                StartTransition(ref layer, ref playback, layerIndex, slot, fade, false);
            }

            _dirty = true;
            return new AnimationPlaybackResult(
                AnimationOperationStatus.Success,
                new AnimationPlaybackHandle(_graphId, layerIndex, slot, generation));
        }

        /// <summary>
        /// Updates an existing playback. In <see cref="AnimationTimePolicy.External"/> the request carries the new
        /// absolute time; in <see cref="AnimationTimePolicy.TickDriven"/> time comes from ticks and this method
        /// only applies weight/speed/loop. <c>Clip</c> is never changed here; use <see cref="BeginPlayback"/>.
        /// </summary>
        public AnimationOperationStatus UpdatePlayback(in AnimationClipRequest request)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            int layerIndex = ResolveLayer(request.Layer);
            if (layerIndex < 0)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, request.InstanceId, request.PlaybackChannel, request.ClipChannel);
            if (slot < 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            if ((playback.Flags & PlaybackInUse) == 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            if (request.Clip != null && !ReferenceEquals(request.Clip, playback.Clip))
            {
                if (!_warnedClipMismatch
                    && _diagnostics.IsEnabled(AnimationDiagnosticLevel.Warning))
                {
                    _warnedClipMismatch = true;
                    Warn("UpdatePlayback cannot change the clip of a live playback; use BeginPlayback for the same "
                        + "key to replace the clip.");
                }

                return AnimationOperationStatus.InvalidClip;
            }

            ref PlaybackClock clock = ref layer.Clocks[slot];
            if (request.Range.PackedValue != GetRange(in clock).PackedValue)
            {
                return AnimationOperationStatus.RangeMismatch;
            }

            bool changed = false;

            AnimationPlaybackTimeMode previousMode = IsTickDriven(clock.Loop)
                ? AnimationPlaybackTimeMode.TickDriven
                : AnimationPlaybackTimeMode.External;
            AnimationPlaybackTimeMode effectiveMode = ResolveTimeMode(request.TimeMode);
            bool modeChanged = previousMode != effectiveMode;
            if (modeChanged)
            {
                SetClockTimeMode(ref clock, effectiveMode);

                // A TickDriven slot anchors its pose on the first commit after the switch. An External slot
                // immediately adopts the request's explicit local time.
                clock.StartLocalTime = playback.Time;
                clock.StartTick = double.NaN;
                layer.Transitions[slot].Seeked = 1;
                changed = true;
            }

            AnimationRootMotionPolicy effectiveRootMotionPolicy = request.RootMotionPolicy.IsExternal
                ? layer.RootMotionPolicy
                : request.RootMotionPolicy;
            AnimationRootMotionPolicy currentRootMotionPolicy = GetRootMotionPolicy(in clock);
            if (!RootMotionPolicyEquals(in currentRootMotionPolicy, in effectiveRootMotionPolicy))
            {
                SetRootMotionPolicy(layerIndex, slot, ref clock, effectiveRootMotionPolicy);
                changed = true;
            }

            if (effectiveMode == AnimationPlaybackTimeMode.External)
            {
                double time = ClampTime(request.LocalTime, playback.Length);
                if (playback.Time != time)
                {
                    playback.Time = time;
                    playback.Flags |= PlaybackTimeDirty;
                    layer.Transitions[slot].Seeked = 1;
                    changed = true;
                }
            }

            if (clock.Speed != request.Speed)
            {
                clock.Speed = request.Speed;
                changed |= effectiveMode == AnimationPlaybackTimeMode.TickDriven;
            }

            byte loop = (byte)((byte)request.Loop & ClockLoopMask);
            if ((clock.Loop & ClockLoopMask) != loop)
            {
                clock.Loop = (byte)((clock.Loop & ~ClockLoopMask) | loop);
                changed = true;
            }

            if (playback.Weight != request.Weight)
            {
                if ((playback.Flags & PlaybackFadeInProgress) != 0)
                {
                    if (!_warnedWeightConflict)
                    {
                        _warnedWeightConflict = true;
                        Warn("UpdatePlayback weight ignored while a fade is active; the fade owns the weight "
                            + "until it completes. This warning is reported once per graph.");
                    }
                }
                else
                {
                    playback.Weight = request.Weight;
                    if ((playback.Flags & PlaybackFadeRewindable) != 0)
                    {
                        playback.Flags &= unchecked((byte)~PlaybackFadeRewindable);
                        ClearFadeRamp(ref layer.Transitions[slot]);
                    }

                    changed = true;
                }
            }

            if (changed)
            {
                _dirty = true;
            }

            return AnimationOperationStatus.Success;
        }

        /// <summary>Moves a live playback to an explicit local time.</summary>
        public AnimationOperationStatus SeekPlayback(in AnimationPlaybackKey key, double localTime)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot < 0 || (layer.Playbacks[slot].Flags & PlaybackInUse) == 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            ref PlaybackClock clock = ref layer.Clocks[slot];
            playback.Time = ClampTime(localTime, playback.Length);
            playback.Flags |= PlaybackTimeDirty;
            layer.Transitions[slot].Seeked = 1;
            clock.StartLocalTime = playback.Time;
            clock.StartTick = double.NaN;
            _dirty = true;
            return AnimationOperationStatus.Success;
        }

        /// <summary>
        /// Ramps a live playback from its current weight to <see cref="AnimationFade.TargetWeight"/>. While the ramp
        /// is in progress, <see cref="UpdatePlayback"/> cannot change the weight. After completion the ramp can be
        /// rewound until a direct weight update supersedes it.
        /// </summary>
        public AnimationOperationStatus FadePlayback(in AnimationPlaybackKey key, in AnimationFade fade)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot < 0 || (layer.Playbacks[slot].Flags & PlaybackInUse) == 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            StartTransition(ref layer, ref playback, layerIndex, slot, fade, false);
            _dirty = true;
            return AnimationOperationStatus.Success;
        }

        /// <summary>
        /// Enables or disables clip-local event dispatch. Turn it off when a timeline (Choreography) owns events,
        /// otherwise both layers would dispatch the same marker.
        /// </summary>
        public bool DispatchClipEvents
        {
            get => _dispatchClipEvents;
            set => _dispatchClipEvents = value;
        }

        /// <summary>Registers the clip-event receiver. One sink per graph; pass null to detach.</summary>
        public void SetClipEventSink(IAnimationClipEventSink sink)
        {
            _clipEventSink = sink;
        }

        /// <summary>
        /// Converts and stably sorts a clip's markers before playback. The caller owns the clip lifetime while this
        /// graph retains the cached event data.
        /// </summary>
        public bool PrewarmClipEvents(AnimationClip clip)
        {
            if (!_initialized || clip == null)
            {
                return false;
            }

            GetClipEvents(clip);
            return true;
        }

        /// <summary>
        /// Creates native clip playables in inactive slot caches of one layer. This is a cold lifecycle operation:
        /// it does not connect nodes, alter pose state or load assets. The caller must keep the clip alive for as
        /// long as the cache can retain it. Returns the number of inactive cache slots prepared.
        /// </summary>
        public int PrewarmPlayables(AnimationClip clip, int layerIndex, int count = 1)
        {
            if (!_initialized || clip == null || layerIndex < 0 || layerIndex >= _layerCount || count <= 0)
            {
                return 0;
            }

            ref Layer layer = ref _layers[layerIndex];
            if (layer.HasExternalSource)
            {
                return 0;
            }

            int wanted = count < layer.Capacity ? count : layer.Capacity;
            int prepared = 0;
            for (int slot = 0; slot < layer.Capacity && prepared < wanted; slot++)
            {
                if ((layer.Playbacks[slot].Flags & PlaybackInUse) != 0)
                {
                    continue;
                }

                if (ReferenceEquals(layer.CachedClips[slot], clip) && layer.CachedPlayables[slot].IsValid())
                {
                    prepared++;
                    continue;
                }

                if (layer.CachedPlayables[slot].IsValid())
                {
                    _graph.DestroyPlayable(layer.CachedPlayables[slot]);
                }

                AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(_graph, clip);
                clipPlayable.SetSpeed(0d);
                clipPlayable.SetApplyFootIK(layer.ApplyFootIK);
                clipPlayable.SetApplyPlayableIK(layer.ApplyPlayableIK);
                layer.CachedPlayables[slot] = clipPlayable;
                layer.CachedClips[slot] = clip;
                _recreatedPlayables++;
                prepared++;
            }

            return prepared;
        }

        /// <summary>
        /// Destroys native Playables retained by inactive slot caches, including dormant nodes left by
        /// <see cref="StopAll"/>. Active playback nodes and their state are preserved.
        /// </summary>
        /// <remarks>
        /// Call this after playback has stopped and before releasing AssetManagement leases that back the cached
        /// clips. Work is bounded by the fixed layer and slot topology. Returns the number of native Playables
        /// destroyed.
        /// </remarks>
        public int ClearCachedPlayables()
        {
            if (!_initialized)
            {
                return 0;
            }

            int destroyed = 0;
            bool graphValid = _graph.IsValid();
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                ref Layer layer = ref _layers[layerIndex];
                for (int slot = 0; slot < layer.Capacity; slot++)
                {
                    ref Playback playback = ref layer.Playbacks[slot];
                    if ((playback.Flags & PlaybackInUse) == 0)
                    {
                        if ((playback.Flags & PlaybackConnected) != 0)
                        {
                            if (layer.Mixer.IsValid())
                            {
                                layer.Mixer.SetInputWeight(slot, 0f);
                                layer.Mixer.DisconnectInput(slot);
                                _nativeWrites += 2;
                            }

                            playback.Flags &= unchecked((byte)~PlaybackConnected);
                        }

                        if (playback.Playable.IsValid())
                        {
                            if (graphValid)
                            {
                                _graph.DestroyPlayable(playback.Playable);
                                destroyed++;
                            }

                            playback.Playable = default;
                        }

                        playback.BoundClip = null;
                    }

                    if (layer.CachedPlayables[slot].IsValid())
                    {
                        if (graphValid)
                        {
                            _graph.DestroyPlayable(layer.CachedPlayables[slot]);
                            destroyed++;
                        }

                        layer.CachedPlayables[slot] = default;
                    }

                    layer.CachedClips[slot] = null;
                }
            }

            return destroyed;
        }

        /// <summary>Arms a normalized exit point for a live playback. Fires once at the next crossing.</summary>
        public bool SetExitTime(in AnimationPlaybackKey key, in AnimationExitTime exit)
        {
            if (!_initialized)
            {
                return false;
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return false;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot < 0 || (layer.Playbacks[slot].Flags & PlaybackInUse) == 0)
            {
                return false;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            ref PlaybackTransition transition = ref layer.Transitions[slot];
            transition.ExitNormalized = exit.NormalizedTime;
            transition.ExitFlags = (byte)(ExitArmed
                | (exit.Mode == AnimationExitMode.EveryCrossing ? ExitEveryCrossing : 0));
            transition.ExitLastNormalized = NormalizeTime(playback.Time, playback.Length);
            _dirty = true;
            return true;
        }

        /// <summary>Removes the exit point currently assigned to the playback.</summary>
        public void ClearExitTime(in AnimationPlaybackKey key)
        {
            if (!_initialized)
            {
                return;
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot >= 0)
            {
                layer.Transitions[slot].ExitFlags = 0;
                _dirty = true;
            }
        }

        /// <summary>Requests a playback to stop. The slot is released at the next commit.</summary>
        public AnimationOperationStatus EndPlayback(in AnimationPlaybackKey key)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot < 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            if ((playback.Flags & PlaybackInUse) == 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            CancelTransition(ref layer, ref playback, slot);
            playback.Flags |= PlaybackPendingRelease;
            playback.Weight = 0f;
            _hasPendingRelease = true;
            _dirty = true;
            return AnimationOperationStatus.Success;
        }

        /// <summary>
        /// Fades a playback out and releases its slot after the ramp completes. A zero duration behaves like
        /// <see cref="EndPlayback(in AnimationPlaybackKey)"/>.
        /// </summary>
        public AnimationOperationStatus EndPlayback(in AnimationPlaybackKey key, in AnimationFade fade)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            if (fade.Duration <= 0f)
            {
                return EndPlayback(key);
            }

            int layerIndex = ResolveLayer(key.Layer);
            if (layerIndex < 0)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            ref Layer layer = ref _layers[layerIndex];
            int slot = FindPlayback(ref layer, key.InstanceId, key.PlaybackChannel, key.ClipChannel);
            if (slot < 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            ref Playback playback = ref layer.Playbacks[slot];
            if ((playback.Flags & PlaybackInUse) == 0 || (playback.Flags & PlaybackPendingRelease) != 0)
            {
                return AnimationOperationStatus.StaleHandle;
            }

            StartTransition(ref layer, ref playback, layerIndex, slot, fade, true);
            _dirty = true;
            return AnimationOperationStatus.Success;
        }

        /// <summary>Releases every playback and external source. The graph stays alive and reusable.</summary>
        public void StopAll()
        {
            if (!_initialized)
            {
                return;
            }

            StopAllInternal(false);
            _dirty = true;
        }

        private void StopAllInternal(bool destroyPlaybacks)
        {
            for (int i = 0; i < _layerCount; i++)
            {
                ref Layer layer = ref _layers[i];

                for (int slot = 0; slot < layer.Capacity; slot++)
                {
                    ref Playback playback = ref layer.Playbacks[slot];
                    ReleasePlayback(ref layer, ref playback, slot, destroyPlaybacks);
                }

                if (layer.ExternalConnected)
                {
                    layer.Mixer.DisconnectInput(layer.Capacity);
                    layer.ExternalConnected = false;
                }

                layer.HasExternalSource = false;
                layer.ExternalSource = default;
                layer.ExternalWeight = 1f;
                layer.AppliedExternalWeight = -1f;
                layer.ActivePlaybacks = 0;

                if (layer.Mixer.IsValid())
                {
                    layer.Mixer.SetInputWeight(layer.Capacity, 0f);
                }
            }

            _activePlaybacks = 0;
            _clockDrivenPlaybackCount = 0;
            _hasPendingRelease = false;
        }

        /// <summary>Applies pending changes and evaluates an owned graph when dirty.</summary>
        /// <remarks>
        /// A successfully committed <see cref="AnimationTick.StepIndex"/> is idempotent. If an exception escapes,
        /// the step remains retryable. External-source layers always evaluate.
        /// </remarks>
        public void Commit(in AnimationTick tick)
        {
            Commit(in tick, _ownsGraph);
        }

        /// <summary>Applies changes and optionally evaluates the graph; borrowed trees leave evaluation to the host.</summary>
        internal void Commit(in AnimationTick tick, bool evaluateGraph)
        {
            if (!_initialized)
            {
                return;
            }

            if (_dispatchingEvents)
            {
                if (!_warnedReentrantCommit)
                {
                    _warnedReentrantCommit = true;
                    Warn("Commit was called from an event handler and was ignored. Event handlers must not re-enter Commit.");
                }

                return;
            }

            if (tick.IsValid && tick.StepIndex == _lastStepIndex)
            {
                return;
            }

            _commits++;
            double transitionTime = tick.TransitionTime;
            bool transitionClockMoved = transitionTime != _lastTransitionTime;
            bool transitionClockRewound =
                !double.IsNaN(_lastTransitionTime) && transitionTime < _lastTransitionTime;

#if DEBUG
            if ((_commits % LivenessCheckInterval) == 0)
            {
                CheckClipLiveness();
            }
#endif

            bool fadeClockRequiresEvaluation = false;
            if (transitionClockMoved)
            {
                byte fadeState = GetFadeState();
                fadeClockRequiresEvaluation =
                    (fadeState & FadeInProgressBit) != 0
                    || (transitionClockRewound && (fadeState & FadeRewindableBit) != 0);
            }

            if (!_dirty && !HasExternalSource() && !ClockDrivenPlaybacksPending()
                && !fadeClockRequiresEvaluation && !_hasPendingRelease)
            {
                MarkStepCommitted(in tick);
                return;
            }

            CommitMarker.Begin();
            try
            {
                var rootMotionAccumulator = default(RootMotionAccumulator);
                for (int i = 0; i < _layerCount; i++)
                {
                    ApplyLayer(
                        i,
                        tick.ClipTime,
                        tick.IsBackward,
                        tick.TransitionTime,
                        ref rootMotionAccumulator);
                }
                _rootMotionFilter = rootMotionAccumulator.Build();

                _dirty = false;
                _lastTransitionTime = transitionTime;
                if (evaluateGraph)
                {
                    _graph.Evaluate(0f);
                    _evaluations++;
                }
                if (_hasPendingRelease)
                {
                    _hasPendingRelease = HasPendingRelease();
                }
            }
            finally
            {
                CommitMarker.End();
            }

            _dispatchingEvents = true;
            try
            {
                if (tick.SuppressEvents)
                {
                    DiscardPendingEvents();
                }
                else
                {
                    DrainClipEvents();
                    DrainTransitionEvents();
                }
            }
            finally
            {
                _dispatchingEvents = false;
            }

            MarkStepCommitted(in tick);
        }

        private void MarkStepCommitted(in AnimationTick tick)
        {
            if (!tick.IsValid)
            {
                return;
            }

            _lastStepIndex = tick.StepIndex;
            _lastTickTime = tick.ClipTime;
        }

        /// <summary>Drops queued events without invoking any sink.</summary>
        private void DiscardPendingEvents()
        {
            _pendingClipEventCount = 0;
            _hasPendingTransitions = false;
            Array.Clear(_pendingTransitions, 0, _pendingTransitions.Length);
        }

        private bool HasExternalSource()
        {
            for (int i = 0; i < _layerCount; i++)
            {
                if (_layers[i].HasExternalSource)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Returns which fade roles are live without allocating or rescanning slots.</summary>
        private byte GetFadeState()
        {
            byte state = 0;
            for (int i = 0; i < _layerCount; i++)
            {
                ref Layer layer = ref _layers[i];
                state |= layer.LayerFadeFlags;

                byte remaining = layer.ActiveMask;
                while (remaining != 0)
                {
                    int slot = LowestSetBit(remaining);
                    remaining &= (byte)(remaining - 1);
                    byte flags = layer.Playbacks[slot].Flags;
                    if ((flags & PlaybackFadeInProgress) != 0)
                    {
                        state |= FadeInProgressBit;
                    }

                    if ((flags & PlaybackFadeRewindable) != 0)
                    {
                        state |= FadeRewindableBit;
                    }
                }

                if (state == FadeStateMask)
                {
                    break;
                }
            }

            return state;
        }

        private bool HasPendingRelease()
        {
            for (int i = 0; i < _layerCount; i++)
            {
                ref Layer layer = ref _layers[i];
                byte remaining = layer.ActiveMask;
                while (remaining != 0)
                {
                    int slot = LowestSetBit(remaining);
                    remaining &= (byte)(remaining - 1);
                    if ((layer.Playbacks[slot].Flags & PlaybackPendingRelease) != 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// A tick-driven playback advances its own clock, so consecutive commits are real changes even when no
        /// request was issued. External-policy graphs only reach this check when nothing is dirty.
        /// </summary>
        private bool ClockDrivenPlaybacksPending()
        {
            return _clockDrivenPlaybackCount > 0;
        }

        private AnimationPlaybackTimeMode ResolveTimeMode(AnimationPlaybackTimeMode requested)
        {
            if (requested == AnimationPlaybackTimeMode.External
                || requested == AnimationPlaybackTimeMode.TickDriven)
            {
                return requested;
            }

            return _timePolicy == AnimationTimePolicy.TickDriven
                ? AnimationPlaybackTimeMode.TickDriven
                : AnimationPlaybackTimeMode.External;
        }

        private void SetClockTimeMode(ref PlaybackClock clock, AnimationPlaybackTimeMode mode)
        {
            bool wasTickDriven = IsTickDriven(clock.Loop);
            bool isTickDriven = mode == AnimationPlaybackTimeMode.TickDriven;
            clock.Loop = (byte)((clock.Loop & ~ClockTickDrivenBit)
                | (isTickDriven ? ClockTickDrivenBit : 0));

            if (wasTickDriven != isTickDriven)
            {
                _clockDrivenPlaybackCount += isTickDriven ? 1 : -1;
            }
        }

        private static bool IsTickDriven(byte clockFlags)
        {
            return (clockFlags & ClockTickDrivenBit) != 0;
        }

        private void EnsureRootMotionPolicyStorage()
        {
            if (_rootMotionPolicies == null && _slotCapacity > 0)
            {
                _rootMotionPolicies = new AnimationRootMotionPolicy[_slotCapacity];
            }
        }

        private void EnsureRangeStorage()
        {
            if (_rangeStates == null && _slotCapacity > 0)
            {
                _rangeStates = new PlaybackRangeState[_slotCapacity];
            }
        }

        private void SetRootMotionPolicy(
            int layerIndex,
            int slot,
            ref PlaybackClock clock,
            in AnimationRootMotionPolicy policy)
        {
            if (policy.IsExternal)
            {
                clock.RootMotionPolicySlot = NoRootMotionPolicy;
                return;
            }

            EnsureRootMotionPolicyStorage();
            int policySlot = SlotBase(layerIndex) + slot;
            _rootMotionPolicies[policySlot] = policy;
            clock.RootMotionPolicySlot = (byte)policySlot;
        }

        private AnimationRootMotionPolicy GetRootMotionPolicy(in PlaybackClock clock)
        {
            byte policySlot = clock.RootMotionPolicySlot;
            return _rootMotionPolicies != null && policySlot != NoRootMotionPolicy
                ? _rootMotionPolicies[policySlot]
                : default;
        }

        private int SlotBase(int layerIndex)
        {
            int slotIndex = 0;
            for (int i = 0; i < layerIndex; i++)
            {
                slotIndex += _layers[i].Capacity;
            }

            return slotIndex;
        }

        private void SetRange(ref PlaybackClock clock, int layerIndex, int slot, in AnimationClipRange range)
        {
            if (range.IsFull)
            {
                clock.RangeSlot = NoRange;
                return;
            }

            EnsureRangeStorage();
            int rangeSlot = SlotBase(layerIndex) + slot;
            _rangeStates[rangeSlot] = new PlaybackRangeState
            {
                Range = range,
                EventStart = -1,
                EventCount = 0
            };
            clock.RangeSlot = (byte)rangeSlot;
        }

        private AnimationClipRange GetRange(in PlaybackClock clock)
        {
            byte rangeSlot = clock.RangeSlot;
            return _rangeStates != null && rangeSlot != NoRange
                ? _rangeStates[rangeSlot].Range
                : default;
        }

        private static bool RootMotionPolicyEquals(
            in AnimationRootMotionPolicy left,
            in AnimationRootMotionPolicy right)
        {
            return left.Mode == right.Mode
                && left.Axes == right.Axes
                && left.PositionScale == right.PositionScale
                && left.RotationScale == right.RotationScale
                && left.StartNormalized == right.StartNormalized
                && left.EndNormalized == right.EndNormalized;
        }

        private void ApplyLayer(
            int layerIndex,
            double tickTime,
            bool backward,
            double transitionTime,
            ref RootMotionAccumulator rootMotionAccumulator)
        {
            ref Layer layer = ref _layers[layerIndex];

            // Snapshot the mask: a pending release removes its own bit during this loop.
            byte remaining = layer.ActiveMask;
            while (remaining != 0)
            {
                int slot = LowestSetBit(remaining);
                remaining &= (byte)(remaining - 1);

                ref Playback playback = ref layer.Playbacks[slot];

                if ((playback.Flags & PlaybackPendingRelease) != 0)
                {
                    ReleasePlayback(ref layer, ref playback, slot, false);
                    continue;
                }

                if ((playback.Flags & PlaybackInUse) == 0)
                {
                    continue;
                }

                bool wasConnected = (playback.Flags & PlaybackConnected) != 0;
                EnsurePlayable(ref layer, ref playback, slot);

                if ((playback.Flags & PlaybackConnected) == 0)
                {
                    continue;
                }

                if (!wasConnected)
                {
                    playback.Flags |= PlaybackTimeDirty;
                }

                double unwrapped = 0d;
                ref PlaybackClock clock = ref layer.Clocks[slot];
                bool clockDriven = IsTickDriven(clock.Loop);

                if (clockDriven)
                {
                    // Anchor on the first commit that sees this playback, and re-anchor on a host
                    // rewind so the pose stays where it is. Both make (tickTime - StartTick) zero.
                    if (double.IsNaN(clock.StartTick) || backward)
                    {
                        clock.StartTick = tickTime;
                        if (backward)
                        {
                            clock.StartLocalTime = playback.Time;
                        }
                    }

                    double previousTime = playback.Time;
                    playback.Time = EvaluateClock(ref clock, playback.Length, tickTime, out unwrapped);
                    if (playback.Time != previousTime)
                    {
                        playback.Flags |= PlaybackTimeDirty;
                    }
                }

                // Consumed once per commit by both event channels below.
                ref PlaybackTransition transition = ref layer.Transitions[slot];
                bool seeked = transition.Seeked != 0;
                transition.Seeked = 0;

                SweepWindow window = BuildWindow(clockDriven, ref transition, unwrapped, playback.Length, seeked, backward);

                DispatchClipEventsForPlayback(ref layer, ref playback, layerIndex, slot, seeked, in window);
                CheckExitTime(ref layer, ref playback, layerIndex, slot, seeked, in window);

                transition.LastUnwrapped = unwrapped;

                if ((playback.Flags & PlaybackFadeMask) != 0)
                {
                    AdvanceTransition(ref layer, ref playback, layerIndex, slot, transitionTime);
                }

                if ((playback.Flags & PlaybackTimeDirty) != 0 || transition.AppliedTime != playback.Time)
                {
                    playback.Playable.SetTime(GetRange(in clock).ResolveSourceTime(
                        playback.Time,
                        playback.Clip.length,
                        (AnimationLoopMode)(clock.Loop & ClockLoopMask)));
                    playback.Flags &= unchecked((byte)~PlaybackTimeDirty);
                    _nativeWrites++;
                }

                transition.AppliedTime = playback.Time;

                if (Math.Abs(playback.Weight - playback.AppliedWeight) > AnimationRuntimeLimits.WeightEpsilon)
                {
                    layer.Mixer.SetInputWeight(slot, playback.Weight);
                    playback.AppliedWeight = playback.Weight;
                    _nativeWrites++;
                }

                AnimationRootMotionPolicy rootMotionPolicy = GetRootMotionPolicy(in clock);
                if (!rootMotionPolicy.IsExternal
                    && rootMotionPolicy.ContainsNormalized(NormalizeTime(playback.Time, playback.Length)))
                {
                    rootMotionAccumulator.Add(in rootMotionPolicy, playback.Weight * layer.Weight);
                }
            }

            if ((layer.LayerFadeFlags & FadeStateMask) != 0)
            {
                AdvanceLayerFade(ref layer, transitionTime);
            }

            if (layer.HasExternalSource)
            {
                // Drop the binding if the host destroyed its blend node without clearing the layer.
                if (!layer.ExternalSource.IsValid())
                {
                    layer.HasExternalSource = false;
                    layer.ExternalConnected = false;
                    layer.ExternalSource = default;
                    layer.ExternalWeight = 1f;
                    layer.AppliedExternalWeight = -1f;
                }
                else if (layer.ExternalConnected)
                {
                    if (Math.Abs(layer.ExternalWeight - layer.AppliedExternalWeight) > AnimationRuntimeLimits.WeightEpsilon)
                    {
                        layer.Mixer.SetInputWeight(layer.Capacity, layer.ExternalWeight);
                        layer.AppliedExternalWeight = layer.ExternalWeight;
                        _nativeWrites++;
                    }
                }
            }

            if (Math.Abs(layer.Weight - layer.AppliedWeight) > AnimationRuntimeLimits.WeightEpsilon)
            {
                if (layer.PortMixer.IsValid())
                {
                    layer.PortMixer.SetInputWeight(layerIndex == 0 ? 0 : 1, layer.Weight);
                }
                else
                {
                    _topMixer.SetInputWeight(layerIndex, layer.Weight);
                }

                layer.AppliedWeight = layer.Weight;
                _nativeWrites++;
            }
        }

        /// <summary>Folds the absolute tick clock into clip-local seconds.</summary>
        private static double EvaluateClock(ref PlaybackClock clock, float length, double tickTime, out double unwrapped)
        {
            unwrapped = 0d;

            if (length <= AnimationRuntimeLimits.MinClipLength)
            {
                return 0d;
            }

            if (!AnimationClockMath.TryUnwrapped(
                    clock.StartLocalTime, clock.StartTick, tickTime, clock.Speed, out double computed))
            {
                // Two finite inputs can still overflow when multiplied. Hold the last finite anchor.
                unwrapped = AnimationClockMath.ClampFinite(clock.StartLocalTime, length);
                return unwrapped;
            }

            unwrapped = computed;
            return FoldTime(computed, length, (byte)(clock.Loop & ClockLoopMask));
        }

        /// <summary>Builds the sweep window from the unfolded clock and the previous commit's reading.</summary>
        private static SweepWindow BuildWindow(
            bool clockDriven, ref PlaybackTransition transition, double unwrapped, float length, bool seeked,
            bool rewind)
        {
            if (!clockDriven || seeked || rewind || transition.AppliedTime < 0d
                || length <= AnimationRuntimeLimits.MinClipLength
                || !AnimationClockMath.IsFinite(unwrapped)
                || !AnimationClockMath.IsFinite(transition.LastUnwrapped))
            {
                return new SweepWindow(false, 0d, 0d);
            }

            return new SweepWindow(true, transition.LastUnwrapped, unwrapped);
        }

        private void EnsurePlayable(ref Layer layer, ref Playback playback, int slot)
        {
            if (playback.Playable.IsValid() && ReferenceEquals(playback.BoundClip, playback.Clip))
            {
                if ((playback.Flags & PlaybackConnected) == 0)
                {
                    Connect(ref layer, ref playback, slot);
                }

                return;
            }

            if ((playback.Flags & PlaybackConnected) != 0)
            {
                layer.Mixer.DisconnectInput(slot);
                playback.Flags &= unchecked((byte)~PlaybackConnected);
            }

            // Reuse the native node when switching back to the clip used last commit.
            if (playback.Clip != null
                && ReferenceEquals(layer.CachedClips[slot], playback.Clip)
                && layer.CachedPlayables[slot].IsValid())
            {
                Playable previous = playback.Playable;
                AnimationClip previousClip = playback.BoundClip;

                playback.Playable = layer.CachedPlayables[slot];
                playback.BoundClip = layer.CachedClips[slot];
                playback.AppliedWeight = 0f;

                layer.CachedPlayables[slot] = previous;
                layer.CachedClips[slot] = previousClip;

                Connect(ref layer, ref playback, slot);
                _reusedPlayables++;
                return;
            }

            if (layer.CachedPlayables[slot].IsValid())
            {
                if (_graph.IsValid())
                {
                    _graph.DestroyPlayable(layer.CachedPlayables[slot]);
                }

                layer.CachedPlayables[slot] = default;
                layer.CachedClips[slot] = null;
            }

            layer.CachedPlayables[slot] = playback.Playable;
            layer.CachedClips[slot] = playback.BoundClip;
            playback.Playable = default;
            playback.BoundClip = null;

            if (playback.Clip == null)
            {
                return;
            }

            AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(_graph, playback.Clip);
            clipPlayable.SetSpeed(0d);
            clipPlayable.SetApplyFootIK(layer.ApplyFootIK);
            clipPlayable.SetApplyPlayableIK(layer.ApplyPlayableIK);

            playback.Playable = clipPlayable;
            playback.BoundClip = playback.Clip;
            playback.AppliedWeight = 0f;
            _recreatedPlayables++;
            Connect(ref layer, ref playback, slot);
        }

        private void Connect(ref Layer layer, ref Playback playback, int slot)
        {
            layer.Mixer.ConnectInput(slot, playback.Playable, 0);
            layer.Mixer.SetInputWeight(slot, 0f);
            playback.AppliedWeight = 0f;
            playback.Flags |= PlaybackConnected;
            _nativeWrites += 2;
        }

        private void ReleasePlayback(ref Layer layer, ref Playback playback, int slot, bool destroy)
        {
            if ((playback.Flags & PlaybackConnected) != 0)
            {
                if (layer.Mixer.IsValid())
                {
                    layer.Mixer.SetInputWeight(slot, 0f);
                    layer.Mixer.DisconnectInput(slot);
                }

                playback.Flags &= unchecked((byte)~PlaybackConnected);
            }

            if (destroy)
            {
                if (playback.Playable.IsValid() && _graph.IsValid())
                {
                    _graph.DestroyPlayable(playback.Playable);
                }

                playback.Playable = default;
                playback.BoundClip = null;

                if (layer.CachedPlayables[slot].IsValid() && _graph.IsValid())
                {
                    _graph.DestroyPlayable(layer.CachedPlayables[slot]);
                }

                layer.CachedPlayables[slot] = default;
                layer.CachedClips[slot] = null;
            }

            bool wasInUse = (playback.Flags & PlaybackInUse) != 0;
            playback.Flags &= unchecked((byte)~(
                PlaybackInUse | PlaybackPendingRelease | PlaybackFadeMask | PlaybackReleaseAfterFade | PlaybackTimeDirty));
            layer.Transitions[slot] = default;
            playback.InstanceId = 0;
            playback.PlaybackChannel = 0;
            playback.ClipChannel = 0;
            playback.Clip = null;
            playback.Weight = 0f;
            playback.AppliedWeight = 0f;
            playback.Time = 0d;
            bool wasClockDriven = IsTickDriven(layer.Clocks[slot].Loop);
            layer.Clocks[slot] = default;

            // Keep the bit mask authoritative even when this slot was already free.
            layer.ActiveMask &= unchecked((byte)~(1 << slot));

            if (wasInUse)
            {
                if (wasClockDriven && _clockDrivenPlaybackCount > 0)
                {
                    _clockDrivenPlaybackCount--;
                }

                if (layer.ActivePlaybacks > 0)
                {
                    layer.ActivePlaybacks--;
                }

                if (_activePlaybacks > 0)
                {
                    _activePlaybacks--;
                }

                AnimationRuntimeRegistry.OnPlaybackCountChanged(-1);
            }
        }

        private void StartTransition(
            ref Layer layer,
            ref Playback playback,
            int layerIndex,
            int slot,
            in AnimationFade fade,
            bool releaseAfterFade)
        {
            if (fade.IsInstant)
            {
                playback.Flags &= unchecked((byte)~(PlaybackFadeMask | PlaybackReleaseAfterFade));
                playback.Weight = fade.TargetWeight;

                // Reset the ramp only; applied time, the exit point and ClipEvents are preserved.
                ref PlaybackTransition instant = ref layer.Transitions[slot];
                instant.FromWeight = 0f;
                instant.TargetWeight = 0f;
                instant.Duration = 0f;
                instant.FadeAbsoluteStart = 0d;
                instant.FadeFired = 0;
                instant.Easing = 0;

                if (releaseAfterFade)
                {
                    playback.Flags |= PlaybackPendingRelease;
                    _hasPendingRelease = true;
                }

                return;
            }

            ref PlaybackTransition transition = ref layer.Transitions[slot];
            transition.FromWeight = playback.Weight;
            transition.TargetWeight = fade.TargetWeight;
            transition.Duration = fade.Duration;
            transition.FadeAbsoluteStart = fade.AbsoluteStartTime;
            transition.StartTransitionTime = fade.AbsoluteStartTime;
            transition.FadeFired = 0;
            transition.Easing = (byte)fade.Easing;

            playback.Flags &= unchecked((byte)~PlaybackFadeMask);
            playback.Flags |= PlaybackFadeInProgress;
            if (releaseAfterFade)
            {
                playback.Flags |= PlaybackReleaseAfterFade;
            }
            else
            {
                playback.Flags &= unchecked((byte)~PlaybackReleaseAfterFade);
            }
        }

        /// <summary>Computes ramp weight from the absolute transition clock.</summary>
        private void AdvanceTransition(ref Layer layer, ref Playback playback, int layerIndex, int slot,
            double transitionTime)
        {
            ref PlaybackTransition transition = ref layer.Transitions[slot];
            double elapsed = transitionTime - transition.StartTransitionTime;
            float progress = transition.Duration <= 0f ? 1f : (float)(elapsed / transition.Duration);
            if (progress < 0f)
            {
                progress = 0f;
            }
            else if (progress > 1f)
            {
                progress = 1f;
            }

            float eased = AnimationFade.Evaluate((AnimationFadeEasing)transition.Easing, progress);
            playback.Weight = transition.FromWeight + ((transition.TargetWeight - transition.FromWeight) * eased);

            if (progress < 1f)
            {
                playback.Flags &= unchecked((byte)~PlaybackFadeRewindable);
                playback.Flags |= PlaybackFadeInProgress;
                transition.FadeFired = 0;
                return;
            }

            playback.Weight = transition.TargetWeight;
            bool firstCompletion =
                (playback.Flags & PlaybackFadeInProgress) != 0 && transition.FadeFired == 0;
            playback.Flags &= unchecked((byte)~PlaybackFadeInProgress);
            playback.Flags |= PlaybackFadeRewindable;

            if (firstCompletion)
            {
                transition.FadeFired = 1;
                QueueTransitionEvent(layerIndex, slot, AnimationTransitionReason.FadeCompleted);

                bool release = (playback.Flags & PlaybackReleaseAfterFade) != 0;
                playback.Flags &= unchecked((byte)~PlaybackReleaseAfterFade);
                if (release)
                {
                    playback.Flags |= PlaybackPendingRelease;
                    _hasPendingRelease = true;
                }
            }

        }

        private void CancelTransition(ref Layer layer, ref Playback playback, int slot)
        {
            playback.Flags &= unchecked((byte)~(PlaybackFadeMask | PlaybackReleaseAfterFade));
            layer.Transitions[slot] = default;
        }

        private static void ClearFadeRamp(ref PlaybackTransition transition)
        {
            transition.FromWeight = 0f;
            transition.TargetWeight = 0f;
            transition.Duration = 0f;
            transition.StartTransitionTime = 0d;
            transition.FadeAbsoluteStart = 0d;
            transition.FadeFired = 0;
            transition.Easing = 0;
        }

        private void QueueTransitionEvent(int layerIndex, int slot, AnimationTransitionReason reason)
        {
            if (TransitionCompleted == null)
            {
                return;
            }

            // One entry per possible playback, indexed by (layer, slot). Both reasons fit in one byte, so a
            // playback that completes a fade and crosses its exit point in the same commit is never dropped.
            int index = layerIndex * AnimationRuntimeLimits.MaxLayerCapacity + slot;
            ref TransitionEvent entry = ref _pendingTransitions[index];
            entry.Handle = new AnimationPlaybackHandle(
                _graphId, layerIndex, slot, _layers[layerIndex].Generations[slot]);
            entry.Reasons |= reason == AnimationTransitionReason.ExitTime
                ? TransitionExitBit
                : TransitionFadeBit;
            _hasPendingTransitions = true;
        }

        private void DrainTransitionEvents()
        {
            if (!_hasPendingTransitions)
            {
                return;
            }

            _hasPendingTransitions = false;
            Action<AnimationPlaybackHandle, AnimationTransitionReason> handler = TransitionCompleted;

            for (int i = 0; i < _pendingTransitions.Length; i++)
            {
                byte reasons = _pendingTransitions[i].Reasons;
                if (reasons == 0)
                {
                    continue;
                }

                // Clear before invoking: a handler may reuse this slot during dispatch.
                _pendingTransitions[i].Reasons = 0;
                if (handler == null)
                {
                    continue;
                }

                AnimationPlaybackHandle handle = _pendingTransitions[i].Handle;

                // Documented order: clip events, then exit time, then fade completion.
                if ((reasons & TransitionExitBit) != 0)
                {
                    try
                    {
                        handler(handle, AnimationTransitionReason.ExitTime);
                    }
                    catch (Exception exception)
                    {
                        ReportEventSinkException(exception);
                    }
                }

                if ((reasons & TransitionFadeBit) != 0)
                {
                    try
                    {
                        handler(handle, AnimationTransitionReason.FadeCompleted);
                    }
                    catch (Exception exception)
                    {
                        ReportEventSinkException(exception);
                    }
                }
            }
        }

        private void ReportEventSinkException(Exception exception)
        {
            if (_warnedEventSinkError)
            {
                return;
            }

            _warnedEventSinkError = true;
            Error("An event handler threw; the exception was contained and the remaining events were delivered. "
                + exception);
        }

        private static float NormalizeTime(double time, float length)
        {
            if (length <= AnimationRuntimeLimits.MinClipLength)
            {
                return 0f;
            }

            double normalized = time / length;
            return normalized <= 0d ? 0f : (normalized >= 1d ? 1f : (float)normalized);
        }

        private AnimationClipEvent[] GetClipEvents(AnimationClip clip)
        {
            if (_clipEventCache.TryGetValue(clip, out AnimationClipEvent[] cached))
            {
                return cached;
            }

            AnimationEvent[] source = clip.events;
            var result = new AnimationClipEvent[source.Length];
            float length = clip.length;

            for (int i = 0; i < source.Length; i++)
            {
                AnimationEvent sourceEvent = source[i];
                float normalized = length > AnimationRuntimeLimits.MinClipLength
                    ? sourceEvent.time / length
                    : 0f;
                if (normalized < 0f)
                {
                    normalized = 0f;
                }
                else if (normalized > 1f)
                {
                    normalized = 1f;
                }

                result[i] = new AnimationClipEvent(
                    HashEventName(sourceEvent.functionName),
                    normalized,
                    sourceEvent.functionName,
                    sourceEvent.stringParameter,
                    sourceEvent.intParameter,
                    sourceEvent.floatParameter);
            }

            StableSortClipEvents(result);

            _clipEventCache.Add(clip, result);
            return result;
        }

        /// <summary>Stable bottom-up merge sort: O(n log n), contiguous storage, cold path only.</summary>
        private static void StableSortClipEvents(AnimationClipEvent[] events)
        {
            int length = events.Length;
            if (length < 2)
            {
                return;
            }

            var buffer = new AnimationClipEvent[length];
            AnimationClipEvent[] source = events;
            AnimationClipEvent[] target = buffer;

            for (int width = 1; width < length; width *= 2)
            {
                for (int left = 0; left < length; left += width * 2)
                {
                    int middle = left + width < length ? left + width : length;
                    int right = left + (width * 2) < length ? left + (width * 2) : length;
                    int first = left;
                    int second = middle;
                    int write = left;

                    while (first < middle && second < right)
                    {
                        // Keep left-side entries first for equal normalized times.
                        if (source[first].NormalizedTime <= source[second].NormalizedTime)
                        {
                            target[write++] = source[first++];
                        }
                        else
                        {
                            target[write++] = source[second++];
                        }
                    }

                    while (first < middle)
                    {
                        target[write++] = source[first++];
                    }

                    while (second < right)
                    {
                        target[write++] = source[second++];
                    }
                }

                AnimationClipEvent[] swap = source;
                source = target;
                target = swap;
            }

            if (!ReferenceEquals(source, events))
            {
                Array.Copy(source, events, length);
            }
        }

        private static int HashEventName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return 0;
            }

            unchecked
            {
                int hash = 17;
                for (int i = 0; i < name.Length; i++)
                {
                    hash = (hash * 31) + name[i];
                }

                return hash;
            }
        }

        /// <summary>
        /// Reports clip markers crossed since the previous commit. The first commit sweeps [0, current]; a backward
        /// step sweeps the clip tail plus head, unless it came from a host clock write, which sweeps nothing.
        /// </summary>
        private void DispatchClipEventsForPlayback(
            ref Layer layer,
            ref Playback playback,
            int layerIndex,
            int slot,
            bool seeked,
            in SweepWindow window)
        {
            ref PlaybackTransition transition = ref layer.Transitions[slot];

            if (!_dispatchClipEvents || _clipEventSink == null || playback.Clip == null
                || playback.Length <= AnimationRuntimeLimits.MinClipLength)
            {
                return;
            }

            // A silent playback reports nothing: a fade-out or a zero-weight request owns no audible pose.
            float target = (playback.Flags & PlaybackFadeMask) != 0
                ? transition.TargetWeight
                : playback.Weight;
            if (target <= 0f && playback.Weight <= 0f)
            {
                return;
            }

            AnimationClipEvent[] events = transition.ClipEvents;
            if (events == null)
            {
                events = GetClipEvents(playback.Clip);
                transition.ClipEvents = events;
            }

            ref PlaybackClock clock = ref layer.Clocks[slot];
            AnimationClipRange range = GetRange(in clock);
            int eventStart = 0;
            int eventCount = events.Length;
            if (clock.RangeSlot != NoRange)
            {
                ref PlaybackRangeState rangeState = ref _rangeStates[clock.RangeSlot];
                if (rangeState.EventStart < 0)
                {
                    FindRangeEventSlice(
                        events,
                        range,
                        out rangeState.EventStart,
                        out rangeState.EventCount);
                }

                eventStart = rangeState.EventStart;
                eventCount = rangeState.EventCount;
            }

            if (eventCount == 0)
            {
                return;
            }

            double previousTime = transition.AppliedTime;
            double currentTime = playback.Time;
            bool firstCommit = previousTime < 0d;
            bool backward = !firstCommit && currentTime < previousTime;

            byte loop = (byte)(clock.Loop & ClockLoopMask);
            bool loopMode = loop == (byte)AnimationLoopMode.Loop;
            bool pingPong = loop == (byte)AnimationLoopMode.PingPong;

            if (window.ClockDriven)
            {
                QueueClockSpan(
                    layerIndex,
                    slot,
                    events,
                    eventStart,
                    eventCount,
                    range,
                    playback.Length,
                    window.From,
                    window.To,
                    loop);
                return;
            }

            // External policy or a host clock write: only the folded endpoints are available.
            if (backward && (seeked || (!loopMode && !pingPong)))
            {
                return;
            }

            bool looped = backward && loopMode;
            bool reverse = backward && pingPong;
            float previous = firstCommit ? 0f : NormalizeTime(previousTime, playback.Length);
            float current = NormalizeTime(currentTime, playback.Length);

            if (reverse)
            {
                // Ping-pong walks from previous down to current, so markers are reported high to low.
                for (int i = eventStart + eventCount - 1; i >= eventStart; i--)
                {
                    float at = NormalizeEventTime(events[i].NormalizedTime, range);
                    if (at < previous && at >= current)
                    {
                        QueueClipEvent(layerIndex, slot, events[i]);
                    }
                }

                return;
            }

            if (looped)
            {
                // A loop wrap walks the tail first, then the head.
                for (int i = eventStart; i < eventStart + eventCount; i++)
                {
                    if (NormalizeEventTime(events[i].NormalizedTime, range) > previous)
                    {
                        QueueClipEvent(layerIndex, slot, events[i]);
                    }
                }

                for (int i = eventStart; i < eventStart + eventCount; i++)
                {
                    if (NormalizeEventTime(events[i].NormalizedTime, range) <= current)
                    {
                        QueueClipEvent(layerIndex, slot, events[i]);
                    }
                }

                return;
            }

            if (firstCommit)
            {
                // A reverse playback has no history to pre-roll, and the clip end folds to zero on a loop.
                bool fromEnd = IsTickDriven(layer.Clocks[slot].Loop)
                    && layer.Clocks[slot].Speed < 0f;
                if (!fromEnd)
                {
                    for (int i = eventStart; i < eventStart + eventCount; i++)
                    {
                        if (NormalizeEventTime(events[i].NormalizedTime, range) <= current)
                        {
                            QueueClipEvent(layerIndex, slot, events[i]);
                        }
                    }
                }

                return;
            }

            for (int i = eventStart; i < eventStart + eventCount; i++)
            {
                float at = NormalizeEventTime(events[i].NormalizedTime, range);
                if (at > previous && at <= current)
                {
                    QueueClipEvent(layerIndex, slot, events[i]);
                }
            }
        }

        /// <summary>
        /// Walks the unfolded clock across one commit, splitting the interval at every clip-length multiple. A step that
        /// covers a whole cycle on a looping mode reports each marker once.
        /// </summary>
        private void QueueClockSpan(
            int layerIndex,
            int slot,
            AnimationClipEvent[] events,
            int eventStart,
            int eventCount,
            AnimationClipRange range,
            float length,
            double from,
            double to,
            byte loop)
        {
            double delta = to - from;
            if (delta == 0d || !AnimationClockMath.IsFinite(delta))
            {
                return;
            }

            if (loop != (byte)AnimationLoopMode.Clamp)
            {
                double period = loop == (byte)AnimationLoopMode.Loop ? length : length * 2d;
                if (Math.Abs(delta) >= period)
                {
                    for (int i = eventStart; i < eventStart + eventCount; i++)
                    {
                        QueueClipEvent(layerIndex, slot, events[i]);
                    }

                    return;
                }
            }

            int direction = delta > 0d ? 1 : -1;
            double cursor = from;
            int legs = 0;

            while (true)
            {
                // Clamp pins the pose at a bound, so every remaining segment would be empty.
                if (loop == (byte)AnimationLoopMode.Clamp
                    && (direction > 0 ? cursor >= length : cursor <= 0d))
                {
                    return;
                }

                double boundary = direction > 0
                    ? (Math.Floor(cursor / length) + 1d) * length
                    : (Math.Ceiling(cursor / length) - 1d) * length;

                bool last = direction > 0 ? boundary >= to : boundary <= to;
                double end = last ? to : boundary;

                // A boundary that does not advance the cursor would spin: 3 * 1.6 rounds past 4.8 / 1.6.
                if (direction > 0 ? end <= cursor : end >= cursor)
                {
                    end = cursor + (direction * length);
                    last = direction > 0 ? end >= to : end <= to;
                    if (last)
                    {
                        end = to;
                    }
                }

                if (TryLegBounds(length, cursor, end, direction, loop, out float start, out float finish))
                {
                    if (finish > start)
                    {
                        for (int i = eventStart; i < eventStart + eventCount; i++)
                        {
                            float at = NormalizeEventTime(events[i].NormalizedTime, range);
                            if (at > start && at <= finish)
                            {
                                QueueClipEvent(layerIndex, slot, events[i]);
                            }
                        }
                    }
                    else
                    {
                        for (int i = eventStart + eventCount - 1; i >= eventStart; i--)
                        {
                            float at = NormalizeEventTime(events[i].NormalizedTime, range);
                            if (at < start && at >= finish)
                            {
                                QueueClipEvent(layerIndex, slot, events[i]);
                            }
                        }
                    }
                }

                if (last)
                {
                    return;
                }

                // Bound the walk; normal commits use at most three legs.
                if (++legs >= AnimationRuntimeLimits.MaxSweepLegs)
                {
                    return;
                }

                cursor = end;
            }
        }

        private static void FindRangeEventSlice(
            AnimationClipEvent[] events,
            AnimationClipRange range,
            out int start,
            out int count)
        {
            if (events.Length == 0)
            {
                start = 0;
                count = 0;
                return;
            }

            const float endpointTolerance = 1f / 65535f;
            float lower = range.StartNormalized - endpointTolerance;
            float upper = range.EndNormalized + endpointTolerance;
            lower = lower < 0f ? 0f : lower;
            upper = upper > 1f ? 1f : upper;

            int low = 0;
            int high = events.Length;
            while (low < high)
            {
                int middle = low + ((high - low) >> 1);
                if (events[middle].NormalizedTime < lower)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            start = low;
            high = events.Length;
            while (low < high)
            {
                int middle = low + ((high - low) >> 1);
                if (events[middle].NormalizedTime <= upper)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            count = low - start;
        }

        private static float NormalizeEventTime(float sourceNormalized, AnimationClipRange range)
        {
            float span = range.EndNormalized - range.StartNormalized;
            if (span <= 0f)
            {
                return 0f;
            }

            float normalized = (sourceNormalized - range.StartNormalized) / span;
            return normalized <= 0f ? 0f : (normalized >= 1f ? 1f : normalized);
        }

        /// <summary>The same walk as <see cref="QueueClockSpan"/>, answering whether one position was crossed.</summary>
        private static bool SpanCrosses(float length, double from, double to, byte loop, float position)
        {
            double delta = to - from;
            if (delta == 0d || !AnimationClockMath.IsFinite(delta))
            {
                return false;
            }

            if (loop != (byte)AnimationLoopMode.Clamp)
            {
                double period = loop == (byte)AnimationLoopMode.Loop ? length : length * 2d;
                if (Math.Abs(delta) >= period)
                {
                    return true;
                }
            }

            int direction = delta > 0d ? 1 : -1;
            double cursor = from;
            int legs = 0;

            while (true)
            {
                // Clamp pins the pose at a bound, so every remaining segment would be empty.
                if (loop == (byte)AnimationLoopMode.Clamp
                    && (direction > 0 ? cursor >= length : cursor <= 0d))
                {
                    return false;
                }

                double boundary = direction > 0
                    ? (Math.Floor(cursor / length) + 1d) * length
                    : (Math.Ceiling(cursor / length) - 1d) * length;

                bool last = direction > 0 ? boundary >= to : boundary <= to;
                double end = last ? to : boundary;

                // A boundary that does not advance the cursor would spin: 3 * 1.6 rounds past 4.8 / 1.6.
                if (direction > 0 ? end <= cursor : end >= cursor)
                {
                    end = cursor + (direction * length);
                    last = direction > 0 ? end >= to : end <= to;
                    if (last)
                    {
                        end = to;
                    }
                }

                if (TryLegBounds(length, cursor, end, direction, loop, out float start, out float finish))
                {
                    bool inside = finish > start
                        ? position > start && position <= finish
                        : position < start && position >= finish;

                    if (inside)
                    {
                        return true;
                    }
                }

                if (last)
                {
                    return false;
                }

                if (++legs >= AnimationRuntimeLimits.MaxSweepLegs)
                {
                    return false;
                }

                cursor = end;
            }
        }

        /// <summary>Normalized endpoints of one leg, or false when the leg does not move the pose.</summary>
        private static bool TryLegBounds(
            float length, double a, double b, int direction, byte loop, out float start, out float finish)
        {
            start = 0f;
            finish = 0f;

            double low = Math.Min(a, b);
            double high = Math.Max(a, b);
            if (high <= low)
            {
                return false;
            }

            start = (float)(SideValue(direction > 0 ? low : high, direction > 0 ? 0d : length, length, loop) / length);
            finish = (float)(SideValue(direction > 0 ? high : low, direction > 0 ? length : 0d, length, loop) / length);
            return start != finish;
        }

        /// <summary>Folded clock, with the side a Loop wrap is approached from made explicit.</summary>
        private static double SideValue(double u, double atWrap, float length, byte loop)
        {
            if (loop != (byte)AnimationLoopMode.Loop)
            {
                return FoldTime(u, length, loop);
            }

            double turns = u / length;
            if (Math.Abs(turns - Math.Round(turns)) <= 1e-9d)
            {
                return atWrap;
            }

            return u - (Math.Floor(turns) * length);
        }

        private static double FoldTime(double u, float length, byte loop)
        {
            switch ((AnimationLoopMode)loop)
            {
                case AnimationLoopMode.Loop:
                {
                    double m = u % length;
                    return m < 0d ? m + length : m;
                }

                case AnimationLoopMode.PingPong:
                {
                    double span = length * 2d;
                    double m = u % span;
                    if (m < 0d)
                    {
                        m += span;
                    }

                    return m > length ? span - m : m;
                }

                default:
                    return u <= 0d ? 0d : (u > length ? length : u);
            }
        }

        private void CheckExitTime(
            ref Layer layer, ref Playback playback, int layerIndex, int slot, bool seeked, in SweepWindow window)
        {
            ref PlaybackTransition transition = ref layer.Transitions[slot];
            if ((transition.ExitFlags & ExitArmed) == 0)
            {
                return;
            }

            float target = (playback.Flags & PlaybackFadeMask) != 0
                ? transition.TargetWeight
                : playback.Weight;
            if (target <= 0f && playback.Weight <= 0f)
            {
                return;
            }

            bool everyLoop = (transition.ExitFlags & ExitEveryCrossing) != 0;
            if (!everyLoop && (transition.ExitFlags & ExitFired) != 0)
            {
                return;
            }

            float current = NormalizeTime(playback.Time, playback.Length);
            float previous = transition.ExitLastNormalized;
            transition.ExitLastNormalized = current;

            byte loop = (byte)(layer.Clocks[slot].Loop & ClockLoopMask);
            bool backward = current < previous;
            bool looped = !seeked && backward && loop == (byte)AnimationLoopMode.Loop;
            bool reverse = !seeked && backward && loop == (byte)AnimationLoopMode.PingPong;

            if (backward && !looped && !reverse)
            {
                // A backward jump re-arms a once-only exit if the pose is now before the target.
                if (current < transition.ExitNormalized)
                {
                    transition.ExitFlags &= unchecked((byte)~ExitFired);
                }

                return;
            }

            bool crossed;
            if (reverse)
            {
                crossed = transition.ExitNormalized < previous && transition.ExitNormalized >= current;
            }
            else if (looped)
            {
                crossed = transition.ExitNormalized > previous || transition.ExitNormalized <= current;
            }
            else
            {
                crossed = transition.ExitNormalized <= 0f
                    ? previous <= 0f
                    : previous < transition.ExitNormalized && current >= transition.ExitNormalized;
            }

            if (!crossed && window.ClockDriven)
            {
                crossed = SpanCrosses(playback.Length, window.From, window.To, loop, transition.ExitNormalized);
            }

            if (!crossed)
            {
                return;
            }

            if (!everyLoop)
            {
                transition.ExitFlags |= ExitFired;
            }

            QueueTransitionEvent(layerIndex, slot, AnimationTransitionReason.ExitTime);
        }

        private void QueueClipEvent(int layerIndex, int slot, in AnimationClipEvent clipEvent)
        {
            if (_pendingClipEventCount >= AnimationRuntimeLimits.MaxPendingClipEventsPerCommit)
            {
                _droppedClipEvents++;
                if (layerIndex >= 0 && layerIndex < _droppedClipEventsByLayer.Length)
                {
                    _droppedClipEventsByLayer[layerIndex]++;
                }
                if (!_warnedClipEventOverflow)
                {
                    _warnedClipEventOverflow = true;
                    Warn("Clip-event dispatch budget exceeded; further markers in this commit are dropped. "
                        + "See AnimationRuntimeGraph.DroppedClipEvents. This warning is reported once per graph.");
                }

                return;
            }

            if (_pendingClipEventCount == _pendingClipEvents.Length)
            {
                int next = _pendingClipEvents.Length == 0
                    ? AnimationRuntimeLimits.InitialClipEventQueueCapacity
                    : _pendingClipEvents.Length * 2;
                if (next > AnimationRuntimeLimits.MaxPendingClipEventsPerCommit)
                {
                    next = AnimationRuntimeLimits.MaxPendingClipEventsPerCommit;
                }

                Array.Resize(ref _pendingClipEvents, next);
            }

            _pendingClipEvents[_pendingClipEventCount++] = new ClipEventDispatch(
                new AnimationPlaybackHandle(_graphId, layerIndex, slot, _layers[layerIndex].Generations[slot]),
                clipEvent);
            if (_pendingClipEventCount > _clipEventQueueHighWater)
            {
                _clipEventQueueHighWater = _pendingClipEventCount;
            }
        }

        private void DrainClipEvents()
        {
            if (_pendingClipEventCount == 0)
            {
                return;
            }

            int count = _pendingClipEventCount;
            _pendingClipEventCount = 0;
            IAnimationClipEventSink sink = _clipEventSink;
            if (sink != null)
            {
                for (int i = 0; i < count; i++)
                {
                    ClipEventDispatch dispatch = _pendingClipEvents[i];
                    try
                    {
                        sink.OnClipEvent(dispatch.Handle, dispatch.Event);
                    }
                    catch (Exception exception)
                    {
                        ReportEventSinkException(exception);
                    }
                }
            }

        }

        public void SetLayerWeight(int layerIndex, float weight)
        {
            if (layerIndex < 0 || layerIndex >= _layerCount)
            {
                return;
            }

            float clamped = AnimationWeightMath.SanitizeWeight01(weight);
            ref Layer layer = ref _layers[layerIndex];
            layer.LayerFadeFlags = 0;
            if (layer.Weight != clamped)
            {
                layer.Weight = clamped;
                _dirty = true;
            }
        }

        /// <summary>Ramps a layer weight using the absolute <see cref="AnimationTick.TransitionTime"/>.</summary>
        public void SetLayerWeight(int layerIndex, float weight, in AnimationFade fade)
        {
            if (layerIndex < 0 || layerIndex >= _layerCount)
            {
                return;
            }

            float clamped = AnimationWeightMath.SanitizeWeight01(weight);
            ref Layer layer = ref _layers[layerIndex];
            if (fade.IsInstant)
            {
                layer.LayerFadeFlags = 0;
                layer.Weight = clamped;
                _dirty = true;
                return;
            }

            layer.LayerFadeFrom = layer.Weight;
            layer.LayerFadeTarget = clamped;
            layer.LayerFadeDuration = fade.Duration;
            layer.LayerFadeEasing = (byte)fade.Easing;
            layer.LayerFadeStart = fade.AbsoluteStartTime;
            layer.LayerFadeFlags = FadeInProgressBit;
            _dirty = true;
        }

        private void AdvanceLayerFade(ref Layer layer, double transitionTime)
        {
            float progress = layer.LayerFadeDuration <= 0f
                ? 1f
                : (float)((transitionTime - layer.LayerFadeStart) / layer.LayerFadeDuration);
            if (progress < 0f)
            {
                progress = 0f;
            }
            else if (progress > 1f)
            {
                progress = 1f;
            }

            float eased = AnimationFade.Evaluate((AnimationFadeEasing)layer.LayerFadeEasing, progress);
            layer.Weight = layer.LayerFadeFrom + ((layer.LayerFadeTarget - layer.LayerFadeFrom) * eased);
            if (progress >= 1f)
            {
                layer.LayerFadeFlags = FadeRewindableBit;
            }
            else
            {
                layer.LayerFadeFlags = FadeInProgressBit;
            }
        }

        /// <summary>Changes the weight of the host-owned source slot without reconnecting it.</summary>
        public bool SetLayerSourceWeight(int layerIndex, float weight)
        {
            if (!_initialized || layerIndex < 0 || layerIndex >= _layerCount)
            {
                return false;
            }

            ref Layer layer = ref _layers[layerIndex];
            if (!layer.HasExternalSource)
            {
                return false;
            }

            float clamped = AnimationWeightMath.SanitizeWeight01(weight);
            if (layer.ExternalWeight != clamped)
            {
                layer.ExternalWeight = clamped;
                _dirty = true;
            }

            return true;
        }

        /// <summary>Creates an Animation C# Job playable in this graph.</summary>
        /// <remarks>Attach it with <see cref="SetLayerSource"/>; the host owns the job data and node lifetime.</remarks>
        public AnimationScriptPlayable CreateJobPlayable<TJob>(in TJob job, int inputCount = 1)
            where TJob : struct, IAnimationJob
        {
            return _initialized ? AnimationScriptPlayable.Create(_graph, job, inputCount) : default;
        }

        /// <summary>Clears transition anchors, exit cursors, event windows and queued events for a replay.</summary>
        /// <remarks>Playbacks, playables and current poses are preserved.</remarks>
        public void ResetToTick(in AnimationTick tick)
        {
            if (!_initialized)
            {
                return;
            }

            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                ref Layer layer = ref _layers[layerIndex];
                byte remaining = layer.ActiveMask;
                while (remaining != 0)
                {
                    int slot = LowestSetBit(remaining);
                    remaining &= (byte)(remaining - 1);

                    ref PlaybackTransition transition = ref layer.Transitions[slot];
                    ref PlaybackClock clock = ref layer.Clocks[slot];
                    clock.StartLocalTime = layer.Playbacks[slot].Time;
                    bool clockDriven = IsTickDriven(clock.Loop);
                    clock.StartTick = clockDriven ? tick.ClipTime : double.NaN;
                    transition.AppliedTime = -1d;
                    layer.Playbacks[slot].Flags |= PlaybackTimeDirty;
                    transition.LastUnwrapped = clockDriven ? tick.ClipTime : 0d;
                    transition.Seeked = 0;
                    transition.StartTransitionTime = transition.FadeAbsoluteStart;
                    transition.FadeFired = 0;
                    transition.ExitFlags &= unchecked((byte)~ExitFired);
                    transition.ExitLastNormalized = NormalizeTime(
                        layer.Playbacks[slot].Time, layer.Playbacks[slot].Length);
                }

                layer.LayerFadeFlags = 0;
            }

            DiscardPendingEvents();
            _lastStepIndex = long.MinValue;
            _dirty = true;
        }

        /// <summary>FNV-1a hash of live layer and playback state; allocation-free.</summary>
        public ulong ComputePoseHash()
        {
            ulong hash = 14695981039346656037UL;
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                ref Layer layer = ref _layers[layerIndex];
                hash = MixHash(hash, BitConverter.DoubleToInt64Bits(layer.Weight));
                hash = MixHash(hash, BitConverter.DoubleToInt64Bits(layer.ExternalWeight));

                byte remaining = layer.ActiveMask;
                while (remaining != 0)
                {
                    int slot = LowestSetBit(remaining);
                    remaining &= (byte)(remaining - 1);

                    ref Playback playback = ref layer.Playbacks[slot];
                    hash = MixHash(hash, playback.InstanceId);
                    hash = MixHash(hash, playback.PlaybackChannel);
                    hash = MixHash(hash, playback.ClipChannel);
                    hash = MixHash(hash, BitConverter.DoubleToInt64Bits(playback.Time));
                    hash = MixHash(hash, BitConverter.DoubleToInt64Bits(playback.Weight));
                    hash = MixHash(hash, BitConverter.DoubleToInt64Bits(playback.Length));
                    hash = MixHash(hash, playback.Flags);
                }
            }

            return hash;
        }

        private static ulong MixHash(ulong hash, long value)
        {
            return (hash ^ (ulong)value) * 1099511628211UL;
        }

        /// <summary>Markers dropped by the per-commit event budget on one layer.</summary>
        public long GetDroppedClipEvents(int layerIndex)
        {
            return layerIndex >= 0 && layerIndex < _droppedClipEventsByLayer.Length
                ? _droppedClipEventsByLayer[layerIndex]
                : 0L;
        }

        public float GetLayerWeight(int layerIndex)
        {
            return layerIndex >= 0 && layerIndex < _layerCount ? _layers[layerIndex].Weight : 0f;
        }

        /// <summary>
        /// Connects an external Playable (a locomotion blend node) as the layer's only source. Releases the
        /// layer's playbacks. This is a topology change: call it on a mode switch, never per frame.
        /// </summary>
        public AnimationOperationStatus SetLayerSource(int layerIndex, Playable source, float weight = 1f)
        {
            if (!_initialized)
            {
                return AnimationOperationStatus.NotInitialized;
            }

            if (layerIndex < 0 || layerIndex >= _layerCount)
            {
                return AnimationOperationStatus.LayerOutOfRange;
            }

            if (!source.IsValid())
            {
                return AnimationOperationStatus.InvalidPlayable;
            }

            if (!source.GetGraph().Equals(_graph))
            {
                Error("SetLayerSource rejected: the source belongs to a different PlayableGraph.");
                return AnimationOperationStatus.GraphMismatch;
            }

            ref Layer layer = ref _layers[layerIndex];

            for (int slot = 0; slot < layer.Capacity; slot++)
            {
                ref Playback playback = ref layer.Playbacks[slot];
                ReleasePlayback(ref layer, ref playback, slot, false);
            }

            if (layer.ExternalConnected)
            {
                layer.Mixer.DisconnectInput(layer.Capacity);
                layer.ExternalConnected = false;
            }

            layer.ExternalSource = source;
            layer.HasExternalSource = true;
            layer.ExternalWeight = AnimationWeightMath.SanitizeWeight01(weight);
            layer.AppliedExternalWeight = -1f;
            layer.Mixer.ConnectInput(layer.Capacity, source, 0, 0f);
            layer.ExternalConnected = true;
            _nativeWrites++;
            _dirty = true;
            return AnimationOperationStatus.Success;
        }

        /// <summary>Detaches the external source and returns the layer to the playback pool.</summary>
        public void ClearLayerSource(int layerIndex)
        {
            if (!_initialized || layerIndex < 0 || layerIndex >= _layerCount)
            {
                return;
            }

            ref Layer layer = ref _layers[layerIndex];
            if (layer.ExternalConnected)
            {
                layer.Mixer.SetInputWeight(layer.Capacity, 0f);
                layer.Mixer.DisconnectInput(layer.Capacity);
                layer.ExternalConnected = false;
            }

            layer.HasExternalSource = false;
            layer.ExternalSource = default;
            layer.ExternalWeight = 1f;
            layer.AppliedExternalWeight = -1f;
            _dirty = true;
        }

        public AnimationRuntimeStats GetStats()
        {
            int softMaskLayers = 0;
            int softMaskJobs = 0;
            int softMaskActiveBones = 0;
            int softMaskOmittedBones = 0;
            long softMaskBytes = 0L;
            for (int i = 0; i < _layerCount; i++)
            {
                ref Layer layer = ref _layers[i];
                softMaskOmittedBones += layer.OmittedFullWeightBoneCount;
                if (!layer.HasExactSoftMask)
                {
                    continue;
                }

                softMaskLayers++;
                softMaskJobs += 2;
                if (layer.SoftMaskBindings.IsCreated)
                {
                    softMaskActiveBones += layer.SoftMaskBindings.Length;
                }

                softMaskBytes += SoftMaskBufferBytes(in layer);
            }

            return new AnimationRuntimeStats(
                _activePlaybacks,
                _peakPlaybacks,
                _layerCount,
                PlayableCount,
                _droppedPlaybacks,
                _recreatedPlayables,
                _reusedPlayables,
                _commits,
                _evaluations,
                _nativeWrites,
                _pendingClipEvents.Length,
                _clipEventQueueHighWater,
                _clipEventBufferTrimCount,
                _timePolicy,
                softMaskLayers,
                softMaskJobs,
                softMaskActiveBones,
                softMaskOmittedBones,
                softMaskBytes);
        }

        private static long SoftMaskBufferBytes(in Layer layer)
        {
            long bytes = 0L;
            if (layer.SoftMaskBindings.IsCreated)
            {
                bytes += (long)layer.SoftMaskBindings.Length * UnsafeUtility.SizeOf<SoftMaskBinding>();
            }

            return bytes;
        }

        /// <summary>Zero-allocation snapshot copy for the inspector.</summary>
        public int CopyPlaybackSnapshots(int layerIndex, AnimationPlaybackSnapshot[] buffer)
        {
            if (buffer == null || layerIndex < 0 || layerIndex >= _layerCount)
            {
                return 0;
            }

            ref Layer layer = ref _layers[layerIndex];
            int written = 0;
            byte remaining = layer.ActiveMask;
            while (remaining != 0 && written < buffer.Length)
            {
                int slot = LowestSetBit(remaining);
                remaining &= (byte)(remaining - 1);

                ref Playback playback = ref layer.Playbacks[slot];
                buffer[written] = new AnimationPlaybackSnapshot(
                    playback.InstanceId,
                    playback.PlaybackChannel,
                    playback.ClipChannel,
                    playback.Time,
                    playback.Weight,
                    playback.Length,
                    (playback.Flags & PlaybackConnected) != 0);
                written++;
            }

            return written;
        }

        public int GetLayerActivePlaybacks(int layerIndex)
        {
            return layerIndex >= 0 && layerIndex < _layerCount ? _layers[layerIndex].ActivePlaybacks : 0;
        }

        /// <summary>Fixed playback capacity of a layer.</summary>
        public int GetLayerCapacity(int layerIndex)
        {
            return layerIndex >= 0 && layerIndex < _layerCount ? _layers[layerIndex].Capacity : 0;
        }

        /// <summary>
        /// Whether a handle still addresses a live playback. Use this before acting on a handle that may have been
        /// invalidated by slot reuse or a graph rebuild; <see cref="AnimationPlaybackHandle.IsValid"/> only checks
        /// that the handle was constructed, not that the playback survives.
        /// </summary>
        public bool IsPlaybackAlive(in AnimationPlaybackHandle handle)
        {
            if (!handle.IsValid || handle.GraphId != _graphId || !_initialized)
            {
                return false;
            }

            int layerIndex = handle.Layer;
            if (layerIndex < 0 || layerIndex >= _layerCount)
            {
                return false;
            }

            ref Layer layer = ref _layers[layerIndex];
            if (handle.Slot < 0 || handle.Slot >= layer.Capacity)
            {
                return false;
            }

            ref Playback playback = ref layer.Playbacks[handle.Slot];
            return AnimationPlaybackLiveness.IsAlive(
                handle,
                _graphId,
                layer.Generations[handle.Slot],
                (playback.Flags & PlaybackInUse) != 0);
        }

        public bool IsLayerExternallySourced(int layerIndex)
        {
            return layerIndex >= 0 && layerIndex < _layerCount && _layers[layerIndex].HasExternalSource;
        }

        /// <summary>Authoring mistakes that would otherwise show up as "the layer does nothing".</summary>
        private void ValidateDescriptors()
        {
            if (!_diagnostics.IsEnabled(AnimationDiagnosticLevel.Warning))
            {
                return;
            }

            for (int i = 0; i < _descriptors.Length; i++)
            {
                AnimationLayerDescriptor descriptor = _descriptors[i];

                if (descriptor.Additive && descriptor.Mask == null)
                {
                    Warn("Layer " + i + " is additive with a full-body mask. Additive full-body poses need an explicit reference pose; "
                        + "a mask is usually what you want.");
                }
            }
        }

#if DEBUG
        /// <summary>Reports a humanoid/generic rig mismatch once per graph in development builds.</summary>
        private void ValidateClipForAnimator(AnimationClip clip)
        {
            if (_warnedRigMismatch || clip == null || _animator == null)
            {
                return;
            }

            if (clip.isHumanMotion == _animator.isHuman)
            {
                return;
            }

            _warnedRigMismatch = true;
            if (_diagnostics.IsEnabled(AnimationDiagnosticLevel.Warning))
            {
                Warn("Clip '" + clip.name + "' (humanoid=" + clip.isHumanMotion
                    + ") does not match the Animator (humanoid=" + _animator.isHuman
                    + "); the resulting pose will be wrong. This warning is reported once per graph.");
            }
        }
#endif

#if DEBUG
        /// <summary>Commits between liveness scans. 30 commits is roughly half a second at 60 Hz.</summary>
        private const int LivenessCheckInterval = 30;

        /// <summary>Development guard: terminates playbacks whose clip was destroyed while sampling.</summary>
        private void CheckClipLiveness()
        {
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                ref Layer layer = ref _layers[layerIndex];
                for (int slot = 0; slot < layer.Capacity; slot++)
                {
                    ref Playback playback = ref layer.Playbacks[slot];

                    if ((playback.Flags & PlaybackInUse) == 0)
                    {
                        // Drop cached playables bound to a destroyed clip.
                        if (playback.Playable.IsValid() && playback.BoundClip == null)
                        {
                            if (_graph.IsValid())
                            {
                                _graph.DestroyPlayable(playback.Playable);
                            }

                            playback.Playable = default;
                            playback.BoundClip = null;
                        }

                        if (layer.CachedPlayables[slot].IsValid() && layer.CachedClips[slot] == null)
                        {
                            if (_graph.IsValid())
                            {
                                _graph.DestroyPlayable(layer.CachedPlayables[slot]);
                            }

                            layer.CachedPlayables[slot] = default;
                        }

                        continue;
                    }

                    // Unity's == operator reports true for a destroyed object.
                    if (playback.Clip != null)
                    {
                        continue;
                    }

                    if (_diagnostics.IsEnabled(AnimationDiagnosticLevel.Error))
                    {
                        Error(
                            "Playback clip was destroyed while playing (instance " + playback.InstanceId
                            + ", channel " + playback.PlaybackChannel
                            + ", clip channel " + playback.ClipChannel
                            + ", layer " + layerIndex
                            + "). The owner released the clip before stopping playback; the playback is terminated.");
                    }

                    playback.Flags |= PlaybackPendingRelease;
                    playback.Weight = 0f;
                    _dirty = true;
                }
            }
        }
#endif

        private int ResolveLayer(int requested)
        {
            return requested >= 0 && requested < _layerCount ? requested : -1;
        }

        private static int FindPlayback(ref Layer layer, int instanceId, int playbackChannel, int clipChannel)
        {
            // Full layers use a forward scan; sparse layers use the mask.
            if (layer.ActivePlaybacks >= layer.Capacity)
            {
                for (int slot = 0; slot < layer.Capacity; slot++)
                {
                    ref Playback dense = ref layer.Playbacks[slot];
                    if (dense.InstanceId == instanceId
                        && dense.PlaybackChannel == playbackChannel
                        && dense.ClipChannel == clipChannel)
                    {
                        return slot;
                    }
                }

                return -1;
            }

            byte remaining = layer.ActiveMask;
            while (remaining != 0)
            {
                int slot = LowestSetBit(remaining);
                remaining &= (byte)(remaining - 1);

                ref Playback playback = ref layer.Playbacks[slot];
                if (playback.InstanceId == instanceId
                    && playback.PlaybackChannel == playbackChannel
                    && playback.ClipChannel == clipChannel)
                {
                    return slot;
                }
            }

            return -1;
        }

        private static int FindFreeSlot(ref Layer layer)
        {
            // Only slots below the configured capacity may be handed out.
            byte slotMask = (byte)((1 << layer.Capacity) - 1);
            byte free = (byte)(~layer.ActiveMask & slotMask);
            return free == 0 ? -1 : LowestSetBit(free);
        }

        /// <summary>Index of the lowest set bit in a non-zero byte.</summary>
        private static int LowestSetBit(byte mask)
        {
            // Widen once to int so the mask checks contain no repeated byte casts.
            int bits = mask;
            int index = 0;
            if ((bits & 0x0F) == 0)
            {
                bits >>= 4;
                index += 4;
            }

            if ((bits & 0x03) == 0)
            {
                bits >>= 2;
                index += 2;
            }

            if ((bits & 0x01) == 0)
            {
                index += 1;
            }

            return index;
        }

        private static double ClampTime(double time, float length)
        {
            if (double.IsNaN(time) || time < 0d)
            {
                return 0d;
            }

            if (length <= AnimationRuntimeLimits.MinClipLength)
            {
                return 0d;
            }

            return time > length ? length : time;
        }

        private void Warn(string message)
        {
            if (_diagnostics.IsEnabled(AnimationDiagnosticLevel.Warning))
            {
                _diagnostics.Report(AnimationDiagnosticLevel.Warning, "[AnimationRuntime] " + message);
            }
        }

        private void Error(string message)
        {
            if (_diagnostics.IsEnabled(AnimationDiagnosticLevel.Error))
            {
                _diagnostics.Report(AnimationDiagnosticLevel.Error, "[AnimationRuntime] " + message);
            }
        }
    }
}
