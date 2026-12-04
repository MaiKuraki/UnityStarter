using System;
using CycloneGames.Hash.Core;

namespace CycloneGames.Networking.Serialization
{
    /// <summary>
    /// Stable wire compatibility identity for one serializer configuration.
    /// </summary>
    /// <remarks>
    /// This value participates in the session protocol fingerprint. It detects accidental
    /// codec mismatches and is not an authentication primitive. <see cref="ImplementationFingerprint"/>
    /// must change whenever formatter, framing, compression, or other wire-affecting behavior changes.
    /// </remarks>
    public readonly struct NetworkCodecContract : IEquatable<NetworkCodecContract>
    {
        private const ulong FNV_OFFSET_BASIS = Fnv1a64.OffsetBasis;
        private const ulong FNV_PRIME = Fnv1a64.Prime;

        private readonly string _codecId;

        public NetworkCodecContract(
            string codecId,
            uint wireVersion,
            ulong implementationFingerprint)
        {
            if (string.IsNullOrEmpty(codecId))
            {
                throw new ArgumentException("A codec id must not be null or empty.", nameof(codecId));
            }

            // Reuse the networking identifier grammar so the id is stable, ASCII-only,
            // and safe to include in diagnostics.
            NetworkMessageCatalog.ComputeAsciiFnv1a64(codecId);
            if (implementationFingerprint == 0UL)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(implementationFingerprint),
                    "A codec implementation fingerprint must be non-zero.");
            }

            _codecId = codecId;
            WireVersion = wireVersion;
            ImplementationFingerprint = implementationFingerprint;
            Fingerprint = ComputeFingerprint(codecId, wireVersion, implementationFingerprint);
        }

        /// <summary>Canonical codec family id, for example <c>messagepack</c>.</summary>
        public string CodecId => _codecId ?? string.Empty;

        /// <summary>Application-owned wire format version.</summary>
        public uint WireVersion { get; }

        /// <summary>Caller-owned fingerprint of all wire-affecting codec behavior.</summary>
        public ulong ImplementationFingerprint { get; }

        /// <summary>Fingerprint of the complete codec contract.</summary>
        public ulong Fingerprint { get; }

        /// <summary>False for the default value of the struct.</summary>
        public bool IsSpecified => !string.IsNullOrEmpty(_codecId);

        /// <summary>
        /// Computes a stable FNV-1a fingerprint for an ASCII implementation descriptor.
        /// The descriptor itself is not retained.
        /// </summary>
        public static ulong ComputeImplementationFingerprint(string descriptor)
        {
            if (string.IsNullOrEmpty(descriptor))
            {
                throw new ArgumentException(
                    "An implementation descriptor must not be null or empty.",
                    nameof(descriptor));
            }

            return NetworkMessageCatalog.ComputeAsciiFnv1a64(descriptor);
        }

        public bool Equals(NetworkCodecContract other)
        {
            return string.Equals(_codecId, other._codecId, StringComparison.Ordinal)
                   && WireVersion == other.WireVersion
                   && ImplementationFingerprint == other.ImplementationFingerprint;
        }

        public override bool Equals(object obj)
        {
            return obj is NetworkCodecContract other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _codecId == null ? 0 : StringComparer.Ordinal.GetHashCode(_codecId);
                hash = (hash * 397) ^ (int)WireVersion;
                hash = (hash * 397) ^ (int)ImplementationFingerprint;
                hash = (hash * 397) ^ (int)(ImplementationFingerprint >> 32);
                return hash;
            }
        }

        public override string ToString()
        {
            return IsSpecified
                ? CodecId + "/" + WireVersion + "/" + Fingerprint.ToString("X16")
                : "unspecified";
        }

        public static bool operator ==(NetworkCodecContract left, NetworkCodecContract right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(NetworkCodecContract left, NetworkCodecContract right)
        {
            return !left.Equals(right);
        }

        private static ulong ComputeFingerprint(
            string codecId,
            uint wireVersion,
            ulong implementationFingerprint)
        {
            ulong hash = FNV_OFFSET_BASIS;
            hash = Combine(hash, NetworkMessageCatalog.ComputeAsciiFnv1a64(codecId));
            hash = Combine(hash, wireVersion);
            hash = Combine(hash, implementationFingerprint);
            return hash == 0UL ? FNV_OFFSET_BASIS : hash;
        }

        private static ulong Combine(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= value & 0xFFu;
                hash *= FNV_PRIME;
                hash ^= (value >> 8) & 0xFFu;
                hash *= FNV_PRIME;
                hash ^= (value >> 16) & 0xFFu;
                hash *= FNV_PRIME;
                hash ^= value >> 24;
                hash *= FNV_PRIME;
                return hash;
            }
        }

        private static ulong Combine(ulong hash, ulong value)
        {
            unchecked
            {
                for (int index = 0; index < sizeof(ulong); index++)
                {
                    hash ^= (byte)(value >> (index * 8));
                    hash *= FNV_PRIME;
                }

                return hash;
            }
        }
    }
}
