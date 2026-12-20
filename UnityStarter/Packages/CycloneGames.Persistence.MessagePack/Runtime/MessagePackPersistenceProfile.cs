using System;
using System.Buffers;
using System.IO;
using System.Threading;
using MessagePack;

namespace CycloneGames.Persistence.MessagePack
{
    /// <summary>
    /// Owns the MessagePack serializer options and wire identity used by the Persistence provider.
    /// </summary>
    public sealed class MessagePackPersistenceProfile
    {
        public const int DefaultMaxDepth = 500;
        public const long DefaultMaxBufferedMessageSize = 64L * 1024 * 1024;

        private readonly MessagePackSerializerOptions _options;

        private MessagePackPersistenceProfile(
            MessagePackPersistenceProfileSettings settings,
            MessagePackSerializerOptions options)
        {
            Settings = settings;
            _options = options;
        }

        public MessagePackPersistenceProfileSettings Settings { get; }

        public string WireId => Settings.WireId;

        public int MaxDepth => Settings.MaxDepth;

        public long MaxBufferedMessageSize => Settings.MaxBufferedMessageSize;

        public static MessagePackPersistenceProfile CreateAot(
            string wireId,
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                new MessagePackPersistenceProfileSettings(
                    wireId,
                    maxDepth,
                    maxBufferedMessageSize));
        }

        public static MessagePackPersistenceProfile CreateAot(
            string wireId,
            MessagePackFormatterFactory additionalFactory,
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                new MessagePackPersistenceProfileSettings(
                    wireId,
                    maxDepth,
                    maxBufferedMessageSize),
                additionalFactory);
        }

        public static MessagePackPersistenceProfile CreateAot(
            MessagePackPersistenceProfileSettings settings,
            MessagePackFormatterFactory additionalFactory = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            MessagePackSerializerOptions options = MessagePackAdapterPolicy.CreateAotOptions(
                additionalFactory,
                settings);
            return new MessagePackPersistenceProfile(settings, options);
        }

        /// <summary>
        /// Advanced entry point for projects that own the complete MessagePack options.
        /// The options are still checked for hashing, positive limits, and absence of a processor.
        /// </summary>
        public static MessagePackPersistenceProfile CreateValidated(
            string wireId,
            MessagePackSerializerOptions options)
        {
            MessagePackPersistenceProfileSettings settings =
                MessagePackAdapterPolicy.CreateSettings(wireId, options);
            return new MessagePackPersistenceProfile(settings, options);
        }

        internal void Serialize<T>(
            IBufferWriter<byte> destination,
            in T value,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            MessagePackSerializer.Serialize(destination, value, _options);
            cancellationToken.ThrowIfCancellationRequested();
        }

        internal T Deserialize<T>(
            ReadOnlyMemory<byte> payload,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reader = new MessagePackReader(payload);
            T value = reader.Deserialize<T>(_options);
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.BytesRemaining != 0)
            {
                throw new InvalidDataException(
                    $"The MessagePack payload contains {reader.BytesRemaining} trailing bytes.");
            }

            return value;
        }

    }
}
