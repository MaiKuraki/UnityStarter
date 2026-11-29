using System;

namespace CycloneGames.Networking
{
    /// <summary>
    /// Delivery intent of a message, independent of the transport channel that carries it.
    /// A manifest validates the declared channel against this intent, so a presentation-only
    /// payload cannot be registered on a reliable ordered channel and silently stall the
    /// stream behind a lost packet.
    /// </summary>
    public enum NetworkMessageSemantics : byte
    {
        /// <summary>
        /// No declared intent. The channel is used as written and is not validated.
        /// Reserved for relay or diagnostic routes whose delivery contract lives elsewhere.
        /// </summary>
        Unspecified = 0,

        /// <summary>
        /// Connection establishment, capability negotiation, and resynchronization requests.
        /// </summary>
        Session = 1,

        /// <summary>
        /// Intent that mutates authoritative state, such as an ability activation request.
        /// </summary>
        Command = 2,

        /// <summary>
        /// Authoritative outcome of a previously accepted command.
        /// </summary>
        CommandResult = 3,

        /// <summary>
        /// Batched state records. Chunks are independent, so a retransmitted chunk must not
        /// block later chunks from different regions.
        /// </summary>
        StateDelta = 4,

        /// <summary>
        /// Delivery confirmation for a state stream.
        /// </summary>
        Acknowledgement = 5,

        /// <summary>
        /// Presentation-only feedback. Dropping one changes what the player sees and hears,
        /// never what the simulation contains.
        /// </summary>
        VisualCue = 6,
    }

    /// <summary>
    /// Maps declared intent to the channels that can honour it.
    /// </summary>
    public static class NetworkMessageSemanticsPolicy
    {
        /// <summary>
        /// Channel used when a message is registered by semantics alone.
        /// </summary>
        public static NetworkChannel PreferredChannel(NetworkMessageSemantics semantics)
        {
            switch (semantics)
            {
                case NetworkMessageSemantics.Session:
                case NetworkMessageSemantics.Command:
                case NetworkMessageSemantics.CommandResult:
                case NetworkMessageSemantics.Acknowledgement:
                    return NetworkChannel.Reliable;
                case NetworkMessageSemantics.StateDelta:
                    return NetworkChannel.ReliableUnordered;
                case NetworkMessageSemantics.VisualCue:
                    return NetworkChannel.UnreliableSequenced;
                default:
                    return NetworkChannel.Reliable;
            }
        }

        /// <summary>
        /// Whether the channel preserves the guarantees the semantics require.
        /// State deltas may fall back to Reliable when a backend lacks ReliableUnordered;
        /// that costs latency on unrelated chunks but keeps the payload intact.
        /// </summary>
        public static bool IsChannelAllowed(NetworkMessageSemantics semantics, NetworkChannel channel)
        {
            switch (semantics)
            {
                case NetworkMessageSemantics.Unspecified:
                    return true;

                case NetworkMessageSemantics.Session:
                case NetworkMessageSemantics.Command:
                case NetworkMessageSemantics.CommandResult:
                case NetworkMessageSemantics.Acknowledgement:
                    return channel == NetworkChannel.Reliable;

                case NetworkMessageSemantics.StateDelta:
                    return channel == NetworkChannel.ReliableUnordered
                           || channel == NetworkChannel.Reliable;

                case NetworkMessageSemantics.VisualCue:
                    return channel == NetworkChannel.Unreliable
                           || channel == NetworkChannel.UnreliableSequenced;

                default:
                    return false;
            }
        }
    }
}
