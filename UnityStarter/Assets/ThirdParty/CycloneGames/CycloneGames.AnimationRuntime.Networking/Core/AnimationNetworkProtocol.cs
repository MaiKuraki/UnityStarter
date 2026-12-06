using System;
using CycloneGames.Networking;

namespace CycloneGames.AnimationRuntime.Networking
{
    [Flags]
    public enum AnimationNetworkFeatureFlags : ushort
    {
        None = 0,
        IntentStream = 1 << 0,
        PredictionCorrelation = 1 << 1,
        AuthorityResync = 1 << 2,
        RootMotionPolicy = 1 << 3
    }

    public enum AnimationNetworkHandshakeResult : byte
    {
        Invalid = 0,
        Compatible = 1,
        Malformed = 2,
        ProtocolFingerprintMismatch = 3,
        WireSchemaMismatch = 4,
        ContentCatalogMismatch = 5,
        RequiredFeatureMissing = 6
    }

    /// <summary>Exact session compatibility declaration exchanged before animation intent traffic is accepted.</summary>
    public readonly struct AnimationNetworkHandshake : INetworkProtocolHandshakeMessage,
        IEquatable<AnimationNetworkHandshake>
    {
        public readonly ulong ProtocolFingerprint;
        public readonly ulong WireSchemaFingerprint;
        public readonly ulong ContentCatalogHash;
        public readonly AnimationNetworkFeatureFlags SupportedFeatures;

        public AnimationNetworkHandshake(
            ulong protocolFingerprint,
            ulong wireSchemaFingerprint,
            ulong contentCatalogHash,
            AnimationNetworkFeatureFlags supportedFeatures)
        {
            ProtocolFingerprint = protocolFingerprint;
            WireSchemaFingerprint = wireSchemaFingerprint;
            ContentCatalogHash = contentCatalogHash;
            SupportedFeatures = supportedFeatures;
        }

        ulong INetworkProtocolHandshakeMessage.ProtocolFingerprint => ProtocolFingerprint;
        ulong INetworkProtocolHandshakeMessage.DomainStateHash => ContentCatalogHash;

        public bool IsWellFormed => AnimationNetworkProtocol.IsWellFormed(in this);

        public bool Equals(AnimationNetworkHandshake other)
        {
            return ProtocolFingerprint == other.ProtocolFingerprint &&
                   WireSchemaFingerprint == other.WireSchemaFingerprint &&
                   ContentCatalogHash == other.ContentCatalogHash &&
                   SupportedFeatures == other.SupportedFeatures;
        }

        public override bool Equals(object obj) => obj is AnimationNetworkHandshake other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = ProtocolFingerprint.GetHashCode();
                hash = (hash * 397) ^ WireSchemaFingerprint.GetHashCode();
                hash = (hash * 397) ^ ContentCatalogHash.GetHashCode();
                hash = (hash * 397) ^ (int)SupportedFeatures;
                return hash;
            }
        }

        public static bool operator ==(AnimationNetworkHandshake left, AnimationNetworkHandshake right) =>
            left.Equals(right);

        public static bool operator !=(AnimationNetworkHandshake left, AnimationNetworkHandshake right) =>
            !left.Equals(right);
    }

    /// <summary>Immutable message catalog, limits and fail-closed handshake for animation network intent.</summary>
    public static class AnimationNetworkProtocol
    {
        public const string MessageOwner = "CycloneGames.AnimationRuntime";
        public const ushort MessageIdBase = 12000;
        public const ushort MessageIdMax = 12099;

        public const ushort HandshakeMessageId = MessageIdBase;
        public const ushort PredictedIntentMessageId = MessageIdBase + 1;
        public const ushort AuthoritativeIntentMessageId = MessageIdBase + 2;
        public const ushort IntentAcknowledgementMessageId = MessageIdBase + 3;
        public const ushort ResyncRequestMessageId = MessageIdBase + 4;
        public const ushort AuthoritativeResyncMessageId = MessageIdBase + 5;

        public const uint MaximumSpeedQ16 = AnimationNetworkContentCatalogBuilder.MaximumSpeedQ16;

        public const AnimationNetworkFeatureFlags SupportedFeatures =
            AnimationNetworkFeatureFlags.IntentStream |
            AnimationNetworkFeatureFlags.PredictionCorrelation |
            AnimationNetworkFeatureFlags.AuthorityResync |
            AnimationNetworkFeatureFlags.RootMotionPolicy;

        private const string HandshakeContractId = "AnimationNetworkHandshake";
        private const string PredictedIntentContractId = "AnimationPredictedIntent";
        private const string AuthoritativeIntentContractId = "AnimationAuthoritativeIntent";
        private const string AcknowledgementContractId = "AnimationIntentAcknowledgement";
        private const string ResyncRequestContractId = "AnimationResyncRequest";
        private const string AuthoritativeResyncContractId = "AnimationAuthoritativeResync";

        private const string HandshakeWireSchema =
            "AnimationNetworkHandshake|ProtocolFingerprint:u64le|WireSchemaFingerprint:u64le|" +
            "ContentCatalogHash:u64le|Features:u16le|Reserved:u16|size:28";
        private const string IntentWireSchema =
            "AnimationIntent|Reserved:u8|Epoch:u32le|Generation:u32le|Entity:u64le|Definition:u64le|" +
            "StartTick:i32le|StartFractionQ16:u16le|SpeedQ16:u32le|SourceCommand:u32le|Section:u16le|" +
            "Operation:u8|Loop:u8|Flags:u8|WeightQ8:u8|Reserved:3*u8|size:48";
        private const string AcknowledgementWireSchema =
            "AnimationIntentAcknowledgement|Reserved:u8|Epoch:u32le|Generation:u32le|Entity:u64le|" +
            "SourceCommand:u32le|AuthoritativeTick:i32le|Status:u8|Flags:u8|Reserved:u8|size:28";
        private const string ResyncRequestWireSchema =
            "AnimationResyncRequest|Reserved:u8|Epoch:u32le|RequestSequence:u32le|Entity:u64le|" +
            "ObservedGeneration:u32le|ObservedTick:i32le|Reason:u8|Reserved:2*u8|size:28";
        private const string EnumWireSchema =
            "Operation:u8:1..4|Loop:u8:0..2|IntentFlags:u8:0..15|AckStatus:u8:1..6|AckFlags:u8:0..7|" +
            "ResyncReason:u8:1..6|Features:u16:0..15";

        private static readonly NetworkMessageDescriptor[] DeclaredMessages =
        {
            Describe(HandshakeMessageId, HandshakeContractId, NetworkMessageSemantics.Session,
                AnimationNetworkWireCodec.HandshakePayloadBytes),
            Describe(PredictedIntentMessageId, PredictedIntentContractId, NetworkMessageSemantics.Command,
                AnimationNetworkWireCodec.IntentPayloadBytes),
            Describe(AuthoritativeIntentMessageId, AuthoritativeIntentContractId, NetworkMessageSemantics.VisualCue,
                AnimationNetworkWireCodec.IntentPayloadBytes),
            Describe(IntentAcknowledgementMessageId, AcknowledgementContractId,
                NetworkMessageSemantics.Acknowledgement, AnimationNetworkWireCodec.AcknowledgementPayloadBytes),
            Describe(ResyncRequestMessageId, ResyncRequestContractId, NetworkMessageSemantics.Session,
                AnimationNetworkWireCodec.ResyncRequestPayloadBytes),
            Describe(AuthoritativeResyncMessageId, AuthoritativeResyncContractId, NetworkMessageSemantics.Session,
                AnimationNetworkWireCodec.IntentPayloadBytes)
        };

        public static readonly ulong WireSchemaFingerprint = ComputeWireSchemaFingerprint();
        public static readonly NetworkModuleProtocol Module = new NetworkModuleProtocol(CreateProtocolManifest());
        public static readonly NetworkProtocolManifest DefaultManifest = Module.Manifest;
        public static readonly NetworkMessageIdRange MessageRange = Module.MessageRange;
        public static readonly ulong ProtocolFingerprint = Module.Fingerprint;

        public static bool IsAnimationMessageId(ushort messageId) => Module.ContainsMessageId(messageId);

        public static void RegisterMessageCatalog(INetworkMessageCatalog catalog) => Module.Register(catalog);

        public static bool TryRegisterMessageCatalog(INetworkMessageEndpoint endpoint) =>
            Module.TryRegister(endpoint);

        public static AnimationNetworkHandshake CreateHandshake(
            ulong contentCatalogHash,
            AnimationNetworkFeatureFlags features = SupportedFeatures)
        {
            if (contentCatalogHash == 0UL)
                throw new ArgumentOutOfRangeException(nameof(contentCatalogHash));
            if ((features & ~SupportedFeatures) != 0)
                throw new ArgumentOutOfRangeException(nameof(features));

            return new AnimationNetworkHandshake(
                ProtocolFingerprint,
                WireSchemaFingerprint,
                contentCatalogHash,
                features);
        }

        public static bool IsWellFormed(in AnimationNetworkHandshake handshake)
        {
            return handshake.ProtocolFingerprint != 0UL &&
                   handshake.WireSchemaFingerprint != 0UL &&
                   handshake.ContentCatalogHash != 0UL &&
                   (handshake.SupportedFeatures & ~SupportedFeatures) == 0;
        }

        public static AnimationNetworkHandshakeResult Negotiate(
            in AnimationNetworkHandshake remote,
            ulong localContentCatalogHash,
            AnimationNetworkFeatureFlags requiredFeatures)
        {
            if (localContentCatalogHash == 0UL)
                throw new ArgumentOutOfRangeException(nameof(localContentCatalogHash));
            if ((requiredFeatures & ~SupportedFeatures) != 0)
                throw new ArgumentOutOfRangeException(nameof(requiredFeatures));
            if (!IsWellFormed(in remote))
                return AnimationNetworkHandshakeResult.Malformed;
            if (remote.ProtocolFingerprint != ProtocolFingerprint)
                return AnimationNetworkHandshakeResult.ProtocolFingerprintMismatch;
            if (remote.WireSchemaFingerprint != WireSchemaFingerprint)
                return AnimationNetworkHandshakeResult.WireSchemaMismatch;
            if (remote.ContentCatalogHash != localContentCatalogHash)
                return AnimationNetworkHandshakeResult.ContentCatalogMismatch;
            if ((remote.SupportedFeatures & requiredFeatures) != requiredFeatures)
                return AnimationNetworkHandshakeResult.RequiredFeatureMissing;
            return AnimationNetworkHandshakeResult.Compatible;
        }

        public static NetworkChannel ChannelFor(ushort messageId)
        {
            switch (messageId)
            {
                case HandshakeMessageId:
                case IntentAcknowledgementMessageId:
                case ResyncRequestMessageId:
                case AuthoritativeResyncMessageId:
                    return NetworkChannel.Reliable;
                case PredictedIntentMessageId:
                    return NetworkChannel.Reliable;
                case AuthoritativeIntentMessageId:
                    return NetworkChannel.UnreliableSequenced;
                default:
                    throw new ArgumentOutOfRangeException(nameof(messageId));
            }
        }

        public static NetworkProtocolManifest CreateProtocolManifest()
        {
            var builder = new NetworkProtocolManifestBuilder(MessageOwner, MessageIdBase, MessageIdMax)
            {
                ProtocolId = "CycloneGames.AnimationRuntime.Networking"
            };
            builder
                .SetMetadata("module", "AnimationRuntime")
                .SetMetadata("scope", "presentation-intent")
                .SetMetadata("wireSchemaFingerprint", WireSchemaFingerprint.ToString("X16"));
            for (int i = 0; i < DeclaredMessages.Length; i++)
                builder.Add(DeclaredMessages[i]);
            return builder.Build();
        }

        private static NetworkMessageDescriptor Describe(
            ushort messageId,
            string contractId,
            NetworkMessageSemantics semantics,
            int maxPayloadBytes)
        {
            return new NetworkMessageDescriptor(
                messageId,
                contractId,
                MessageOwner,
                NetworkProtocolManifest.ComputeSchemaHash(contractId),
                NetworkMessageSemanticsPolicy.PreferredChannel(semantics),
                maxPayloadBytes,
                semantics);
        }

        private static ulong ComputeWireSchemaFingerprint()
        {
            const ulong prime = 1099511628211UL;
            ulong hash = 14695981039346656037UL;
            hash = Append(hash, HandshakeWireSchema, prime);
            hash = Append(hash, IntentWireSchema, prime);
            hash = Append(hash, AcknowledgementWireSchema, prime);
            hash = Append(hash, ResyncRequestWireSchema, prime);
            hash = Append(hash, EnumWireSchema, prime);
            return hash == 0UL ? 14695981039346656037UL : hash;
        }

        private static ulong Append(ulong hash, string value, ulong prime)
        {
            unchecked
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char character = value[i];
                    if (character > 0x7F)
                        throw new InvalidOperationException("Animation network schema descriptors must be ASCII.");
                    hash ^= (byte)character;
                    hash *= prime;
                }

                hash ^= 0xFF;
                return hash * prime;
            }
        }
    }
}
