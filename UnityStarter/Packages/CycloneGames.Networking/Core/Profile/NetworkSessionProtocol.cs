using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CycloneGames.Hash.Core;
using CycloneGames.Networking.Serialization;

namespace CycloneGames.Networking
{
    /// <summary>
    /// Complete session wire contract: one codec identity plus a conflict-free set of module manifests.
    /// </summary>
    public sealed class NetworkSessionProtocol : INetworkProtocolContract
    {
        private const ulong FNV_OFFSET_BASIS = Fnv1a64.OffsetBasis;
        private const ulong FNV_PRIME = Fnv1a64.Prime;

        private static readonly Comparison<NetworkProtocolManifest> ManifestOrder =
            (left, right) => StringComparer.Ordinal.Compare(left.ProtocolId, right.ProtocolId);

        private readonly NetworkProtocolManifest[] _manifests;
        private readonly ReadOnlyCollection<NetworkProtocolManifest> _readOnlyManifests;

        public NetworkSessionProtocol(
            NetworkCodecContract codecContract,
            params NetworkProtocolManifest[] manifests)
        {
            if (!codecContract.IsSpecified)
            {
                throw new ArgumentException(
                    "A session protocol requires a specified codec contract.",
                    nameof(codecContract));
            }

            if (manifests == null || manifests.Length == 0)
            {
                throw new ArgumentException(
                    "A session protocol requires at least one module manifest.",
                    nameof(manifests));
            }

            _manifests = (NetworkProtocolManifest[])manifests.Clone();
            int messageCapacity = 0;
            for (int index = 0; index < _manifests.Length; index++)
            {
                NetworkProtocolManifest manifest = _manifests[index];
                if (manifest == null)
                {
                    throw new ArgumentException(
                        "Session manifests must not contain null entries.",
                        nameof(manifests));
                }

                messageCapacity = checked(messageCapacity + manifest.Messages.Count);
            }

            // Session identity is order-independent, so hash and expose manifests by stable protocol id.
            Array.Sort(_manifests, ManifestOrder);
            ValidateNoDuplicateProtocolIds();
            ValidateNoMessageConflicts(messageCapacity);

            _readOnlyManifests = Array.AsReadOnly(_manifests);
            CodecContract = codecContract;
            ManifestFingerprint = ComputeManifestFingerprint();
            Fingerprint = ComputeSessionFingerprint(ManifestFingerprint, codecContract);
        }

        public NetworkCodecContract CodecContract { get; }

        public IReadOnlyList<NetworkProtocolManifest> Manifests => _readOnlyManifests;

        /// <summary>Order-independent fingerprint of the module manifest set.</summary>
        public ulong ManifestFingerprint { get; }

        /// <summary>Order-independent fingerprint of manifests plus codec identity.</summary>
        public ulong Fingerprint { get; }

        public bool MatchesFingerprint(ulong remoteFingerprint)
        {
            return remoteFingerprint == Fingerprint;
        }

        public bool ContainsMessageId(ushort messageId)
        {
            for (int index = 0; index < _manifests.Length; index++)
            {
                if (_manifests[index].MessageRange.Contains(messageId))
                {
                    return true;
                }
            }

            return false;
        }

        private void ValidateNoDuplicateProtocolIds()
        {
            var protocolIds = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < _manifests.Length; index++)
            {
                if (!protocolIds.Add(_manifests[index].ProtocolId))
                {
                    throw new ArgumentException(
                        $"Duplicate session protocol id '{_manifests[index].ProtocolId}'.",
                        nameof(_manifests));
                }
            }
        }

        private void ValidateNoMessageConflicts(int messageCapacity)
        {
            // Reuse the runtime catalog's ID and range validation instead of duplicating those rules.
            var catalog = new NetworkMessageCatalog(
                Math.Max(0, messageCapacity),
                _manifests.Length);
            for (int index = 0; index < _manifests.Length; index++)
            {
                if (!catalog.TryRegisterProtocolManifest(_manifests[index]))
                {
                    throw new ArgumentException(
                        $"Session manifest '{_manifests[index].ProtocolId}' conflicts with another module.",
                        nameof(_manifests));
                }
            }
        }

        private ulong ComputeManifestFingerprint()
        {
            ulong hash = FNV_OFFSET_BASIS;
            hash = Combine(hash, (ulong)_manifests.Length);
            for (int index = 0; index < _manifests.Length; index++)
            {
                hash = Combine(hash, _manifests[index].Fingerprint);
            }

            return hash == 0UL ? FNV_OFFSET_BASIS : hash;
        }

        private static ulong ComputeSessionFingerprint(
            ulong manifestFingerprint,
            NetworkCodecContract codecContract)
        {
            ulong hash = manifestFingerprint;
            hash = Combine(hash, codecContract.Fingerprint);
            return hash == 0UL ? manifestFingerprint : hash;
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
