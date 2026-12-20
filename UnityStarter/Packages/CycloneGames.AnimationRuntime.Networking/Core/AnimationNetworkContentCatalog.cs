using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Hash.Core;

namespace CycloneGames.AnimationRuntime.Networking
{
    /// <summary>Stable semantic namespace for one networked animation definition.</summary>
    public enum AnimationNetworkDefinitionKind : byte
    {
        Invalid = 0,
        Clip = 1,
        Choreography = 2
    }

    /// <summary>Stable non-zero animation definition identity. It is independent of a local clip reference.</summary>
    public readonly struct AnimationDefinitionId : IEquatable<AnimationDefinitionId>
    {
        public readonly ulong Value;

        public AnimationDefinitionId(ulong value)
        {
            Value = value;
        }

        public bool IsValid => Value != 0UL;

        public bool Equals(AnimationDefinitionId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is AnimationDefinitionId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("X16");

        public static bool operator ==(AnimationDefinitionId left, AnimationDefinitionId right) => left.Equals(right);
        public static bool operator !=(AnimationDefinitionId left, AnimationDefinitionId right) => !left.Equals(right);
    }

    /// <summary>
    /// Cold-path canonical input for one network animation definition. This value uses an explicit catalog/hash
    /// contract rather than Unity serialization.
    /// </summary>
    public struct AnimationNetworkContentDefinition
    {
        public string StableKey;
        public string Revision;
        public AnimationNetworkDefinitionKind Kind;
        public ulong GameplayBindingId;
        public byte Layer;
        public ushort SectionId;
        public AnimationLoopMode Loop;

        /// <summary>Playback speed on a 16.16 fixed grid. 1x is 65536.</summary>
        public uint SpeedQ16;

        public byte RootMotionMode;
        public byte RootMotionAxes;
        public uint PositionScaleQ16;
        public ushort RotationScaleQ16;
        public ushort RootMotionStartQ16;
        public ushort RootMotionEndQ16;
    }

    /// <summary>Immutable canonical catalog entry. Stable and revision strings remain process-local.</summary>
    public readonly struct AnimationNetworkContentEntry
    {
        internal AnimationNetworkContentEntry(
            AnimationDefinitionId definitionId,
            string stableKey,
            string revision,
            ulong revisionHash,
            AnimationNetworkDefinitionKind kind,
            ulong gameplayBindingId,
            byte layer,
            ushort sectionId,
            AnimationLoopMode loop,
            uint speedQ16,
            byte rootMotionMode,
            byte rootMotionAxes,
            uint positionScaleQ16,
            ushort rotationScaleQ16,
            ushort rootMotionStartQ16,
            ushort rootMotionEndQ16)
        {
            DefinitionId = definitionId;
            StableKey = stableKey;
            Revision = revision;
            RevisionHash = revisionHash;
            Kind = kind;
            GameplayBindingId = gameplayBindingId;
            Layer = layer;
            SectionId = sectionId;
            Loop = loop;
            SpeedQ16 = speedQ16;
            RootMotionMode = rootMotionMode;
            RootMotionAxes = rootMotionAxes;
            PositionScaleQ16 = positionScaleQ16;
            RotationScaleQ16 = rotationScaleQ16;
            RootMotionStartQ16 = rootMotionStartQ16;
            RootMotionEndQ16 = rootMotionEndQ16;
        }

        public AnimationDefinitionId DefinitionId { get; }
        public string StableKey { get; }
        public string Revision { get; }
        public ulong RevisionHash { get; }
        public AnimationNetworkDefinitionKind Kind { get; }
        public ulong GameplayBindingId { get; }
        public byte Layer { get; }
        public ushort SectionId { get; }
        public AnimationLoopMode Loop { get; }
        public uint SpeedQ16 { get; }
        public byte RootMotionMode { get; }
        public byte RootMotionAxes { get; }
        public uint PositionScaleQ16 { get; }
        public ushort RotationScaleQ16 { get; }
        public ushort RootMotionStartQ16 { get; }
        public ushort RootMotionEndQ16 { get; }
    }

    /// <summary>Cold-path builder for a collision-checked, order-independent animation content catalog.</summary>
    public sealed class AnimationNetworkContentCatalogBuilder
    {
        public const int DefaultCapacity = 64;
        public const int MaximumEntryCount = ushort.MaxValue;
        public const int MaximumStableKeyLength = 512;
        public const int MaximumRevisionLength = 512;
        public const uint MaximumSpeedQ16 = 256u * 65536u;

        private readonly int _maximumEntryCount;
        private readonly List<AnimationNetworkContentEntry> _entries;
        private readonly Dictionary<ContentKey, int> _indexByKey;
        private readonly Dictionary<ulong, int> _indexById;

        public AnimationNetworkContentCatalogBuilder(
            int capacity = DefaultCapacity,
            int maximumEntryCount = MaximumEntryCount)
        {
            if (capacity < 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            if (maximumEntryCount <= 0 || maximumEntryCount > MaximumEntryCount)
                throw new ArgumentOutOfRangeException(nameof(maximumEntryCount));
            if (capacity > maximumEntryCount)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            _maximumEntryCount = maximumEntryCount;
            _entries = new List<AnimationNetworkContentEntry>(capacity);
            _indexByKey = new Dictionary<ContentKey, int>(capacity);
            _indexById = new Dictionary<ulong, int>(capacity);
        }

        public int Count => _entries.Count;

        public AnimationDefinitionId Add(in AnimationNetworkContentDefinition definition)
        {
            ValidateDefinition(in definition);
            if (_entries.Count >= _maximumEntryCount)
            {
                throw new InvalidOperationException(
                    $"The animation network content catalog limit of {_maximumEntryCount} entries was reached.");
            }

            var key = new ContentKey(definition.Kind, definition.StableKey);
            if (_indexByKey.TryGetValue(key, out int existingIndex))
            {
                AnimationNetworkContentEntry existing = _entries[existingIndex];
                throw new InvalidOperationException(
                    $"Animation network content '{definition.Kind}:{definition.StableKey}' is already registered as "
                    + existing.DefinitionId + ".");
            }

            AnimationDefinitionId id = ComputeDefinitionId(
                definition.Kind,
                definition.StableKey);
            if (_indexById.TryGetValue(id.Value, out int collisionIndex))
            {
                AnimationNetworkContentEntry collision = _entries[collisionIndex];
                throw new InvalidOperationException(
                    $"Animation definition ID collision between '{collision.Kind}:{collision.StableKey}' and "
                    + $"'{definition.Kind}:{definition.StableKey}'.");
            }

            NormalizeRootMotion(in definition, out byte rootMode, out byte rootAxes,
                out uint positionScale, out ushort rotationScale, out ushort start, out ushort end);
            string stableKey = new string(definition.StableKey.ToCharArray());
            string revision = new string(definition.Revision.ToCharArray());
            var entry = new AnimationNetworkContentEntry(
                id,
                stableKey,
                revision,
                ComputeRevisionHash(revision),
                definition.Kind,
                definition.GameplayBindingId,
                definition.Layer,
                definition.SectionId,
                definition.Loop,
                definition.SpeedQ16,
                rootMode,
                rootAxes,
                positionScale,
                rotationScale,
                start,
                end);

            int index = _entries.Count;
            _entries.Add(entry);
            _indexByKey.Add(key, index);
            _indexById.Add(id.Value, index);
            return id;
        }

        public AnimationNetworkContentCatalog Build()
        {
            AnimationNetworkContentEntry[] sorted = _entries.ToArray();
            Array.Sort(sorted, EntryIdComparer.Instance);
            return new AnimationNetworkContentCatalog(sorted);
        }

        public static AnimationDefinitionId ComputeDefinitionId(
            AnimationNetworkDefinitionKind kind,
            string stableKey)
        {
            ValidateKind(kind);
            ValidateText(stableKey, nameof(stableKey), MaximumStableKeyLength);
            ulong hash = StableHash64.ComputeUtf16Ordinal(stableKey);
            hash = StableHash64.CombineUInt64LittleEndian(hash, (byte)kind);
            return new AnimationDefinitionId(StableHash64.EnsureNonZero(hash));
        }

        public static ulong ComputeRevisionHash(string revision)
        {
            ValidateText(revision, nameof(revision), MaximumRevisionLength);
            return StableHash64.ComputeUtf16Ordinal(revision);
        }

        private static void ValidateDefinition(in AnimationNetworkContentDefinition definition)
        {
            ValidateKind(definition.Kind);
            ValidateText(definition.StableKey, nameof(definition.StableKey), MaximumStableKeyLength);
            ValidateText(definition.Revision, nameof(definition.Revision), MaximumRevisionLength);
            if (definition.Layer >= AnimationRuntimeLimits.MaxLayers)
                throw new ArgumentOutOfRangeException(nameof(definition.Layer));
            if (definition.Loop != AnimationLoopMode.Clamp &&
                definition.Loop != AnimationLoopMode.Loop &&
                definition.Loop != AnimationLoopMode.PingPong)
            {
                throw new ArgumentOutOfRangeException(nameof(definition.Loop));
            }
            if (definition.SpeedQ16 == 0u || definition.SpeedQ16 > MaximumSpeedQ16)
                throw new ArgumentOutOfRangeException(nameof(definition.SpeedQ16));
            if (definition.RootMotionMode > 2)
                throw new ArgumentOutOfRangeException(nameof(definition.RootMotionMode));
            if ((definition.RootMotionAxes & ~0x0F) != 0)
                throw new ArgumentOutOfRangeException(nameof(definition.RootMotionAxes));
            if (definition.RootMotionStartQ16 > definition.RootMotionEndQ16)
                throw new ArgumentOutOfRangeException(nameof(definition.RootMotionStartQ16));
        }

        private static void ValidateKind(AnimationNetworkDefinitionKind kind)
        {
            if (kind != AnimationNetworkDefinitionKind.Clip &&
                kind != AnimationNetworkDefinitionKind.Choreography)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static void ValidateText(string value, string parameterName, int maximumLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Animation network text must be non-empty.", parameterName);
            if (value.Length > maximumLength)
                throw new ArgumentException($"Animation network text exceeds {maximumLength} characters.", parameterName);

            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                if (char.IsControl(character) || char.IsSurrogate(character))
                    throw new ArgumentException("Animation network text contains an invalid character.", parameterName);
            }
        }

        private static void NormalizeRootMotion(
            in AnimationNetworkContentDefinition definition,
            out byte mode,
            out byte axes,
            out uint positionScale,
            out ushort rotationScale,
            out ushort start,
            out ushort end)
        {
            if (definition.RootMotionMode == 0)
            {
                mode = 0;
                axes = 0;
                positionScale = 0u;
                rotationScale = 0;
                start = 0;
                end = 0;
                return;
            }

            mode = definition.RootMotionMode;
            axes = definition.RootMotionAxes;
            positionScale = definition.PositionScaleQ16;
            rotationScale = definition.RotationScaleQ16;
            start = definition.RootMotionStartQ16;
            end = definition.RootMotionEndQ16;
        }

        private readonly struct ContentKey : IEquatable<ContentKey>
        {
            private readonly AnimationNetworkDefinitionKind _kind;
            private readonly string _stableKey;

            public ContentKey(AnimationNetworkDefinitionKind kind, string stableKey)
            {
                _kind = kind;
                _stableKey = stableKey;
            }

            public bool Equals(ContentKey other)
            {
                return _kind == other._kind &&
                       string.Equals(_stableKey, other._stableKey, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) => obj is ContentKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((int)_kind * 397) ^ StringComparer.Ordinal.GetHashCode(_stableKey);
                }
            }
        }

        private sealed class EntryIdComparer : IComparer<AnimationNetworkContentEntry>
        {
            public static readonly EntryIdComparer Instance = new EntryIdComparer();

            public int Compare(AnimationNetworkContentEntry x, AnimationNetworkContentEntry y)
            {
                int result = x.DefinitionId.Value.CompareTo(y.DefinitionId.Value);
                return result != 0 ? result : x.Kind.CompareTo(y.Kind);
            }
        }
    }

    /// <summary>Immutable order-independent catalog for cold handshake construction and bounded lookup.</summary>
    public sealed class AnimationNetworkContentCatalog
    {
        private readonly AnimationNetworkContentEntry[] _entries;
        private readonly int _count;

        internal AnimationNetworkContentCatalog(AnimationNetworkContentEntry[] sortedEntries)
        {
            _entries = sortedEntries ?? throw new ArgumentNullException(nameof(sortedEntries));
            _count = sortedEntries.Length;
            ManifestHash = ComputeManifestHash(sortedEntries);
        }

        public int Count => _count;
        public ulong ManifestHash { get; }

        public AnimationNetworkContentEntry GetEntry(int index)
        {
            if ((uint)index >= (uint)_count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _entries[index];
        }

        public bool TryGet(AnimationDefinitionId id, out AnimationNetworkContentEntry entry)
        {
            if (!id.IsValid)
            {
                entry = default;
                return false;
            }

            int low = 0;
            int high = _count - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                ulong candidate = _entries[middle].DefinitionId.Value;
                if (candidate == id.Value)
                {
                    entry = _entries[middle];
                    return true;
                }

                if (candidate < id.Value)
                    low = middle + 1;
                else
                    high = middle - 1;
            }

            entry = default;
            return false;
        }

        public int CopyEntries(Span<AnimationNetworkContentEntry> destination)
        {
            int count = Math.Min(destination.Length, _count);
            _entries.AsSpan(0, count).CopyTo(destination);
            return count;
        }

        private static ulong ComputeManifestHash(AnimationNetworkContentEntry[] entries)
        {
            ulong hash = StableHash64.NonZeroFallback;
            hash = StableHash64.CombineUInt64LittleEndian(hash, (ulong)entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                AnimationNetworkContentEntry entry = entries[i];
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.DefinitionId.Value);
                hash = StableHash64.CombineUInt64LittleEndian(hash, (byte)entry.Kind);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RevisionHash);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.GameplayBindingId);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.Layer);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.SectionId);
                hash = StableHash64.CombineUInt64LittleEndian(hash, (byte)entry.Loop);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.SpeedQ16);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RootMotionMode);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RootMotionAxes);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.PositionScaleQ16);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RotationScaleQ16);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RootMotionStartQ16);
                hash = StableHash64.CombineUInt64LittleEndian(hash, entry.RootMotionEndQ16);
            }

            return StableHash64.EnsureNonZero(hash);
        }
    }
}
