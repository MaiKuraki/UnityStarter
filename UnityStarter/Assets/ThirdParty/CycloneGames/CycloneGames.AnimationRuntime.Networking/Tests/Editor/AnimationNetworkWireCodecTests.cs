using System;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Networking;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkWireCodecTests
    {
        [Test]
        public void IntentRoundTripUsesTheCanonicalLittleEndianSchema()
        {
            var intent = new AnimationNetworkIntent(
                streamEpoch: 0x01020304u,
                intentGeneration: 5u,
                entityId: 0x1122334455667788UL,
                definitionId: new AnimationDefinitionId(0xAABBCCDDEEFF0011UL),
                authoritativeStartTick: 10,
                startTickFractionQ16: 0x2222,
                speedQ16: 0x00030000u,
                sourceCommandId: 0x33333333u,
                sectionId: 0x4444,
                weightQ8: 255,
                operation: AnimationNetworkIntentOperation.Begin,
                loop: AnimationLoopMode.Loop,
                flags: AnimationNetworkIntentFlags.Predicted);
            byte[] payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes];

            AnimationNetworkWireCodecResult writeResult =
                AnimationNetworkWireCodec.TryWriteIntent(in intent, payload, out int written);

            Assert.That(writeResult, Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(written, Is.EqualTo(AnimationNetworkWireCodec.IntentPayloadBytes));
            Assert.That(payload[0], Is.EqualTo(0));
            Assert.That(payload.AsSpan(1, 4).ToArray(), Is.EqualTo(new byte[] { 0x04, 0x03, 0x02, 0x01 }));
            Assert.That(payload.AsSpan(5, 4).ToArray(), Is.EqualTo(new byte[] { 0x05, 0x00, 0x00, 0x00 }));
            Assert.That(payload.AsSpan(9, 8).ToArray(),
                Is.EqualTo(new byte[] { 0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11 }));
            Assert.That(payload.AsSpan(17, 8).ToArray(),
                Is.EqualTo(new byte[] { 0x11, 0x00, 0xFF, 0xEE, 0xDD, 0xCC, 0xBB, 0xAA }));
            Assert.That(payload.AsSpan(25, 4).ToArray(), Is.EqualTo(new byte[] { 0x0A, 0x00, 0x00, 0x00 }));
            Assert.That(payload.AsSpan(29, 2).ToArray(), Is.EqualTo(new byte[] { 0x22, 0x22 }));
            Assert.That(payload.AsSpan(31, 4).ToArray(), Is.EqualTo(new byte[] { 0x00, 0x00, 0x03, 0x00 }));
            Assert.That(payload.AsSpan(35, 4).ToArray(), Is.EqualTo(new byte[] { 0x33, 0x33, 0x33, 0x33 }));
            Assert.That(payload.AsSpan(39, 2).ToArray(), Is.EqualTo(new byte[] { 0x44, 0x44 }));
            Assert.That(payload[41], Is.EqualTo((byte)AnimationNetworkIntentOperation.Begin));
            Assert.That(payload[42], Is.EqualTo((byte)AnimationLoopMode.Loop));
            Assert.That(payload[43], Is.EqualTo((byte)AnimationNetworkIntentFlags.Predicted));
            Assert.That(payload[44], Is.EqualTo(255));
            Assert.That(payload[45], Is.EqualTo(0));
            Assert.That(payload[46], Is.EqualTo(0));
            Assert.That(payload[47], Is.EqualTo(0));

            AnimationNetworkWireCodecResult readResult =
                AnimationNetworkWireCodec.TryReadIntent(payload, out AnimationNetworkIntent decoded);

            Assert.That(readResult, Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(decoded, Is.EqualTo(intent));
        }

        [Test]
        public void CodecRejectsWrongLengthUnknownEnumsAndNonZeroReservedBytes()
        {
            var valid = new AnimationNetworkIntent(
                1u,
                1u,
                1UL,
                new AnimationDefinitionId(2UL),
                0,
                0,
                65536u,
                1u,
                0,
                255,
                AnimationNetworkIntentOperation.Begin,
                AnimationLoopMode.Clamp,
                AnimationNetworkIntentFlags.None);
            byte[] payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteIntent(in valid, payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));

            Assert.That(
                AnimationNetworkWireCodec.TryReadIntent(payload.AsSpan(0, payload.Length - 1), out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.InvalidPayloadLength));

            payload[41] = byte.MaxValue;
            Assert.That(
                AnimationNetworkWireCodec.TryReadIntent(payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.MalformedMessage));

            payload[41] = (byte)AnimationNetworkIntentOperation.Begin;
            payload[45] = 1;
            Assert.That(
                AnimationNetworkWireCodec.TryReadIntent(payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.MalformedMessage));
        }

        [Test]
        public void DeterministicFuzzCorpusRejectsEveryWrongPayloadLength()
        {
            byte[] corpus = new byte[97];
            for (int i = 0; i < corpus.Length; i++)
            {
                for (int length = 0; length < corpus.Length; length++)
                {
                    if (length == AnimationNetworkWireCodec.IntentPayloadBytes)
                        continue;

                    AnimationNetworkWireCodecResult result =
                        AnimationNetworkWireCodec.TryReadIntent(
                            corpus.AsSpan(0, length),
                            out _);
                    Assert.That(
                        result,
                        Is.EqualTo(AnimationNetworkWireCodecResult.InvalidPayloadLength),
                        "length " + length + " must not enter the intent decoder");
                }
            }
        }

        [Test]
        public void HandshakeAcknowledgementAndResyncRoundTrip()
        {
            var handshake = new AnimationNetworkHandshake(
                1UL,
                2UL,
                3UL,
                AnimationNetworkFeatureFlags.IntentStream |
                AnimationNetworkFeatureFlags.AuthorityResync);
            byte[] payload = new byte[AnimationNetworkWireCodec.HandshakePayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteHandshake(in handshake, payload, out int handshakeBytes),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(handshakeBytes, Is.EqualTo(AnimationNetworkWireCodec.HandshakePayloadBytes));
            Assert.That(
                AnimationNetworkWireCodec.TryReadHandshake(payload, out AnimationNetworkHandshake decodedHandshake),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(decodedHandshake, Is.EqualTo(handshake));

            var acknowledgement = new AnimationNetworkIntentAcknowledgement(
                4u,
                5u,
                6UL,
                7u,
                8,
                AnimationNetworkAcknowledgementStatus.Accepted,
                AnimationNetworkAcknowledgementFlags.Authoritative);
            payload = new byte[AnimationNetworkWireCodec.AcknowledgementPayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteAcknowledgement(
                    in acknowledgement,
                    payload,
                    out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(
                AnimationNetworkWireCodec.TryReadAcknowledgement(
                    payload,
                    out AnimationNetworkIntentAcknowledgement decodedAcknowledgement),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(decodedAcknowledgement, Is.EqualTo(acknowledgement));

            var resync = new AnimationNetworkResyncRequest(
                9u,
                10u,
                11UL,
                12u,
                13,
                AnimationNetworkResyncReason.MissingIntent);
            payload = new byte[AnimationNetworkWireCodec.ResyncRequestPayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteResyncRequest(in resync, payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(
                AnimationNetworkWireCodec.TryReadResyncRequest(
                    payload,
                    out AnimationNetworkResyncRequest decodedResync),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            Assert.That(decodedResync, Is.EqualTo(resync));
        }

        [Test]
        public void ProtocolRegistersTheDedicatedMessageRangeAndRejectsCompatibilityMismatch()
        {
            var catalog = new NetworkMessageCatalog();
            AnimationNetworkProtocol.RegisterMessageCatalog(catalog);
            AnimationNetworkProtocol.RegisterMessageCatalog(catalog);

            Assert.That(catalog.ManifestCount, Is.EqualTo(1));
            Assert.That(AnimationNetworkProtocol.DefaultManifest.Messages.Count, Is.EqualTo(6));
            Assert.That(
                AnimationNetworkProtocol.MessageRange.Contains(
                    AnimationNetworkProtocol.AuthoritativeIntentMessageId),
                Is.True);

            AnimationNetworkHandshake local = AnimationNetworkProtocol.CreateHandshake(
                0x123456789ABCDEF0UL,
                AnimationNetworkFeatureFlags.IntentStream |
                AnimationNetworkFeatureFlags.AuthorityResync);
            Assert.That(
                AnimationNetworkProtocol.Negotiate(
                    in local,
                    0x123456789ABCDEF0UL,
                    local.SupportedFeatures),
                Is.EqualTo(AnimationNetworkHandshakeResult.Compatible));
            Assert.That(
                AnimationNetworkProtocol.Negotiate(
                    in local,
                    0x123456789ABCDEF1UL,
                    local.SupportedFeatures),
                Is.EqualTo(AnimationNetworkHandshakeResult.ContentCatalogMismatch));
        }
    }
}
