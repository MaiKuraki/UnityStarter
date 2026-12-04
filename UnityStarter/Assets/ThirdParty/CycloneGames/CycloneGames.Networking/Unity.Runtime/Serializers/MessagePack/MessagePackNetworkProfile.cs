using System;
using System.Buffers;
using System.IO;
using CycloneGames.Networking.Serialization;
using MessagePack;
using MessagePack.Unity;

namespace CycloneGames.Networking.Serializer.MessagePack
{
    /// <summary>
    /// Owns MessagePack serializer options, limits, and wire identity for the Networking adapter.
    /// </summary>
    public sealed class MessagePackNetworkProfile : INetCodecContractProvider
    {
        public const int DefaultMaxDepth = 64;
        public const long DefaultMaxBufferedMessageSize = NetworkConstants.MaxMTU;

        private const string CODEC_ID = "messagepack";
        private const uint CODEC_WIRE_VERSION = 1;
        private const string DEFAULT_IMPLEMENTATION_DESCRIPTOR =
            "messagepack-csharp-4-aot-unity-formatters-no-processor";

        /// <summary>
        /// Contract for the built-in AOT resolver with Unity formatters and no MessageProcessor.
        /// </summary>
        public static NetworkCodecContract DefaultCodecContract { get; } =
            new NetworkCodecContract(
                CODEC_ID,
                CODEC_WIRE_VERSION,
                NetworkCodecContract.ComputeImplementationFingerprint(
                    DEFAULT_IMPLEMENTATION_DESCRIPTOR));

        private MessagePackNetworkProfile(
            MessagePackNetworkProfileSettings settings,
            MessagePackSerializerOptions options,
            NetworkCodecContract codecContract)
        {
            Settings = settings;
            SerializerOptions = options;
            CodecContract = codecContract;
        }

        public MessagePackNetworkProfileSettings Settings { get; }

        public NetworkCodecContract CodecContract { get; }

        public int MaxDepth => Settings.MaxDepth;

        public long MaxBufferedMessageSize => Settings.MaxBufferedMessageSize;

        public int MaxPayloadSize => checked((int)Settings.MaxBufferedMessageSize);

        internal MessagePackSerializerOptions SerializerOptions { get; }

        public static MessagePackNetworkProfile CreateAot(
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                new MessagePackNetworkProfileSettings(
                    maxDepth: maxDepth,
                    maxBufferedMessageSize: maxBufferedMessageSize));
        }

        public static MessagePackNetworkProfile CreateAot(
            MessagePackFormatterFactory additionalFactory,
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            if (additionalFactory != null
                && !ReferenceEquals(additionalFactory, UnityFormatterFactory.Instance))
            {
                throw new ArgumentException(
                    "A custom formatter factory requires an explicit NetworkCodecContract.",
                    nameof(additionalFactory));
            }

            return CreateAot(
                DefaultCodecContract,
                new MessagePackNetworkProfileSettings(
                    maxDepth: maxDepth,
                    maxBufferedMessageSize: maxBufferedMessageSize),
                additionalFactory);
        }

        public static MessagePackNetworkProfile CreateAot(
            MessagePackNetworkProfileSettings settings,
            MessagePackFormatterFactory additionalFactory = null,
            MessagePackMessageProcessor processor = null)
        {
            if (!IsDefaultImplementation(additionalFactory, processor))
            {
                throw new ArgumentException(
                    "Custom formatter factories and MessageProcessors require an explicit NetworkCodecContract.");
            }

            return CreateAot(DefaultCodecContract, settings, additionalFactory, processor);
        }

        public static MessagePackNetworkProfile CreateAot(
            NetworkCodecContract codecContract,
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                codecContract,
                new MessagePackNetworkProfileSettings(
                    maxDepth: maxDepth,
                    maxBufferedMessageSize: maxBufferedMessageSize));
        }

        public static MessagePackNetworkProfile CreateAot(
            NetworkCodecContract codecContract,
            MessagePackNetworkProfileSettings settings,
            MessagePackFormatterFactory additionalFactory = null,
            MessagePackMessageProcessor processor = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!codecContract.IsSpecified)
            {
                throw new ArgumentException(
                    "MessagePack network profiles require an explicit codec contract.",
                    nameof(codecContract));
            }

            if (!IsDefaultImplementation(additionalFactory, processor)
                && codecContract == DefaultCodecContract)
            {
                throw new ArgumentException(
                    "Custom MessagePack wire behavior must use a distinct NetworkCodecContract.",
                    nameof(codecContract));
            }

            MessagePackSerializerOptions options = MessagePackAdapterPolicy.CreateAotOptions(
                additionalFactory ?? UnityFormatterFactory.Instance,
                settings,
                processor);
            return new MessagePackNetworkProfile(settings, options, codecContract);
        }

        /// <summary>
        /// Advanced entry point for projects that own the complete MessagePack options.
        /// MessageProcessor is accepted only when explicitly enabled.
        /// </summary>
        public static MessagePackNetworkProfile CreateValidated(
            NetworkCodecContract codecContract,
            MessagePackSerializerOptions options,
            bool allowMessageProcessor = false)
        {
            if (!codecContract.IsSpecified)
            {
                throw new ArgumentException(
                    "MessagePack network profiles require an explicit codec contract.",
                    nameof(codecContract));
            }

            if (codecContract == DefaultCodecContract)
            {
                throw new ArgumentException(
                    "CreateValidated requires a distinct NetworkCodecContract. Use CreateAot for the built-in profile.",
                    nameof(codecContract));
            }

            MessagePackNetworkProfileSettings settings =
                MessagePackAdapterPolicy.CreateSettings(
                    options,
                    allowMessageProcessor);
            return new MessagePackNetworkProfile(settings, options, codecContract);
        }

        internal T DeserializeFrame<T>(ReadOnlySpan<byte> payload) where T : struct
        {
            return MessagePackSerializer.Deserialize<T>(payload, SerializerOptions);
        }

        internal T DeserializeFrame<T>(ReadOnlyMemory<byte> payload) where T : struct
        {
            if (SerializerOptions.MessageProcessor != null)
            {
                // A MessageProcessor owns framing/compression and therefore owns the complete
                // message boundary. Its decoder must reject malformed trailing framing itself.
                return MessagePackSerializer.Deserialize<T>(payload.Span, SerializerOptions);
            }

            using var reader = new MessagePackReader(payload);
            T value = reader.Deserialize<T>(SerializerOptions);
            if (!reader.End)
            {
                throw new InvalidDataException(
                    $"MessagePack payload contains {reader.BytesRemaining} trailing bytes.");
            }

            return value;
        }

        internal void Serialize<T>(IBufferWriter<byte> destination, in T value) where T : struct
        {
            MessagePackSerializer.Serialize(destination, value, SerializerOptions);
        }

        private static bool IsDefaultImplementation(
            MessagePackFormatterFactory additionalFactory,
            MessagePackMessageProcessor processor)
        {
            return processor == null
                   && (additionalFactory == null
                       || ReferenceEquals(additionalFactory, UnityFormatterFactory.Instance));
        }
    }
}
