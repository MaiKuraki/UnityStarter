using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Networking
{
    /// <summary>Unity authoring record for one local animation definition. It never becomes a wire message.</summary>
    [Serializable]
    public sealed class AnimationNetworkClipAuthoringEntry
    {
        [Tooltip("Stable layout-independent definition key. Renaming it changes the network definition ID.")]
        public string StableKey;

        [Tooltip("Explicit semantic revision. Change it when clip, events, layer, loop, speed or root motion semantics change.")]
        public string Revision = "1";

        public AnimationNetworkDefinitionKind Kind = AnimationNetworkDefinitionKind.Clip;

        [Tooltip("Stable gameplay or ability binding identity consumed by the product composition root.")]
        public ulong GameplayBindingId;

        [Tooltip("Local-only clip reference. AssetManagement may resolve a location after catalog lookup.")]
        public AnimationClipReference ClipReference;

        [Tooltip("Local-only Choreography asset or section key when Kind is Choreography.")]
        public string ChoreographyKey;

        [Range(0, 7)]
        public byte Layer;

        public ushort SectionId;
        public AnimationLoopMode Loop = AnimationLoopMode.Clamp;

        [Min(0.0001f)]
        public float Speed = 1f;

        public AnimationRootMotionPolicy RootMotionPolicy;
    }

    /// <summary>
    /// Explicit cold-path authoring source for an animation network content catalog. Build once during composition;
    /// the resulting immutable catalog is handshake and lookup data only.
    /// </summary>
    [CreateAssetMenu(
        fileName = "AnimationNetworkContentCatalog",
        menuName = "CycloneGames/Animation/Networking Content Catalog",
        order = 20)]
    public sealed class AnimationNetworkContentCatalogAsset : ScriptableObject
    {
        [SerializeField] private AnimationNetworkClipAuthoringEntry[] _entries =
            Array.Empty<AnimationNetworkClipAuthoringEntry>();

        public int EntryCount => _entries != null ? _entries.Length : 0;

        public void Configure(AnimationNetworkClipAuthoringEntry[] entries)
        {
            _entries = entries ?? Array.Empty<AnimationNetworkClipAuthoringEntry>();
        }

        public AnimationNetworkRuntimeContentCatalog BuildCatalog()
        {
            if (_entries == null)
                throw new InvalidOperationException("Animation network catalog entries must not be null.");
            if (_entries.Length > AnimationNetworkContentCatalogBuilder.MaximumEntryCount)
            {
                throw new InvalidOperationException(
                    $"Animation network catalog exceeds {AnimationNetworkContentCatalogBuilder.MaximumEntryCount} entries.");
            }

            var builder = new AnimationNetworkContentCatalogBuilder(_entries.Length);
            var bindings = new AnimationNetworkRuntimeBinding[_entries.Length];
            for (int i = 0; i < _entries.Length; i++)
            {
                AnimationNetworkClipAuthoringEntry entry = _entries[i];
                if (entry == null)
                    throw new InvalidOperationException($"Animation network catalog entry {i} is null.");
                if (entry.Kind == AnimationNetworkDefinitionKind.Clip && !entry.ClipReference.IsValid)
                {
                    throw new InvalidOperationException(
                        $"Animation catalog entry '{entry.StableKey}' has no valid local clip reference.");
                }
                if (entry.Kind == AnimationNetworkDefinitionKind.Choreography &&
                    string.IsNullOrWhiteSpace(entry.ChoreographyKey))
                {
                    throw new InvalidOperationException(
                        $"Animation catalog entry '{entry.StableKey}' has no local Choreography key.");
                }

                uint speedQ16 = ToSpeedQ16(entry.Speed);
                uint positionScaleQ16 = ToUnsignedQ16(entry.RootMotionPolicy.PositionScale);
                ushort rotationScaleQ16 = ToUnitQ16(entry.RootMotionPolicy.RotationScale);
                ushort startQ16 = ToUnitQ16(entry.RootMotionPolicy.StartNormalized);
                ushort endQ16 = ToUnitQ16(entry.RootMotionPolicy.EndNormalized);
                var definition = new AnimationNetworkContentDefinition
                {
                    StableKey = entry.StableKey,
                    Revision = entry.Revision,
                    Kind = entry.Kind,
                    GameplayBindingId = entry.GameplayBindingId,
                    Layer = entry.Layer,
                    SectionId = entry.SectionId,
                    Loop = entry.Loop,
                    SpeedQ16 = speedQ16,
                    RootMotionMode = (byte)entry.RootMotionPolicy.Mode,
                    RootMotionAxes = (byte)entry.RootMotionPolicy.Axes,
                    PositionScaleQ16 = positionScaleQ16,
                    RotationScaleQ16 = rotationScaleQ16,
                    RootMotionStartQ16 = startQ16,
                    RootMotionEndQ16 = endQ16
                };
                AnimationDefinitionId id = builder.Add(in definition);
                bindings[i] = new AnimationNetworkRuntimeBinding(
                    id,
                    entry.Kind,
                    entry.ClipReference,
                    entry.ChoreographyKey);
            }

            Array.Sort(bindings, AnimationNetworkRuntimeBindingComparer.Instance);
            return new AnimationNetworkRuntimeContentCatalog(builder.Build(), bindings);
        }

        private static uint ToSpeedQ16(float speed)
        {
            if (float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f)
                throw new InvalidOperationException("Animation network speed must be finite and positive.");
            double scaled = Math.Round(speed * 65536d, MidpointRounding.AwayFromZero);
            if (scaled < 1d)
                return 1u;
            return scaled >= AnimationNetworkContentCatalogBuilder.MaximumSpeedQ16
                ? AnimationNetworkContentCatalogBuilder.MaximumSpeedQ16
                : (uint)scaled;
        }

        private static uint ToUnsignedQ16(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
                return 0u;
            if (float.IsPositiveInfinity(value) || value >= uint.MaxValue / 65536d)
                return uint.MaxValue;
            return (uint)Math.Round(value * 65536d, MidpointRounding.AwayFromZero);
        }

        private static ushort ToUnitQ16(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
                return 0;
            if (float.IsPositiveInfinity(value) || value >= 1f)
                return ushort.MaxValue;
            return (ushort)Math.Round(value * ushort.MaxValue, MidpointRounding.AwayFromZero);
        }
    }

    internal readonly struct AnimationNetworkRuntimeBinding
    {
        public AnimationNetworkRuntimeBinding(
            AnimationDefinitionId definitionId,
            AnimationNetworkDefinitionKind kind,
            AnimationClipReference clipReference,
            string localKey)
        {
            DefinitionId = definitionId;
            Kind = kind;
            ClipReference = clipReference;
            LocalKey = localKey ?? string.Empty;
        }

        public AnimationDefinitionId DefinitionId { get; }
        public AnimationNetworkDefinitionKind Kind { get; }
        public AnimationClipReference ClipReference { get; }
        public string LocalKey { get; }
    }

    /// <summary>Immutable core catalog plus process-local bindings sorted by definition identity.</summary>
    public sealed class AnimationNetworkRuntimeContentCatalog
    {
        private readonly AnimationNetworkRuntimeBinding[] _bindings;

        internal AnimationNetworkRuntimeContentCatalog(
            AnimationNetworkContentCatalog coreCatalog,
            AnimationNetworkRuntimeBinding[] bindings)
        {
            CoreCatalog = coreCatalog ?? throw new ArgumentNullException(nameof(coreCatalog));
            _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
            if (bindings.Length != coreCatalog.Count)
                throw new ArgumentException("Core catalog and local binding counts must match.", nameof(bindings));
        }

        public AnimationNetworkContentCatalog CoreCatalog { get; }

        public bool TryGetEntry(
            AnimationDefinitionId id,
            out AnimationNetworkContentEntry entry) => CoreCatalog.TryGet(id, out entry);

        public bool TryGetReference(
            AnimationDefinitionId id,
            out AnimationClipReference reference)
        {
            int index = FindBinding(id);
            if (index >= 0 && _bindings[index].Kind == AnimationNetworkDefinitionKind.Clip)
            {
                reference = _bindings[index].ClipReference;
                return true;
            }

            reference = default;
            return false;
        }

        public bool TryGetChoreographyKey(AnimationDefinitionId id, out string localKey)
        {
            int index = FindBinding(id);
            if (index >= 0 && _bindings[index].Kind == AnimationNetworkDefinitionKind.Choreography)
            {
                localKey = _bindings[index].LocalKey;
                return true;
            }

            localKey = string.Empty;
            return false;
        }

        private int FindBinding(AnimationDefinitionId id)
        {
            if (!id.IsValid)
                return -1;
            int low = 0;
            int high = _bindings.Length - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                ulong candidate = _bindings[middle].DefinitionId.Value;
                if (candidate == id.Value)
                    return middle;
                if (candidate < id.Value)
                    low = middle + 1;
                else
                    high = middle - 1;
            }

            return -1;
        }
    }

    internal sealed class AnimationNetworkRuntimeBindingComparer :
        System.Collections.Generic.IComparer<AnimationNetworkRuntimeBinding>
    {
        public static readonly AnimationNetworkRuntimeBindingComparer Instance =
            new AnimationNetworkRuntimeBindingComparer();

        public int Compare(AnimationNetworkRuntimeBinding x, AnimationNetworkRuntimeBinding y)
        {
            return x.DefinitionId.Value.CompareTo(y.DefinitionId.Value);
        }
    }
}
