using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Networking;
using CycloneGames.Networking.Security;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkEndpointTests
    {
        private static readonly AnimationNetworkContentCatalog Catalog = CreateCatalog();

        [Test]
        public void CompatibleHandshakeAndPredictedIntentRequireAuthenticatedDirectionChannelAndReadyPeer()
        {
            var transport = new CapturingEndpoint();
            var connection = new TestConnection(7);
            var sink = new RecordingSink();
            var endpoint = new AnimationNetworkEndpoint(
                transport,
                AnimationNetworkEndpointRole.Authority,
                Catalog,
                sink,
                registerProtocol: false);

            AnimationNetworkHandshake handshake = AnimationNetworkProtocol.CreateHandshake(
                Catalog.ManifestHash);
            byte[] payload = new byte[AnimationNetworkWireCodec.HandshakePayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteHandshake(in handshake, payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            transport.Raise(
                AnimationNetworkProtocol.HandshakeMessageId,
                payload,
                NetworkMessageDirection.ClientToServer,
                connection);

            Assert.That(sink.HandshakeResults, Is.EqualTo(new[] { AnimationNetworkHandshakeResult.Compatible }));
            Assert.That(endpoint.IsReady(connection), Is.True);

            AnimationNetworkIntent intent = CreateIntent(
                streamEpoch: 1u,
                intentGeneration: 1u,
                flags: AnimationNetworkIntentFlags.Predicted);
            Assert.That(
                AnimationNetworkWireCodec.TryWriteIntent(
                    in intent,
                    payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes],
                    out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));
            transport.Raise(
                AnimationNetworkProtocol.PredictedIntentMessageId,
                payload,
                NetworkMessageDirection.ClientToServer,
                connection);

            Assert.That(sink.PredictedIntents, Is.EqualTo(1));
            Assert.That(sink.LastIntent, Is.EqualTo(intent));

            transport.Raise(
                AnimationNetworkProtocol.PredictedIntentMessageId,
                payload,
                NetworkMessageDirection.ClientToServer,
                new TestConnection(8));
            Assert.That(sink.Failures, Is.EqualTo(1));
            Assert.That(sink.PredictedIntents, Is.EqualTo(1));
        }

        [Test]
        public void ContentMismatchFailsClosedBeforeIntentDispatch()
        {
            var transport = new CapturingEndpoint();
            var connection = new TestConnection(9);
            var sink = new RecordingSink();
            var endpoint = new AnimationNetworkEndpoint(
                transport,
                AnimationNetworkEndpointRole.Authority,
                Catalog,
                sink,
                registerProtocol: false);

            AnimationNetworkHandshake wrong = AnimationNetworkProtocol.CreateHandshake(
                Catalog.ManifestHash ^ 1UL);
            byte[] payload = new byte[AnimationNetworkWireCodec.HandshakePayloadBytes];
            AnimationNetworkWireCodec.TryWriteHandshake(in wrong, payload, out _);
            transport.Raise(
                AnimationNetworkProtocol.HandshakeMessageId,
                payload,
                NetworkMessageDirection.ClientToServer,
                connection);

            Assert.That(
                sink.HandshakeResults,
                Is.EqualTo(new[] { AnimationNetworkHandshakeResult.ContentCatalogMismatch }));
            Assert.That(endpoint.IsReady(connection), Is.False);
            Assert.That(transport.Disconnected, Is.EqualTo(connection));

            AnimationNetworkIntent intent = CreateIntent(1u, 1u, AnimationNetworkIntentFlags.Predicted);
            AnimationNetworkWireCodec.TryWriteIntent(
                in intent,
                payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes],
                out _);
            transport.Raise(
                AnimationNetworkProtocol.PredictedIntentMessageId,
                payload,
                NetworkMessageDirection.ClientToServer,
                connection);
            Assert.That(sink.PredictedIntents, Is.Zero);
        }

        [Test]
        public void ClientAcceptsOnlyAuthoritativeIntentAfterHandshake()
        {
            var transport = new CapturingEndpoint();
            var authority = new TestConnection(10);
            var sink = new RecordingSink();
            var endpoint = new AnimationNetworkEndpoint(
                transport,
                AnimationNetworkEndpointRole.Client,
                Catalog,
                sink,
                registerProtocol: false);

            AnimationNetworkHandshake handshake = AnimationNetworkProtocol.CreateHandshake(
                Catalog.ManifestHash);
            byte[] payload = new byte[AnimationNetworkWireCodec.HandshakePayloadBytes];
            AnimationNetworkWireCodec.TryWriteHandshake(in handshake, payload, out _);
            transport.Raise(
                AnimationNetworkProtocol.HandshakeMessageId,
                payload,
                NetworkMessageDirection.ServerToClient,
                authority);
            Assert.That(endpoint.IsReady(authority), Is.True);

            AnimationNetworkIntent intent = CreateIntent(
                1u,
                1u,
                AnimationNetworkIntentFlags.None);
            payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes];
            AnimationNetworkWireCodec.TryWriteIntent(in intent, payload, out _);
            transport.Raise(
                AnimationNetworkProtocol.AuthoritativeIntentMessageId,
                payload,
                NetworkMessageDirection.ServerToClient,
                authority);
            Assert.That(sink.AuthoritativeIntents, Is.EqualTo(1));

            transport.Raise(
                AnimationNetworkProtocol.PredictedIntentMessageId,
                payload,
                NetworkMessageDirection.ServerToClient,
                authority);
            Assert.That(sink.Failures, Is.EqualTo(1));
            Assert.That(sink.AuthoritativeIntents, Is.EqualTo(1));
        }

        private static AnimationNetworkIntent CreateIntent(
            uint streamEpoch,
            uint intentGeneration,
            AnimationNetworkIntentFlags flags)
        {
            return new AnimationNetworkIntent(
                streamEpoch,
                intentGeneration,
                42UL,
                AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                    AnimationNetworkDefinitionKind.Clip,
                    "Character.Attack"),
                100,
                0,
                65536u,
                intentGeneration,
                0,
                255,
                AnimationNetworkIntentOperation.Begin,
                AnimationLoopMode.Clamp,
                flags);
        }

        private static AnimationNetworkContentCatalog CreateCatalog()
        {
            var builder = new AnimationNetworkContentCatalogBuilder(1);
            var definition = new AnimationNetworkContentDefinition
            {
                StableKey = "Character.Attack",
                Revision = "1",
                Kind = AnimationNetworkDefinitionKind.Clip,
                Layer = 0,
                Loop = AnimationLoopMode.Clamp,
                SpeedQ16 = 65536u,
                RotationScaleQ16 = ushort.MaxValue,
                RootMotionEndQ16 = ushort.MaxValue
            };
            builder.Add(in definition);
            return builder.Build();
        }

        private sealed class RecordingSink : IAnimationNetworkEndpointSink
        {
            public readonly List<AnimationNetworkHandshakeResult> HandshakeResults =
                new List<AnimationNetworkHandshakeResult>(4);
            public int PredictedIntents;
            public int AuthoritativeIntents;
            public int Failures;
            public AnimationNetworkIntent LastIntent;

            public void OnHandshake(INetConnection connection, AnimationNetworkHandshakeResult result)
            {
                HandshakeResults.Add(result);
            }

            public void OnPredictedIntent(INetConnection client, in AnimationNetworkIntent intent)
            {
                PredictedIntents++;
                LastIntent = intent;
            }

            public void OnAuthoritativeIntent(INetConnection authority, in AnimationNetworkIntent intent)
            {
                AuthoritativeIntents++;
                LastIntent = intent;
            }

            public void OnAcknowledgement(
                INetConnection authority,
                in AnimationNetworkIntentAcknowledgement acknowledgement)
            {
            }

            public void OnResyncRequest(
                INetConnection client,
                in AnimationNetworkResyncRequest request)
            {
            }

            public void OnFailure(in AnimationNetworkEndpointFailure failure)
            {
                Failures++;
            }
        }

        private sealed class TestConnection : INetConnection
        {
            public TestConnection(int connectionId)
            {
                ConnectionId = connectionId;
                RemoteAddress = "test-" + connectionId;
            }

            public int ConnectionId { get; }
            public string RemoteAddress { get; }
            public bool IsConnected => true;
            public bool IsAuthenticated => true;
            public int Ping => 1;
            public ConnectionQuality Quality => ConnectionQuality.Good;
            public double Jitter => 0d;
            public long BytesSent => 0L;
            public long BytesReceived => 0L;
            public ulong PlayerId { get; set; }

            public bool Equals(INetConnection other) =>
                other != null && other.ConnectionId == ConnectionId;
        }

        private sealed class CapturingEndpoint : INetworkMessageEndpoint
        {
            private readonly Dictionary<ushort, NetworkMessageHandler> _handlers =
                new Dictionary<ushort, NetworkMessageHandler>(8);
            private uint _sequence;

            public INetTransport Transport => null;
            public bool IsAcceptingMessages => true;
            public INetConnection Disconnected { get; private set; }
            public ushort LastMessageId { get; private set; }
            public byte[] LastPayload { get; private set; }

            public int GetMaxPayloadSize(ushort messageId, NetworkChannel channel) => 1200;

            public NetworkMessageHandlerLease RegisterHandler(
                ushort messageId,
                NetworkMessageHandler handler)
            {
                _handlers.Add(messageId, handler);
                return default;
            }

            public NetworkSendResult SendToServer(
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable)
            {
                Capture(messageId, payload);
                return NetworkSendResult.Accepted(payload.Length, 0);
            }

            public NetworkSendResult SendToClient(
                INetConnection connection,
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable)
            {
                Capture(messageId, payload);
                return NetworkSendResult.Accepted(payload.Length, 0, connection);
            }

            public NetworkSendResult BroadcastToClients(
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable)
            {
                Capture(messageId, payload);
                return NetworkSendResult.Broadcast(NetworkSendStatus.Accepted, payload.Length, 1, 0);
            }

            public NetworkSendResult Broadcast(
                IReadOnlyList<INetConnection> connections,
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable)
            {
                Capture(messageId, payload);
                return NetworkSendResult.Accepted(payload.Length, 0);
            }

            public void Disconnect(INetConnection connection)
            {
                Disconnected = connection;
            }

            public void Raise(
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkMessageDirection direction,
                INetConnection connection)
            {
                byte[] owned = payload.ToArray();
                var header = new NetworkEnvelopeHeader(
                    messageId,
                    AnimationNetworkProtocol.ChannelFor(messageId),
                    owned.Length,
                    ++_sequence,
                    0u);
                var view = new NetworkMessagePayload(connection, direction, in header, owned);
                _handlers[messageId](in view);
            }

            private void Capture(ushort messageId, ReadOnlySpan<byte> payload)
            {
                LastMessageId = messageId;
                LastPayload = payload.ToArray();
            }
        }
    }
}
