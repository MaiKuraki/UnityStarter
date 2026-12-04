using System;

namespace CycloneGames.Networking.Serializer.MessagePack
{
    /// <summary>
    /// Immutable configuration for the Networking MessagePack profile.
    /// </summary>
    public sealed class MessagePackNetworkProfileSettings
    {
        public MessagePackNetworkProfileSettings(
            int maxDepth = MessagePackNetworkProfile.DefaultMaxDepth,
            long maxBufferedMessageSize = MessagePackNetworkProfile.DefaultMaxBufferedMessageSize,
            bool validateRequiredMembers = true,
            bool validateNullableAnnotations = true,
            bool throwOnLegacyFormatter = true,
            bool allowMessageProcessor = false)
        {
            if (maxDepth <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxDepth),
                    maxDepth,
                    "MessagePack depth must be positive.");
            }

            if (maxBufferedMessageSize <= 0
                || maxBufferedMessageSize > NetworkConstants.MaxMTU)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxBufferedMessageSize),
                    maxBufferedMessageSize,
                    $"MessagePack network buffer limit must be between 1 and {NetworkConstants.MaxMTU} bytes.");
            }

            MaxDepth = maxDepth;
            MaxBufferedMessageSize = maxBufferedMessageSize;
            ValidateRequiredMembers = validateRequiredMembers;
            ValidateNullableAnnotations = validateNullableAnnotations;
            ThrowOnLegacyFormatter = throwOnLegacyFormatter;
            AllowMessageProcessor = allowMessageProcessor;
        }

        public int MaxDepth { get; }

        public long MaxBufferedMessageSize { get; }

        public bool ValidateRequiredMembers { get; }

        public bool ValidateNullableAnnotations { get; }

        public bool ThrowOnLegacyFormatter { get; }

        public bool AllowMessageProcessor { get; }
    }
}
