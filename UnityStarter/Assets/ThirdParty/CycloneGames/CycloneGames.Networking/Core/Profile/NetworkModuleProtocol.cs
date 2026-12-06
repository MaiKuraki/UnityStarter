using System;

namespace CycloneGames.Networking
{
    /// <summary>
    /// Runtime-facing operations for one immutable message-schema manifest.
    /// Codec and session-wide identity are represented by <see cref="NetworkSessionProtocol"/>.
    /// </summary>
    public sealed class NetworkModuleProtocol : INetworkProtocolContract
    {
        public NetworkModuleProtocol(NetworkProtocolManifest manifest)
        {
            Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        }

        public NetworkProtocolManifest Manifest { get; }

        public string Owner => Manifest.Owner;
        public string ProtocolId => Manifest.ProtocolId;
        public NetworkMessageIdRange MessageRange => Manifest.MessageRange;
        public ulong Fingerprint => Manifest.Fingerprint;

        /// <summary>True when <paramref name="messageId"/> belongs to this module's reserved id range.</summary>
        public bool ContainsMessageId(ushort messageId)
        {
            return MessageRange.Contains(messageId);
        }

        /// <summary>True when a peer advertises exactly the same module schema fingerprint.</summary>
        public bool MatchesFingerprint(ulong remoteFingerprint)
        {
            return remoteFingerprint == Fingerprint;
        }

        /// <summary>
        /// Resolve the message catalog from an endpoint's runtime context and register this module's manifest.
        /// Returns false when the endpoint does not expose a runtime context or a catalog service.
        /// </summary>
        public bool TryRegister(INetworkMessageEndpoint messageEndpoint)
        {
            if (messageEndpoint == null)
            {
                return false;
            }

            if (messageEndpoint is not INetworkRuntimeContextProvider provider || provider.RuntimeContext == null)
            {
                return false;
            }

            if (!provider.RuntimeContext.TryGetService(out INetworkMessageCatalog catalog))
            {
                return false;
            }

            Register(catalog);
            return true;
        }

        /// <summary>Register this module's full protocol manifest into <paramref name="catalog"/>.</summary>
        public void Register(INetworkMessageCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (!catalog.TryRegisterProtocolManifest(Manifest))
            {
                throw new InvalidOperationException(
                    $"Protocol manifest {Manifest.ProtocolId} conflicts with the message catalog.");
            }
        }

    }
}
