using System;
using MessagePack;

namespace CycloneGames.Networking.Serializer.MessagePack
{
    internal static class MessagePackAdapterPolicy
    {
        internal static MessagePackSerializerOptions CreateAotOptions(
            MessagePackFormatterFactory additionalFactory,
            MessagePackNetworkProfileSettings settings,
            MessagePackMessageProcessor processor)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (processor != null && !settings.AllowMessageProcessor)
            {
                throw new ArgumentException(
                    "The network MessagePack profile must opt in before accepting a MessageProcessor.",
                    nameof(processor));
            }

            if (additionalFactory != null && IsBuiltInBaseFactory(additionalFactory))
            {
                throw new ArgumentException(
                    "Pass only an additional formatter factory. The profile owns the DefaultAot base chain.",
                    nameof(additionalFactory));
            }

            MessagePackFormatterFactory factory = additionalFactory == null
                ? MessagePackFormatterFactory.DefaultAot
                : MessagePackFormatterFactory.Combine(
                    additionalFactory,
                    MessagePackFormatterFactory.DefaultAot);

            var resolver = new MessagePackFormatterResolver(factory)
            {
                HashFloodingResistant = true,
                ThrowOnLegacyFormatter = settings.ThrowOnLegacyFormatter,
                ValidateRequiredMembers = settings.ValidateRequiredMembers,
                ValidateNullableAnnotations = settings.ValidateNullableAnnotations
            };

            return new MessagePackSerializerOptions(resolver)
            {
                MessageProcessor = processor,
                MaxDepth = settings.MaxDepth,
                MaxBufferedMessageSize = settings.MaxBufferedMessageSize
            };
        }

        internal static MessagePackNetworkProfileSettings CreateSettings(
            MessagePackSerializerOptions options,
            bool allowMessageProcessor)
        {
            ValidateOptions(options, allowMessageProcessor);
            MessagePackFormatterResolver resolver = options.Resolver;
            return new MessagePackNetworkProfileSettings(
                options.MaxDepth,
                options.MaxBufferedMessageSize,
                resolver.ValidateRequiredMembers,
                resolver.ValidateNullableAnnotations,
                resolver.ThrowOnLegacyFormatter,
                options.MessageProcessor != null);
        }

        internal static void ValidateOptions(
            MessagePackSerializerOptions options,
            bool allowMessageProcessor)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (!allowMessageProcessor && options.MessageProcessor != null)
            {
                throw new ArgumentException(
                    "The network MessagePack profile does not allow a MessageProcessor.",
                    nameof(options));
            }

            MessagePackFormatterResolver resolver = options.Resolver;
            if (resolver == null || !resolver.HashFloodingResistant)
            {
                throw new ArgumentException(
                    "MessagePack options must use a hash-flooding-resistant resolver.",
                    nameof(options));
            }

            if (options.MaxDepth <= 0 || options.MaxBufferedMessageSize <= 0)
            {
                throw new ArgumentException(
                    "MessagePack MaxDepth and MaxBufferedMessageSize must be positive.",
                    nameof(options));
            }
        }

        private static bool IsBuiltInBaseFactory(MessagePackFormatterFactory factory)
        {
            return ReferenceEquals(factory, MessagePackFormatterFactory.Default)
                || ReferenceEquals(factory, MessagePackFormatterFactory.DefaultAot)
                || ReferenceEquals(factory, MessagePackFormatterFactory.DotNetOptimized)
                || ReferenceEquals(factory, MessagePackFormatterFactory.DotNetOptimizedAot);
        }
    }
}
