using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.Networking;
using CycloneGames.Networking;
using NUnit.Framework;

namespace CycloneGames.GameplayAbilities.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkAbilityPredictionBridgeTests
    {
        private static readonly AnimationNetworkContentCatalog Catalog = CreateCatalog();

        [Test]
        public void PredictionFailureAndTimeoutStopPresentation()
        {
            var endpointTransport = new CapturingEndpoint();
            var endpoint = new AnimationNetworkEndpoint(
                endpointTransport,
                AnimationNetworkEndpointRole.Client,
                Catalog,
                new NoopNetworkSink(),
                registerProtocol: false);
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.OwnerPredicted);
            var presentation = new RecordingPresentation();
            var prediction = new RecordingPredictionController();
            var bridge = new AnimationNetworkAbilityPredictionBridge(
                prediction,
                endpoint,
                projection,
                presentation);

            AnimationNetworkIntent intent = CreateIntent();
            NetworkSendResult send = bridge.PublishPrediction(in intent);
            Assert.That(send.Succeeded, Is.True);
            Assert.That(endpointTransport.LastMessageId,
                Is.EqualTo(AnimationNetworkProtocol.PredictedIntentMessageId));

            Assert.That(bridge.HandleSendFailure(9u), Is.True);
            Assert.That(prediction.LastMethod, Is.EqualTo("SendFailure:9"));
            Assert.That(presentation.StopCount, Is.EqualTo(1));

            Assert.That(bridge.HandleTimeout(10u), Is.True);
            Assert.That(prediction.LastMethod, Is.EqualTo("Timeout:10"));
            Assert.That(presentation.StopCount, Is.EqualTo(2));
        }

        [Test]
        public void RejectedResultStopsPredictionAndEpochChangeRebuildsAllOwners()
        {
            var endpointTransport = new CapturingEndpoint();
            var endpoint = new AnimationNetworkEndpoint(
                endpointTransport,
                AnimationNetworkEndpointRole.Client,
                Catalog,
                new NoopNetworkSink(),
                registerProtocol: false);
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.OwnerPredicted);
            var presentation = new RecordingPresentation();
            var prediction = new RecordingPredictionController();
            var bridge = new AnimationNetworkAbilityPredictionBridge(
                prediction,
                endpoint,
                projection,
                presentation);
            var result = new GASCommandResult(
                10u,
                11u,
                new GASNetworkEntityId(12UL),
                new GASNetworkGrantId(13UL),
                GASAbilityCommandKind.Activate,
                GASCommandStatus.Rejected,
                0UL);

            Assert.That(bridge.HandleResult(in result), Is.True);
            Assert.That(presentation.StopCount, Is.EqualTo(1));

            bridge.ResetEpoch(20u);
            Assert.That(prediction.ResetEpochValue, Is.EqualTo(20u));
            Assert.That(projection.CurrentEpoch, Is.EqualTo(20u));
            Assert.That(presentation.ResetEpochValue, Is.EqualTo(20u));
        }

        private static AnimationNetworkIntent CreateIntent()
        {
            return new AnimationNetworkIntent(
                7u,
                9u,
                8UL,
                AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                    AnimationNetworkDefinitionKind.Clip,
                    "Ability.Attack"),
                100,
                0,
                65536u,
                9u,
                0,
                255,
                AnimationNetworkIntentOperation.Begin,
                AnimationLoopMode.Clamp,
                AnimationNetworkIntentFlags.Predicted);
        }

        private static AnimationNetworkContentCatalog CreateCatalog()
        {
            var builder = new AnimationNetworkContentCatalogBuilder(1);
            var definition = new AnimationNetworkContentDefinition
            {
                StableKey = "Ability.Attack",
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

        private sealed class RecordingPredictionController : IAnimationNetworkPredictionController
        {
            public string LastMethod;
            public uint ResetEpochValue;

            public bool HandleSendFailure(uint commandSequence)
            {
                LastMethod = "SendFailure:" + commandSequence;
                return true;
            }

            public bool HandleTimeout(uint commandSequence)
            {
                LastMethod = "Timeout:" + commandSequence;
                return true;
            }

            public bool HandleResult(in GASCommandResult result) => true;

            public void ResetEpoch(uint streamEpoch)
            {
                ResetEpochValue = streamEpoch;
            }
        }

        private sealed class RecordingPresentation : IAnimationNetworkPresentationControl
        {
            public int StopCount;
            public uint ResetEpochValue;

            public bool ResetEpoch(uint streamEpoch)
            {
                ResetEpochValue = streamEpoch;
                return true;
            }

            public void Stop()
            {
                StopCount++;
            }
        }

        private sealed class NoopNetworkSink : IAnimationNetworkEndpointSink
        {
            public void OnHandshake(INetConnection connection, AnimationNetworkHandshakeResult result) { }
            public void OnPredictedIntent(INetConnection client, in AnimationNetworkIntent intent) { }
            public void OnAuthoritativeIntent(INetConnection authority, in AnimationNetworkIntent intent) { }
            public void OnAcknowledgement(
                INetConnection authority,
                in AnimationNetworkIntentAcknowledgement acknowledgement) { }
            public void OnResyncRequest(INetConnection client, in AnimationNetworkResyncRequest request) { }
            public void OnFailure(in AnimationNetworkEndpointFailure failure) { }
        }

        private sealed class CapturingEndpoint : INetworkMessageEndpoint
        {
            private readonly Dictionary<ushort, NetworkMessageHandler> _handlers =
                new Dictionary<ushort, NetworkMessageHandler>(8);

            public INetTransport Transport => null;
            public bool IsAcceptingMessages => true;
            public ushort LastMessageId { get; private set; }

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
                LastMessageId = messageId;
                return NetworkSendResult.Accepted(payload.Length, 0);
            }

            public NetworkSendResult SendToClient(
                INetConnection connection,
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable) =>
                NetworkSendResult.Accepted(payload.Length, 0, connection);

            public NetworkSendResult BroadcastToClients(
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable) =>
                NetworkSendResult.Broadcast(NetworkSendStatus.Accepted, payload.Length, 1, 0);

            public NetworkSendResult Broadcast(
                IReadOnlyList<INetConnection> connections,
                ushort messageId,
                ReadOnlySpan<byte> payload,
                NetworkChannel channel = NetworkChannel.Reliable) =>
                NetworkSendResult.Accepted(payload.Length, 0);

            public void Disconnect(INetConnection connection) { }
        }
    }
}
