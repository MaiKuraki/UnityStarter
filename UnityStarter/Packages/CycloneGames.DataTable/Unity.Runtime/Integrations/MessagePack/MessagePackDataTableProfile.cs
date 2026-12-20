using System;
using System.IO;
using System.Threading;
using MessagePack;

namespace CycloneGames.DataTable.Unity.Integrations.MessagePack
{
    /// <summary>
    /// Owns the MessagePack serializer options and limits used by the DataTable adapter.
    /// </summary>
    public sealed class MessagePackDataTableProfile
    {
        public const int DefaultMaxDepth = 500;
        public const long DefaultMaxBufferedMessageSize = 64L * 1024 * 1024;

        private MessagePackDataTableProfile(
            MessagePackDataTableProfileSettings settings,
            MessagePackSerializerOptions options)
        {
            Settings = settings;
            SerializerOptions = options;
        }

        public MessagePackDataTableProfileSettings Settings { get; }

        public int MaxDepth => Settings.MaxDepth;

        public long MaxBufferedMessageSize => Settings.MaxBufferedMessageSize;

        internal MessagePackSerializerOptions SerializerOptions { get; }

        internal T Deserialize<T>(
            ReadOnlyMemory<byte> payload,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reader = new MessagePackReader(payload);
            T value = reader.Deserialize<T>(SerializerOptions);
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.BytesRemaining != 0)
            {
                throw new InvalidDataException(
                    $"MessagePack DataTable payload contains {reader.BytesRemaining} trailing bytes.");
            }

            return value;
        }

        public static MessagePackDataTableProfile CreateAot(
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                new MessagePackDataTableProfileSettings(maxDepth, maxBufferedMessageSize));
        }

        public static MessagePackDataTableProfile CreateAot(
            MessagePackFormatterFactory additionalFactory,
            int maxDepth = DefaultMaxDepth,
            long maxBufferedMessageSize = DefaultMaxBufferedMessageSize)
        {
            return CreateAot(
                new MessagePackDataTableProfileSettings(maxDepth, maxBufferedMessageSize),
                additionalFactory);
        }

        public static MessagePackDataTableProfile CreateAot(
            MessagePackDataTableProfileSettings settings,
            MessagePackFormatterFactory additionalFactory = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            MessagePackSerializerOptions options = MessagePackAdapterPolicy.CreateAotOptions(
                additionalFactory,
                settings);
            return new MessagePackDataTableProfile(settings, options);
        }

        /// <summary>
        /// Advanced entry point for projects that own the complete MessagePack options.
        /// The options are still checked for hashing, positive limits, and absence of a processor.
        /// </summary>
        public static MessagePackDataTableProfile CreateValidated(
            MessagePackSerializerOptions options)
        {
            MessagePackDataTableProfileSettings settings =
                MessagePackAdapterPolicy.CreateSettings(options);
            return new MessagePackDataTableProfile(settings, options);
        }
    }
}
