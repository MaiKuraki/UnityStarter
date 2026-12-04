using System;

namespace CycloneGames.DataTable.Unity.Integrations.MessagePack
{
    /// <summary>
    /// Immutable configuration for the package-local DataTable MessagePack profile.
    /// </summary>
    public sealed class MessagePackDataTableProfileSettings
    {
        public MessagePackDataTableProfileSettings(
            int maxDepth = MessagePackDataTableProfile.DefaultMaxDepth,
            long maxBufferedMessageSize = MessagePackDataTableProfile.DefaultMaxBufferedMessageSize,
            bool validateRequiredMembers = true,
            bool validateNullableAnnotations = true,
            bool throwOnLegacyFormatter = true)
        {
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

            MaxDepth = maxDepth;
            MaxBufferedMessageSize = maxBufferedMessageSize;
            ValidateRequiredMembers = validateRequiredMembers;
            ValidateNullableAnnotations = validateNullableAnnotations;
            ThrowOnLegacyFormatter = throwOnLegacyFormatter;
        }

        public int MaxDepth { get; }

        public long MaxBufferedMessageSize { get; }

        public bool ValidateRequiredMembers { get; }

        public bool ValidateNullableAnnotations { get; }

        public bool ThrowOnLegacyFormatter { get; }
    }
}
