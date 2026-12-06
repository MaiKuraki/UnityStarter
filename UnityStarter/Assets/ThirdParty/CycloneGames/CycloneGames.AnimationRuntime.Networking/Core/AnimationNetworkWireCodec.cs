using System;
using System.Buffers.Binary;
using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.AnimationRuntime.Networking
{
    public enum AnimationNetworkWireCodecResult : byte
    {
        Invalid = 0,
        Success = 1,
        DestinationTooSmall = 2,
        InvalidPayloadLength = 3,
        MalformedMessage = 4
    }

    /// <summary>Strict allocation-free little-endian codec for animation network intent.</summary>
    public static class AnimationNetworkWireCodec
    {
        public const int HandshakePayloadBytes = 28;
        public const int IntentPayloadBytes = 48;
        public const int AcknowledgementPayloadBytes = 28;
        public const int ResyncRequestPayloadBytes = 28;

        public static AnimationNetworkWireCodecResult TryWriteHandshake(
            in AnimationNetworkHandshake message,
            Span<byte> destination,
            out int bytesWritten)
        {
            bytesWritten = 0;
            if (!message.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;
            if (destination.Length < HandshakePayloadBytes)
                return AnimationNetworkWireCodecResult.DestinationTooSmall;

            WriteUInt64(destination, 0, message.ProtocolFingerprint);
            WriteUInt64(destination, 8, message.WireSchemaFingerprint);
            WriteUInt64(destination, 16, message.ContentCatalogHash);
            WriteUInt16(destination, 24, (ushort)message.SupportedFeatures);
            WriteUInt16(destination, 26, 0);
            bytesWritten = HandshakePayloadBytes;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryReadHandshake(
            ReadOnlySpan<byte> payload,
            out AnimationNetworkHandshake message)
        {
            message = default;
            if (payload.Length != HandshakePayloadBytes)
                return AnimationNetworkWireCodecResult.InvalidPayloadLength;
            if (ReadUInt16(payload, 26) != 0)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            var candidate = new AnimationNetworkHandshake(
                ReadUInt64(payload, 0),
                ReadUInt64(payload, 8),
                ReadUInt64(payload, 16),
                (AnimationNetworkFeatureFlags)ReadUInt16(payload, 24));
            if (!candidate.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            message = candidate;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryWriteIntent(
            in AnimationNetworkIntent message,
            Span<byte> destination,
            out int bytesWritten)
        {
            bytesWritten = 0;
            if (!message.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;
            if (destination.Length < IntentPayloadBytes)
                return AnimationNetworkWireCodecResult.DestinationTooSmall;

            destination[0] = 0;
            WriteUInt32(destination, 1, message.StreamEpoch);
            WriteUInt32(destination, 5, message.IntentGeneration);
            WriteUInt64(destination, 9, message.EntityId);
            WriteUInt64(destination, 17, message.DefinitionId.Value);
            WriteInt32(destination, 25, message.AuthoritativeStartTick);
            WriteUInt16(destination, 29, message.StartTickFractionQ16);
            WriteUInt32(destination, 31, message.SpeedQ16);
            WriteUInt32(destination, 35, message.SourceCommandId);
            WriteUInt16(destination, 39, message.SectionId);
            destination[41] = (byte)message.Operation;
            destination[42] = (byte)message.Loop;
            destination[43] = (byte)message.Flags;
            destination[44] = message.WeightQ8;
            destination[45] = 0;
            destination[46] = 0;
            destination[47] = 0;
            bytesWritten = IntentPayloadBytes;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryReadIntent(
            ReadOnlySpan<byte> payload,
            out AnimationNetworkIntent message)
        {
            message = default;
            if (payload.Length != IntentPayloadBytes)
                return AnimationNetworkWireCodecResult.InvalidPayloadLength;
            if (payload[0] != 0 || payload[45] != 0 || payload[46] != 0 || payload[47] != 0)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            var candidate = new AnimationNetworkIntent(
                ReadUInt32(payload, 1),
                ReadUInt32(payload, 5),
                ReadUInt64(payload, 9),
                new AnimationDefinitionId(ReadUInt64(payload, 17)),
                ReadInt32(payload, 25),
                ReadUInt16(payload, 29),
                ReadUInt32(payload, 31),
                ReadUInt32(payload, 35),
                ReadUInt16(payload, 39),
                payload[44],
                (AnimationNetworkIntentOperation)payload[41],
                (AnimationLoopMode)payload[42],
                (AnimationNetworkIntentFlags)payload[43]);
            if (!candidate.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            message = candidate;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryWriteAcknowledgement(
            in AnimationNetworkIntentAcknowledgement message,
            Span<byte> destination,
            out int bytesWritten)
        {
            bytesWritten = 0;
            if (!message.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;
            if (destination.Length < AcknowledgementPayloadBytes)
                return AnimationNetworkWireCodecResult.DestinationTooSmall;

            destination[0] = 0;
            WriteUInt32(destination, 1, message.StreamEpoch);
            WriteUInt32(destination, 5, message.IntentGeneration);
            WriteUInt64(destination, 9, message.EntityId);
            WriteUInt32(destination, 17, message.SourceCommandId);
            WriteInt32(destination, 21, message.AuthoritativeTick);
            destination[25] = (byte)message.Status;
            destination[26] = (byte)message.Flags;
            destination[27] = 0;
            bytesWritten = AcknowledgementPayloadBytes;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryReadAcknowledgement(
            ReadOnlySpan<byte> payload,
            out AnimationNetworkIntentAcknowledgement message)
        {
            message = default;
            if (payload.Length != AcknowledgementPayloadBytes)
                return AnimationNetworkWireCodecResult.InvalidPayloadLength;
            if (payload[0] != 0 || payload[27] != 0)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            var candidate = new AnimationNetworkIntentAcknowledgement(
                ReadUInt32(payload, 1),
                ReadUInt32(payload, 5),
                ReadUInt64(payload, 9),
                ReadUInt32(payload, 17),
                ReadInt32(payload, 21),
                (AnimationNetworkAcknowledgementStatus)payload[25],
                (AnimationNetworkAcknowledgementFlags)payload[26]);
            if (!candidate.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            message = candidate;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryWriteResyncRequest(
            in AnimationNetworkResyncRequest message,
            Span<byte> destination,
            out int bytesWritten)
        {
            bytesWritten = 0;
            if (!message.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;
            if (destination.Length < ResyncRequestPayloadBytes)
                return AnimationNetworkWireCodecResult.DestinationTooSmall;

            destination[0] = 0;
            WriteUInt32(destination, 1, message.StreamEpoch);
            WriteUInt32(destination, 5, message.RequestSequence);
            WriteUInt64(destination, 9, message.EntityId);
            WriteUInt32(destination, 17, message.ObservedIntentGeneration);
            WriteInt32(destination, 21, message.ObservedTick);
            destination[25] = (byte)message.Reason;
            destination[26] = 0;
            destination[27] = 0;
            bytesWritten = ResyncRequestPayloadBytes;
            return AnimationNetworkWireCodecResult.Success;
        }

        public static AnimationNetworkWireCodecResult TryReadResyncRequest(
            ReadOnlySpan<byte> payload,
            out AnimationNetworkResyncRequest message)
        {
            message = default;
            if (payload.Length != ResyncRequestPayloadBytes)
                return AnimationNetworkWireCodecResult.InvalidPayloadLength;
            if (payload[0] != 0 || payload[26] != 0 || payload[27] != 0)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            var candidate = new AnimationNetworkResyncRequest(
                ReadUInt32(payload, 1),
                ReadUInt32(payload, 5),
                ReadUInt64(payload, 9),
                ReadUInt32(payload, 17),
                ReadInt32(payload, 21),
                (AnimationNetworkResyncReason)payload[25]);
            if (!candidate.IsWellFormed)
                return AnimationNetworkWireCodecResult.MalformedMessage;

            message = candidate;
            return AnimationNetworkWireCodecResult.Success;
        }

        private static void WriteUInt16(Span<byte> destination, int offset, ushort value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(offset, 2), value);

        private static void WriteUInt32(Span<byte> destination, int offset, uint value) =>
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), value);

        private static void WriteInt32(Span<byte> destination, int offset, int value) =>
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(offset, 4), value);

        private static void WriteUInt64(Span<byte> destination, int offset, ulong value) =>
            BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(offset, 8), value);

        private static ushort ReadUInt16(ReadOnlySpan<byte> source, int offset) =>
            BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(offset, 2));

        private static uint ReadUInt32(ReadOnlySpan<byte> source, int offset) =>
            BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(offset, 4));

        private static int ReadInt32(ReadOnlySpan<byte> source, int offset) =>
            BinaryPrimitives.ReadInt32LittleEndian(source.Slice(offset, 4));

        private static ulong ReadUInt64(ReadOnlySpan<byte> source, int offset) =>
            BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(offset, 8));
    }
}
