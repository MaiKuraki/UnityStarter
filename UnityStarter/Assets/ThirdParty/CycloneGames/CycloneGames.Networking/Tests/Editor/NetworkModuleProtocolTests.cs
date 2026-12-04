using System;
using CycloneGames.Networking.Serialization;
using CycloneGames.Networking.Security;
using NUnit.Framework;

namespace CycloneGames.Networking.Tests.Editor
{

    public sealed class NetworkModuleProtocolTests
    {
        private const ushort RangeMin = 20000;
        private const ushort RangeMax = 20099;
        private const ushort PrimaryMessageId = RangeMin;

        private static NetworkModuleProtocol CreateProtocol()
        {
            var builder = new NetworkProtocolManifestBuilder(
                "CycloneGames.Tests.ProtocolModule",
                RangeMin,
                RangeMax)
            {
                ProtocolId = "CycloneGames.Tests.Protocol",
            };

            builder.AddMessage("ProtocolTestMessage", PrimaryMessageId, 0xDFBC8C7F244165D4UL);

            return new NetworkModuleProtocol(builder.Build());
        }

        [Test]
        public void ContainsMessageId_RespectsRange()
        {
            NetworkModuleProtocol protocol = CreateProtocol();

            Assert.IsTrue(protocol.ContainsMessageId(RangeMin));
            Assert.IsTrue(protocol.ContainsMessageId(RangeMax));
            Assert.IsFalse(protocol.ContainsMessageId((ushort)(RangeMax + 1)));
        }


        [Test]
        public void Register_RegistersManifestMessagesIntoCatalog()
        {
            NetworkModuleProtocol protocol = CreateProtocol();
            var catalog = new NetworkMessageCatalog();

            protocol.Register(catalog);

            Assert.AreEqual(1, catalog.MessageCount);
            Assert.AreEqual(1, catalog.ManifestCount);
            Assert.IsTrue(catalog.TryGet(PrimaryMessageId, out _));
            Assert.AreEqual(protocol.Manifest.Fingerprint, protocol.Fingerprint);
        }

        [Test]
        public void Register_DoesNotPartiallyMutateCatalog_WhenRangeConflicts()
        {
            NetworkModuleProtocol protocol = CreateProtocol();
            var catalog = new NetworkMessageCatalog();
            NetworkProtocolManifest conflict = new NetworkProtocolManifestBuilder(
                    "CycloneGames.Tests.ConflictingModule",
                    (ushort)(RangeMin + 50),
                    (ushort)(RangeMax + 50))
                .AddMessage(
                    "ProtocolTestMessage",
                    (ushort)(RangeMin + 50),
                    0xDFBC8C7F244165D4UL)
                .Build();
            Assert.IsTrue(catalog.TryRegisterProtocolManifest(conflict));

            Assert.Throws<InvalidOperationException>(() => protocol.Register(catalog));

            Assert.AreEqual(1, catalog.MessageCount);
            Assert.AreEqual(1, catalog.ManifestCount);
        }

        [Test]
        public void Build_Rejects_NonAscii_Stable_Identifiers()
        {
            var builder = new NetworkProtocolManifestBuilder("CycloneGames.Tests.ProtocolModule", RangeMin, RangeMax)
            {
                ProtocolId = "CycloneGames.Tests.协议"
            };
            builder.AddMessage("ProtocolTestMessage", PrimaryMessageId, 0xDFBC8C7F244165D4UL);

            Assert.Throws<ArgumentException>(() => builder.Build());
        }

        [Test]
        public void Build_Rejects_Payload_Budget_Larger_Than_Maximum_Frame()
        {
            var builder = new NetworkProtocolManifestBuilder("CycloneGames.Tests.ProtocolModule", RangeMin, RangeMax);
            builder.AddMessage(
                "ProtocolTestMessage",
                PrimaryMessageId,
                0xDFBC8C7F244165D4UL,
                maxPayloadSize: NetworkConstants.MaxMTU - NetworkWireProtocol.HeaderLength + 1);

            Assert.Throws<ArgumentException>(() => builder.Build());
        }

    }

    public sealed class NetworkMessageHandlerRegistryTests
    {
        [Test]
        public void Dispatch_ExposesValidatedHeaderDirectionAndCanonicalBytes()
        {
            const ushort messageId = 1234;
            var registry = new NetworkMessageHandlerRegistry();
            byte[] bytes = { 3, 1, 4, 1, 5 };
            var header = new NetworkEnvelopeHeader(
                messageId,
                NetworkChannel.Unreliable,
                bytes.Length,
                sequence: 27u,
                checksum: 91u,
                flags: NetworkMessageFlags.Ordered);
            int callCount = 0;

            using NetworkMessageHandlerLease lease = registry.Register(
                messageId,
                (in NetworkMessagePayload payload) =>
                {
                    callCount++;
                    Assert.AreEqual(messageId, payload.Header.MessageId);
                    Assert.AreEqual(NetworkChannel.Unreliable, payload.Header.Channel);
                    Assert.AreEqual(27u, payload.Header.Sequence);
                    Assert.AreEqual(NetworkMessageDirection.ServerToClient, payload.Direction);
                    Assert.IsNull(payload.Connection);
                    Assert.IsTrue(payload.Bytes.SequenceEqual(bytes));
                });

            var message = new NetworkMessagePayload(
                null,
                NetworkMessageDirection.ServerToClient,
                in header,
                bytes);

            Assert.IsTrue(registry.TryDispatch(in message));
            Assert.AreEqual(1, callCount);
        }

        [Test]
        public void Dispatch_CanExposeCanonicalMemoryWithoutCopy()
        {
            const ushort messageId = 1235;
            var registry = new NetworkMessageHandlerRegistry();
            byte[] bytes = { 2, 7, 1, 8 };
            var header = new NetworkEnvelopeHeader(
                messageId,
                NetworkChannel.Reliable,
                bytes.Length,
                sequence: 28u,
                checksum: 92u);
            bool sawCanonicalPayload = false;

            using NetworkMessageHandlerLease lease = registry.Register(
                messageId,
                (in NetworkMessagePayload payload) =>
                {
                    sawCanonicalPayload = payload.HasCanonicalMemory
                                          && payload.DeserializeFrame<int>(
                                              new TestFrameSerializer()) == bytes.Length;
                });

            var message = NetworkMessagePayload.FromMemory(
                null,
                NetworkMessageDirection.ClientToServer,
                in header,
                new ReadOnlyMemory<byte>(bytes));

            Assert.IsTrue(registry.TryDispatch(in message));
            Assert.IsTrue(sawCanonicalPayload);
        }

        [Test]
        public void Register_DuplicateMessageId_FailsFast()
        {
            var registry = new NetworkMessageHandlerRegistry();
            using NetworkMessageHandlerLease lease = registry.Register(7, IgnorePayload);

            Assert.Throws<InvalidOperationException>(() => registry.Register(7, IgnorePayload));
            Assert.AreEqual(1, registry.Count);
        }

        [Test]
        public void Register_CapacityIsBoundedAndReleasedLeaseFreesSlot()
        {
            var registry = new NetworkMessageHandlerRegistry(capacity: 1, maxHandlers: 1);
            NetworkMessageHandlerLease first = registry.Register(7, IgnorePayload);

            Assert.Throws<InvalidOperationException>(() => registry.Register(8, IgnorePayload));
            first.Dispose();

            using NetworkMessageHandlerLease second = registry.Register(8, IgnorePayload);
            Assert.AreEqual(1, registry.Count);
            Assert.AreEqual(1, registry.MaxHandlers);
        }

        [Test]
        public void Lease_StaleCopyAndRepeatedDispose_CannotRemoveNewGeneration()
        {
            var registry = new NetworkMessageHandlerRegistry();
            NetworkMessageHandlerLease first = registry.Register(9, IgnorePayload);
            NetworkMessageHandlerLease staleCopy = first;
            first.Dispose();

            int secondCallCount = 0;
            NetworkMessageHandlerLease second = registry.Register(
                9,
                (in NetworkMessagePayload _) => secondCallCount++);
            staleCopy.Dispose();

            byte[] bytes = { 1 };
            var header = new NetworkEnvelopeHeader(9, NetworkChannel.Reliable, 1, 1u, 0u);
            var message = new NetworkMessagePayload(
                null,
                NetworkMessageDirection.ClientToServer,
                in header,
                bytes);
            Assert.IsTrue(registry.TryDispatch(in message));
            Assert.AreEqual(1, secondCallCount);

            second.Dispose();
            second.Dispose();
            Assert.IsFalse(registry.TryDispatch(in message));
            Assert.AreEqual(0, registry.Count);
        }

        [Test]
        public void Dispatch_WarmedEditorMonoPath_DoesNotAllocate()
        {
            var registry = new NetworkMessageHandlerRegistry();
            int callCount = 0;
            using NetworkMessageHandlerLease lease = registry.Register(
                11,
                (in NetworkMessagePayload _) => callCount++);
            byte[] bytes = { 8, 9 };
            var header = new NetworkEnvelopeHeader(11, NetworkChannel.Reliable, bytes.Length, 1u, 0u);
            var message = new NetworkMessagePayload(
                null,
                NetworkMessageDirection.ClientToServer,
                in header,
                bytes);

            registry.TryDispatch(in message);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2048; i++)
                registry.TryDispatch(in message);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0L, allocated);
            Assert.AreEqual(2049, callCount);
        }

        private static void IgnorePayload(in NetworkMessagePayload payload)
        {
        }

        private sealed class TestFrameSerializer : INetFrameSerializer
        {
            public T DeserializeFrame<T>(ReadOnlyMemory<byte> data) where T : struct
            {
                return (T)(object)data.Length;
            }
        }
    }

    public sealed class NetworkCodecContractTests
    {
        [Test]
        public void Contract_IsDeterministicAndValidatesCodecId()
        {
            ulong implementation =
                NetworkCodecContract.ComputeImplementationFingerprint(
                    "messagepack-profile-v1");
            var first = new NetworkCodecContract("messagepack", 1, implementation);
            var second = new NetworkCodecContract("messagepack", 1, implementation);

            Assert.AreEqual(first, second);
            Assert.IsTrue(first.IsSpecified);
            Assert.AreNotEqual(0UL, first.Fingerprint);
            Assert.Throws<ArgumentException>(
                () => new NetworkCodecContract(string.Empty, 1, implementation));
            Assert.Throws<ArgumentException>(
                () => new NetworkCodecContract("MessagePack Profile", 1, implementation));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new NetworkCodecContract("messagepack", 1, 0UL));
        }

        [Test]
        public void Contract_DefaultValueIsUnspecified()
        {
            var contract = default(NetworkCodecContract);

            Assert.IsFalse(contract.IsSpecified);
            Assert.AreEqual(string.Empty, contract.CodecId);
            Assert.AreEqual(0UL, contract.Fingerprint);
        }
    }

    public sealed class NetworkSessionProtocolTests
    {
        private static NetworkCodecContract CreateCodec(string profile)
        {
            return new NetworkCodecContract(
                "messagepack",
                1,
                NetworkCodecContract.ComputeImplementationFingerprint(profile));
        }

        private static NetworkProtocolManifest CreateManifest(
            string owner,
            ushort minMessageId,
            ushort maxMessageId)
        {
            const string contractId = "SessionProtocolMessage";
            return new NetworkProtocolManifestBuilder(
                    owner,
                    minMessageId,
                    maxMessageId)
                .AddMessage(
                    contractId,
                    minMessageId,
                    NetworkProtocolManifest.ComputeSchemaHash(contractId))
                .Build();
        }

        [Test]
        public void SessionFingerprint_ChangesWithCodecContract()
        {
            NetworkProtocolManifest manifest =
                CreateManifest("CycloneGames.Tests.SessionA", 22000, 22099);
            var first = new NetworkSessionProtocol(
                CreateCodec("session-codec-a"),
                manifest);
            var second = new NetworkSessionProtocol(
                CreateCodec("session-codec-b"),
                manifest);

            Assert.AreEqual(first.ManifestFingerprint, second.ManifestFingerprint);
            Assert.AreNotEqual(first.Fingerprint, second.Fingerprint);
        }

        [Test]
        public void SessionFingerprint_IsIndependentOfManifestOrder()
        {
            NetworkProtocolManifest firstManifest =
                CreateManifest("CycloneGames.Tests.SessionA", 22000, 22099);
            NetworkProtocolManifest secondManifest =
                CreateManifest("CycloneGames.Tests.SessionB", 22100, 22199);
            NetworkCodecContract codec = CreateCodec("session-order");

            var first = new NetworkSessionProtocol(
                codec,
                firstManifest,
                secondManifest);
            var second = new NetworkSessionProtocol(
                codec,
                secondManifest,
                firstManifest);

            Assert.AreEqual(first.Fingerprint, second.Fingerprint);
        }

        [Test]
        public void SessionProtocol_RejectsConflictingModuleRanges()
        {
            NetworkProtocolManifest firstManifest =
                CreateManifest("CycloneGames.Tests.SessionA", 22000, 22099);
            NetworkProtocolManifest secondManifest =
                CreateManifest("CycloneGames.Tests.SessionB", 22050, 22149);

            Assert.Throws<ArgumentException>(() =>
                new NetworkSessionProtocol(
                    CreateCodec("session-conflict"),
                    firstManifest,
                    secondManifest));
        }
    }
}
