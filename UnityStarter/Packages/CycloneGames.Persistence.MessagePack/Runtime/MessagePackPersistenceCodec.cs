using System;
using System.Buffers;
using System.Threading;

namespace CycloneGames.Persistence.MessagePack
{
    public sealed class MessagePackPersistenceCodec<T> : IPersistenceCodec<T>
    {
        private readonly MessagePackPersistenceProfile _profile;
        private readonly PersistenceCodecId _codecId;

        public MessagePackPersistenceCodec(MessagePackPersistenceProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (profile.MaxBufferedMessageSize > PersistenceLimits.HardMaximumPayloadBytes)
            {
                throw new ArgumentException(
                    "The MessagePack wire profile buffer limit cannot exceed the persistence hard payload limit.",
                    nameof(profile));
            }

            _profile = profile;
            _codecId = new PersistenceCodecId(profile.WireId);
        }

        public PersistenceCodecId CodecId => _codecId;

        public void Serialize(
            in T value,
            IBufferWriter<byte> destination,
            in PersistenceWriteContext context)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            _profile.Serialize(destination, in value, context.CancellationToken);
        }

        public T Deserialize(
            ReadOnlyMemory<byte> payload,
            in PersistenceReadContext context)
        {
            return _profile.Deserialize<T>(payload, context.CancellationToken);
        }
    }
}
