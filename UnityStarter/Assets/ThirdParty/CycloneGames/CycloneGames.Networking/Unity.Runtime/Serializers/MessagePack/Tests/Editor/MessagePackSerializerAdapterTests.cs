using System;
using System.IO;
using CycloneGames.Networking;
using CycloneGames.Networking.Security;
using CycloneGames.Networking.Serialization;
using MessagePack;
using NUnit.Framework;
using MessagePackAdapter = CycloneGames.Networking.Serializer.MessagePack.MessagePackSerializerAdapter;
using MessagePackNetworkProfile = CycloneGames.Networking.Serializer.MessagePack.MessagePackNetworkProfile;
using MessagePackNetworkProfileSettings = CycloneGames.Networking.Serializer.MessagePack.MessagePackNetworkProfileSettings;

namespace CycloneGames.Networking.Tests.Editor.Serializers.MessagePack
{
    [TestFixture]
    public sealed class MessagePackSerializerAdapterTests
    {
        [Test]
        public void Adapter_RoundTripsGeneratedStruct()
        {
            var adapter = new MessagePackAdapter();
            var expected = new NetworkMessage { Id = 17, Enabled = true };
            var buffer = new byte[256];

            adapter.Serialize(in expected, buffer, 0, out int writtenBytes);
            NetworkMessage actual = adapter.Deserialize<NetworkMessage>(
                new ReadOnlySpan<byte>(buffer, 0, writtenBytes));

            Assert.That(actual.Id, Is.EqualTo(expected.Id));
            Assert.That(actual.Enabled, Is.EqualTo(expected.Enabled));
        }

        [Test]
        public void Adapter_RejectsOversizedFrameBeforeDeserialization()
        {
            var adapter = new MessagePackAdapter();
            var payload = new byte[NetworkConstants.MaxMTU + 1];

            Assert.Throws<InvalidDataException>(() =>
                adapter.Deserialize<NetworkMessage>(payload));
        }

        [Test]
        public void Adapter_DirectPathAcceptsExactlySizedDestination()
        {
            var adapter = new MessagePackAdapter();
            var expected = new NetworkMessage { Id = 18, Enabled = false };
            var measurement = new byte[256];
            adapter.Serialize(in expected, measurement, 0, out int payloadLength);
            var exact = new byte[payloadLength];

            adapter.Serialize(in expected, exact, 0, out int writtenBytes);
            NetworkMessage actual = adapter.Deserialize<NetworkMessage>(
                new ReadOnlySpan<byte>(exact, 0, writtenBytes));

            Assert.AreEqual(payloadLength, writtenBytes);
            Assert.AreEqual(expected.Id, actual.Id);
            Assert.AreEqual(expected.Enabled, actual.Enabled);
        }

        [Test]
        public void Constructor_RejectsNullProfile()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new MessagePackAdapter(null));
        }

        [Test]
        public void Profile_RejectsWeakBaseSelectionAndInvalidLimits()
        {
            Assert.Throws<ArgumentException>(() =>
                MessagePackNetworkProfile.CreateAot(MessagePackFormatterFactory.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackNetworkProfile.CreateAot(maxDepth: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackNetworkProfile.CreateAot(maxBufferedMessageSize: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackNetworkProfile.CreateAot(
                    maxBufferedMessageSize: NetworkConstants.MaxMTU + 1L));
        }

        [Test]
        public void Profile_AllowsExplicitMessageProcessorOptIn()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming();
            var codecContract = new NetworkCodecContract(
                "messagepack",
                1,
                NetworkCodecContract.ComputeImplementationFingerprint(
                    "messagepack-network-framed-v1"));
            var settings = new MessagePackNetworkProfileSettings(
                maxDepth: 32,
                maxBufferedMessageSize: 4096,
                allowMessageProcessor: true);
            MessagePackNetworkProfile profile = MessagePackNetworkProfile.CreateAot(
                codecContract,
                settings,
                processor: processed.MessageProcessor);
            var adapter = new MessagePackAdapter(profile);
            var expected = new NetworkMessage { Id = 21, Enabled = true };
            var buffer = new byte[256];

            adapter.Serialize(in expected, buffer, 0, out int writtenBytes);
            NetworkMessage actual = adapter.Deserialize<NetworkMessage>(
                new ReadOnlySpan<byte>(buffer, 0, writtenBytes));

            Assert.That(actual.Id, Is.EqualTo(expected.Id));
            Assert.That(actual.Enabled, Is.EqualTo(expected.Enabled));
            Assert.That(profile.Settings.AllowMessageProcessor, Is.True);
            Assert.That(profile.CodecContract, Is.EqualTo(codecContract));
        }

        [Test]
        public void CreateValidated_RequiresExplicitProcessorOptIn()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming() with
                {
                    MaxBufferedMessageSize = NetworkConstants.MaxMTU
                };
            var codecContract = new NetworkCodecContract(
                "messagepack",
                1,
                NetworkCodecContract.ComputeImplementationFingerprint(
                    "messagepack-network-processed-v1"));

            Assert.Throws<ArgumentException>(() =>
                MessagePackNetworkProfile.CreateValidated(
                    codecContract,
                    processed));

            MessagePackNetworkProfile profile = MessagePackNetworkProfile.CreateValidated(
                codecContract,
                processed,
                allowMessageProcessor: true);
            Assert.That(profile.Settings.AllowMessageProcessor, Is.True);
        }

        [Test]
        public void CreateValidated_RejectsNetworkOversizedOptions()
        {
            var codecContract = new NetworkCodecContract(
                "messagepack",
                1,
                NetworkCodecContract.ComputeImplementationFingerprint(
                    "messagepack-network-oversized-v1"));
            MessagePackSerializerOptions oversized =
                MessagePackSerializerOptions.DefaultAot with
                {
                    MaxBufferedMessageSize = NetworkConstants.MaxMTU + 1L
                };

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackNetworkProfile.CreateValidated(
                    codecContract,
                    oversized));
        }

        [Test]
        public void CustomWireConfiguration_RequiresExplicitCodecContract()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming();
            var settings = new MessagePackNetworkProfileSettings(
                allowMessageProcessor: true);

            Assert.Throws<ArgumentException>(() =>
                MessagePackNetworkProfile.CreateAot(
                    settings,
                    processor: processed.MessageProcessor));
        }

        [Test]
        public void CustomWireConfiguration_RejectsBuiltInCodecContract()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming();
            var settings = new MessagePackNetworkProfileSettings(
                allowMessageProcessor: true);

            Assert.Throws<ArgumentException>(() =>
                MessagePackNetworkProfile.CreateAot(
                    MessagePackNetworkProfile.DefaultCodecContract,
                    settings,
                    processor: processed.MessageProcessor));
        }

        [Test]
        public void Adapter_ExposesCodecContractForProtocolComposition()
        {
            var adapter = new MessagePackAdapter();
            NetworkCodecContract contract =
                ((INetCodecContractProvider)adapter).CodecContract;

            Assert.That(contract.IsSpecified, Is.True);
            Assert.That(contract.CodecId, Is.EqualTo("messagepack"));
            Assert.That(
                contract,
                Is.EqualTo(MessagePackNetworkProfile.DefaultCodecContract));
        }

        [Test]
        public void DefaultCodecContract_HasStableWireFingerprint()
        {
            Assert.AreEqual(
                0x64E498B18509F598UL,
                MessagePackNetworkProfile.DefaultCodecContract.Fingerprint);
        }

        [Test]
        public void CanonicalDeserializer_RejectsTrailingBytes()
        {
            var adapter = new MessagePackAdapter();
            var value = new NetworkMessage { Id = 37, Enabled = true };
            var buffer = new byte[128];
            adapter.Serialize(in value, buffer, 0, out int writtenBytes);
            buffer[writtenBytes] = 0xC0;

            var canonical = (INetFrameSerializer)adapter;
            Assert.Throws<InvalidDataException>(() =>
                canonical.DeserializeFrame<NetworkMessage>(
                    new ReadOnlyMemory<byte>(buffer, 0, writtenBytes + 1)));
        }

        [Test]
        public void MessagePayload_ScopedCanonicalDeserialization_Works()
        {
            var adapter = new MessagePackAdapter();
            var expected = new NetworkMessage { Id = 38, Enabled = true };
            var buffer = new byte[128];
            adapter.Serialize(in expected, buffer, 0, out int writtenBytes);
            var header = new NetworkEnvelopeHeader(
                77,
                NetworkChannel.Reliable,
                writtenBytes,
                sequence: 1u,
                checksum: 0u);
            NetworkMessagePayload payload = NetworkMessagePayload.FromMemory(
                null,
                NetworkMessageDirection.ServerToClient,
                in header,
                new ReadOnlyMemory<byte>(buffer, 0, writtenBytes));

            NetworkMessage actual =
                payload.DeserializeFrame<NetworkMessage>(adapter);

            Assert.AreEqual(expected.Id, actual.Id);
            Assert.AreEqual(expected.Enabled, actual.Enabled);
        }

        [Test]
        public void CanonicalDeserializer_WarmedPath_DoesNotAllocate()
        {
            var adapter = new MessagePackAdapter();
            var canonical = (INetFrameSerializer)adapter;
            var buffer = new byte[64];
            int value = 123456;
            adapter.Serialize(in value, buffer, 0, out int writtenBytes);
            var memory = new ReadOnlyMemory<byte>(buffer, 0, writtenBytes);

            for (int index = 0; index < 32; index++)
            {
                canonical.DeserializeFrame<int>(memory);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int index = 0; index < 2048; index++)
            {
                canonical.DeserializeFrame<int>(memory);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
        }

        [Test]
        public void Serialize_WarmedDirectPath_DoesNotAllocate()
        {
            var adapter = new MessagePackAdapter();
            var value = new NetworkMessage { Id = 31, Enabled = true };
            var buffer = new byte[256];

            for (int index = 0; index < 32; index++)
            {
                adapter.Serialize(in value, buffer, 0, out _);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int index = 0; index < 2048; index++)
            {
                adapter.Serialize(in value, buffer, 0, out _);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
        }
    }

    [MessagePackObject]
    public struct NetworkMessage
    {
        [Key(0)]
        public int Id;

        [Key(1)]
        public bool Enabled;
    }
}
