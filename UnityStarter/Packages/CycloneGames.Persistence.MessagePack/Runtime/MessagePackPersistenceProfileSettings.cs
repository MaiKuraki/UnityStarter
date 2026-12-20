using System;

namespace CycloneGames.Persistence.MessagePack
{
    /// <summary>
    /// Immutable configuration for a persistence MessagePack wire profile.
    /// </summary>
    public sealed class MessagePackPersistenceProfileSettings
    {
        public MessagePackPersistenceProfileSettings(
            string wireId,
            int maxDepth = MessagePackPersistenceProfile.DefaultMaxDepth,
            long maxBufferedMessageSize = MessagePackPersistenceProfile.DefaultMaxBufferedMessageSize,
            bool validateRequiredMembers = true,
            bool validateNullableAnnotations = true,
            bool throwOnLegacyFormatter = true)
        {
            _ = new PersistenceCodecId(wireId);
            if (maxDepth <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxDepth),
                    maxDepth,
                    "MessagePack depth must be positive.");
            }

            if (maxBufferedMessageSize <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxBufferedMessageSize),
                    maxBufferedMessageSize,
                    "MessagePack buffer limit must be positive.");
            }

            WireId = wireId;
            MaxDepth = maxDepth;
            MaxBufferedMessageSize = maxBufferedMessageSize;
            ValidateRequiredMembers = validateRequiredMembers;
            ValidateNullableAnnotations = validateNullableAnnotations;
            ThrowOnLegacyFormatter = throwOnLegacyFormatter;
        }

        public string WireId { get; }

        public int MaxDepth { get; }

        public long MaxBufferedMessageSize { get; }

        public bool ValidateRequiredMembers { get; }

        public bool ValidateNullableAnnotations { get; }

        public bool ThrowOnLegacyFormatter { get; }
    }
}
