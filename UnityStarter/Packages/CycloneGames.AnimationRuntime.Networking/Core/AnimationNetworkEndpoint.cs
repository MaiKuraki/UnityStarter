using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.Networking;
using CycloneGames.Networking.Security;

namespace CycloneGames.AnimationRuntime.Networking
{
    public enum AnimationNetworkEndpointRole : byte
    {
        Invalid = 0,
        Authority = 1,
        Client = 2
    }

    public enum AnimationNetworkEndpointFailureKind : byte
    {
        Invalid = 0,
        UnexpectedDirection = 1,
        UnexpectedChannel = 2,
        UnknownPeer = 3,
        UnauthenticatedPeer = 4,
        HandshakeRequired = 5,
        HandshakeRejected = 6,
        MalformedPayload = 7,
        ReentrantDispatch = 8,
        HandlerException = 9,
        EndpointException = 10
    }

    /// <summary>Stable failure data for one rejected or failed endpoint operation.</summary>
    public readonly struct AnimationNetworkEndpointFailure
    {
        internal AnimationNetworkEndpointFailure(
            AnimationNetworkEndpointFailureKind kind,
            INetConnection connection,
            ushort messageId,
            NetworkMessageDirection direction,
            AnimationNetworkWireCodecResult codecResult,
            AnimationNetworkHandshakeResult handshakeResult,
            NetworkSendStatus sendStatus,
            Exception exception)
        {
            Kind = kind;
            Connection = connection;
            MessageId = messageId;
            Direction = direction;
            CodecResult = codecResult;
            HandshakeResult = handshakeResult;
            SendStatus = sendStatus;
            Exception = exception;
        }

        public AnimationNetworkEndpointFailureKind Kind { get; }
        public INetConnection Connection { get; }
        public ushort MessageId { get; }
        public NetworkMessageDirection Direction { get; }
        public AnimationNetworkWireCodecResult CodecResult { get; }
        public AnimationNetworkHandshakeResult HandshakeResult { get; }
        public NetworkSendStatus SendStatus { get; }
        public Exception Exception { get; }
    }

    public interface IAnimationNetworkEndpointSink
    {
        void OnHandshake(INetConnection connection, AnimationNetworkHandshakeResult result);
        void OnPredictedIntent(INetConnection client, in AnimationNetworkIntent intent);
        void OnAuthoritativeIntent(INetConnection authority, in AnimationNetworkIntent intent);
        void OnAcknowledgement(
            INetConnection authority,
            in AnimationNetworkIntentAcknowledgement acknowledgement);
        void OnResyncRequest(INetConnection client, in AnimationNetworkResyncRequest request);
        void OnFailure(in AnimationNetworkEndpointFailure failure);
    }

    /// <summary>
    /// Owner-thread endpoint that binds the animation protocol to an existing canonical message endpoint. It performs
    /// strict direction, channel, handshake and codec checks before invoking a caller-owned sink.
    /// </summary>
    public sealed class AnimationNetworkEndpoint : IDisposable
    {
        public const int DefaultMaximumAuthorityPeers = 64;

        private readonly INetworkMessageEndpoint _endpoint;
        private readonly AnimationNetworkContentCatalog _catalog;
        private readonly IAnimationNetworkEndpointSink _sink;
        private readonly AnimationNetworkFeatureFlags _requiredFeatures;
        private readonly int _maximumAuthorityPeers;
        private readonly int _ownerThreadId;
        private readonly Dictionary<INetConnection, PeerState> _authorityPeers;
        private readonly NetworkMessageHandlerLease _handshakeLease;
        private readonly NetworkMessageHandlerLease _predictedIntentLease;
        private readonly NetworkMessageHandlerLease _authoritativeIntentLease;
        private readonly NetworkMessageHandlerLease _acknowledgementLease;
        private readonly NetworkMessageHandlerLease _resyncRequestLease;
        private readonly NetworkMessageHandlerLease _authoritativeResyncLease;
        private INetConnection _clientAuthority;
        private bool _clientReady;
        private bool _dispatching;
        private bool _reportingFailure;
        private bool _disposed;

        private struct PeerState
        {
            public bool Ready;
        }

        public AnimationNetworkEndpoint(
            INetworkMessageEndpoint endpoint,
            AnimationNetworkEndpointRole role,
            AnimationNetworkContentCatalog catalog,
            IAnimationNetworkEndpointSink sink,
            bool registerProtocol = true,
            AnimationNetworkFeatureFlags requiredFeatures =
                AnimationNetworkFeatureFlags.IntentStream |
                AnimationNetworkFeatureFlags.AuthorityResync,
            int maximumAuthorityPeers = DefaultMaximumAuthorityPeers)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            if (role != AnimationNetworkEndpointRole.Authority &&
                role != AnimationNetworkEndpointRole.Client)
            {
                throw new ArgumentOutOfRangeException(nameof(role));
            }
            if ((requiredFeatures & ~AnimationNetworkProtocol.SupportedFeatures) != 0)
                throw new ArgumentOutOfRangeException(nameof(requiredFeatures));
            if (maximumAuthorityPeers <= 0)
                throw new ArgumentOutOfRangeException(nameof(maximumAuthorityPeers));

            Role = role;
            _requiredFeatures = requiredFeatures;
            _maximumAuthorityPeers = maximumAuthorityPeers;
            _ownerThreadId = Thread.CurrentThread.ManagedThreadId;
            _authorityPeers = new Dictionary<INetConnection, PeerState>(maximumAuthorityPeers);

            if (registerProtocol &&
                !AnimationNetworkProtocol.TryRegisterMessageCatalog(endpoint))
            {
                throw new InvalidOperationException(
                    "The message endpoint does not expose a NetworkRuntimeContext message catalog.");
            }

            _handshakeLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.HandshakeMessageId,
                HandleHandshake);
            _predictedIntentLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.PredictedIntentMessageId,
                HandlePredictedIntent);
            _authoritativeIntentLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.AuthoritativeIntentMessageId,
                HandleAuthoritativeIntent);
            _acknowledgementLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.IntentAcknowledgementMessageId,
                HandleAcknowledgement);
            _resyncRequestLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.ResyncRequestMessageId,
                HandleResyncRequest);
            _authoritativeResyncLease = endpoint.RegisterHandler(
                AnimationNetworkProtocol.AuthoritativeResyncMessageId,
                HandleAuthoritativeResync);
        }

        public AnimationNetworkEndpointRole Role { get; }
        public bool IsDisposed => _disposed;
        public int AuthorityPeerCount => _authorityPeers.Count;

        public AnimationNetworkHandshake LocalHandshake =>
            AnimationNetworkProtocol.CreateHandshake(_catalog.ManifestHash, _requiredFeatures);

        public bool IsReady(INetConnection connection)
        {
            AssertOwnerThread();
            if (_disposed)
                return false;
            if (Role == AnimationNetworkEndpointRole.Authority)
                return connection != null &&
                       _authorityPeers.TryGetValue(connection, out PeerState state) &&
                       state.Ready;
            return _clientReady &&
                   (connection == null || ConnectionsEqual(_clientAuthority, connection));
        }

        public NetworkSendResult SendHandshake(INetConnection client = null)
        {
            AssertUsable();
            AnimationNetworkHandshake handshake = LocalHandshake;
            Span<byte> payload = stackalloc byte[AnimationNetworkWireCodec.HandshakePayloadBytes];
            AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryWriteHandshake(
                in handshake,
                payload,
                out int written);
            if (codec != AnimationNetworkWireCodecResult.Success)
                return CodecFailure(codec, client);

            return Role == AnimationNetworkEndpointRole.Authority
                ? client != null
                    ? _endpoint.SendToClient(
                        client,
                        AnimationNetworkProtocol.HandshakeMessageId,
                        payload.Slice(0, written),
                        NetworkChannel.Reliable)
                    : _endpoint.BroadcastToClients(
                        AnimationNetworkProtocol.HandshakeMessageId,
                        payload.Slice(0, written),
                        NetworkChannel.Reliable)
                : _endpoint.SendToServer(
                    AnimationNetworkProtocol.HandshakeMessageId,
                    payload.Slice(0, written),
                    NetworkChannel.Reliable);
        }

        public NetworkSendResult SendIntent(in AnimationNetworkIntent intent, INetConnection client = null)
        {
            AssertUsable();
            bool predicted = (intent.Flags & AnimationNetworkIntentFlags.Predicted) != 0;
            bool resync = intent.Operation == AnimationNetworkIntentOperation.Resync;
            if (Role == AnimationNetworkEndpointRole.Authority && predicted)
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, reason: "Authority intent cannot be predicted.");
            if (Role == AnimationNetworkEndpointRole.Client && !predicted)
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, reason: "Client intent must be predicted.");

            ushort messageId = Role == AnimationNetworkEndpointRole.Authority
                ? resync
                    ? AnimationNetworkProtocol.AuthoritativeResyncMessageId
                    : AnimationNetworkProtocol.AuthoritativeIntentMessageId
                : AnimationNetworkProtocol.PredictedIntentMessageId;
            NetworkChannel channel = AnimationNetworkProtocol.ChannelFor(messageId);
            Span<byte> payload = stackalloc byte[AnimationNetworkWireCodec.IntentPayloadBytes];
            AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryWriteIntent(
                in intent,
                payload,
                out int written);
            if (codec != AnimationNetworkWireCodecResult.Success)
                return CodecFailure(codec, client);

            if (Role == AnimationNetworkEndpointRole.Client)
            {
                return _endpoint.SendToServer(
                    messageId,
                    payload.Slice(0, written),
                    channel);
            }

            return client != null
                ? _endpoint.SendToClient(
                    client,
                    messageId,
                    payload.Slice(0, written),
                    channel)
                : _endpoint.BroadcastToClients(
                    messageId,
                    payload.Slice(0, written),
                    channel);
        }

        public NetworkSendResult SendAcknowledgement(
            INetConnection client,
            in AnimationNetworkIntentAcknowledgement acknowledgement)
        {
            AssertUsable();
            if (Role != AnimationNetworkEndpointRole.Authority || client == null)
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload);

            Span<byte> payload = stackalloc byte[AnimationNetworkWireCodec.AcknowledgementPayloadBytes];
            AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryWriteAcknowledgement(
                in acknowledgement,
                payload,
                out int written);
            return codec != AnimationNetworkWireCodecResult.Success
                ? CodecFailure(codec, client)
                : _endpoint.SendToClient(
                    client,
                    AnimationNetworkProtocol.IntentAcknowledgementMessageId,
                    payload.Slice(0, written),
                    NetworkChannel.Reliable);
        }

        public NetworkSendResult SendResyncRequest(in AnimationNetworkResyncRequest request)
        {
            AssertUsable();
            if (Role != AnimationNetworkEndpointRole.Client)
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload);

            Span<byte> payload = stackalloc byte[AnimationNetworkWireCodec.ResyncRequestPayloadBytes];
            AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryWriteResyncRequest(
                in request,
                payload,
                out int written);
            return codec != AnimationNetworkWireCodecResult.Success
                ? CodecFailure(codec, null)
                : _endpoint.SendToServer(
                    AnimationNetworkProtocol.ResyncRequestMessageId,
                    payload.Slice(0, written),
                    NetworkChannel.Reliable);
        }

        public bool ForgetPeer(INetConnection connection)
        {
            AssertOwnerThread();
            if (Role == AnimationNetworkEndpointRole.Authority)
                return connection != null && _authorityPeers.Remove(connection);

            if (!ConnectionsEqual(_clientAuthority, connection))
                return false;
            _clientAuthority = null;
            _clientReady = false;
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            AssertOwnerThread();
            _disposed = true;
            _authorityPeers.Clear();
            _clientAuthority = null;
            _clientReady = false;
            _handshakeLease.Dispose();
            _predictedIntentLease.Dispose();
            _authoritativeIntentLease.Dispose();
            _acknowledgementLease.Dispose();
            _resyncRequestLease.Dispose();
            _authoritativeResyncLease.Dispose();
        }

        private void HandleHandshake(in NetworkMessagePayload payload)
        {
            if (!TryEnterDispatch(in payload))
                return;
            try
            {
                if (payload.Header.Channel != NetworkChannel.Reliable)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedChannel);
                    return;
                }
                if (!IsExpectedHandshakeDirection(in payload) ||
                    !IsAcceptablePeer(payload.Connection))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedDirection);
                    return;
                }

                AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryReadHandshake(
                    payload.Bytes,
                    out AnimationNetworkHandshake handshake);
                if (codec != AnimationNetworkWireCodecResult.Success)
                {
                    Reject(in payload,
                        AnimationNetworkEndpointFailureKind.MalformedPayload,
                        codec);
                    return;
                }

                AnimationNetworkHandshakeResult result = AnimationNetworkProtocol.Negotiate(
                    in handshake,
                    _catalog.ManifestHash,
                    _requiredFeatures);
                if (result == AnimationNetworkHandshakeResult.Compatible)
                {
                    if (Role == AnimationNetworkEndpointRole.Authority)
                    {
                        if (_authorityPeers.TryGetValue(payload.Connection, out PeerState existing))
                        {
                            existing.Ready = true;
                            _authorityPeers[payload.Connection] = existing;
                        }
                        else
                        {
                            if (_authorityPeers.Count >= _maximumAuthorityPeers)
                            {
                                Reject(in payload,
                                    AnimationNetworkEndpointFailureKind.HandshakeRejected,
                                    codec,
                                    result);
                                return;
                            }
                            _authorityPeers.Add(payload.Connection, new PeerState { Ready = true });
                        }
                    }
                    else
                    {
                        _clientAuthority = payload.Connection;
                        _clientReady = true;
                    }
                }
                else
                {
                    InvalidatePeer(payload.Connection);
                    _sink.OnHandshake(payload.Connection, result);
                    Reject(in payload,
                        AnimationNetworkEndpointFailureKind.HandshakeRejected,
                        codec,
                        result,
                        disconnect: true);
                    return;
                }

                _sink.OnHandshake(payload.Connection, result);
            }
            catch (Exception exception)
            {
                Reject(in payload,
                    AnimationNetworkEndpointFailureKind.HandlerException,
                    exception: exception);
            }
            finally
            {
                _dispatching = false;
            }
        }

        private void HandlePredictedIntent(in NetworkMessagePayload payload)
        {
            HandleIntent(in payload, true);
        }

        private void HandleAuthoritativeIntent(in NetworkMessagePayload payload)
        {
            HandleIntent(in payload, false);
        }

        private void HandleAuthoritativeResync(in NetworkMessagePayload payload)
        {
            HandleIntent(in payload, false, requireResync: true);
        }

        private void HandleIntent(
            in NetworkMessagePayload payload,
            bool predicted,
            bool requireResync = false)
        {
            if (!TryEnterDispatch(in payload))
                return;
            try
            {
                AnimationNetworkEndpointRole requiredRole = predicted
                    ? AnimationNetworkEndpointRole.Authority
                    : AnimationNetworkEndpointRole.Client;
                NetworkMessageDirection expectedDirection = predicted
                    ? NetworkMessageDirection.ClientToServer
                    : NetworkMessageDirection.ServerToClient;
                if (Role != requiredRole ||
                    (payload.Direction != expectedDirection &&
                     !(Role == AnimationNetworkEndpointRole.Client &&
                       payload.Direction == NetworkMessageDirection.ServerBroadcast)))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedDirection);
                    return;
                }
                NetworkChannel expectedChannel =
                    AnimationNetworkProtocol.ChannelFor(payload.Header.MessageId);
                if (payload.Header.Channel != expectedChannel)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedChannel);
                    return;
                }
                if (!IsReadyPeer(payload.Connection))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.HandshakeRequired, disconnect: true);
                    return;
                }

                AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodec.TryReadIntent(
                    payload.Bytes,
                    out AnimationNetworkIntent intent);
                if (codec != AnimationNetworkWireCodecResult.Success)
                {
                    Reject(in payload,
                        AnimationNetworkEndpointFailureKind.MalformedPayload,
                        codec);
                    return;
                }
                if (requireResync != (intent.Operation == AnimationNetworkIntentOperation.Resync))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.MalformedPayload);
                    return;
                }
                bool intentPredicted =
                    (intent.Flags & AnimationNetworkIntentFlags.Predicted) != 0;
                if (intentPredicted != predicted)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.MalformedPayload);
                    return;
                }
                if (!_catalog.TryGet(intent.DefinitionId, out _) &&
                    intent.Operation != AnimationNetworkIntentOperation.Stop)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.MalformedPayload);
                    return;
                }

                if (predicted)
                    _sink.OnPredictedIntent(payload.Connection, in intent);
                else
                    _sink.OnAuthoritativeIntent(payload.Connection, in intent);
            }
            catch (Exception exception)
            {
                Reject(in payload,
                    AnimationNetworkEndpointFailureKind.HandlerException,
                    exception: exception);
            }
            finally
            {
                _dispatching = false;
            }
        }

        private void HandleAcknowledgement(in NetworkMessagePayload payload)
        {
            if (!TryEnterDispatch(in payload))
                return;
            try
            {
                if (Role != AnimationNetworkEndpointRole.Client ||
                    payload.Direction != NetworkMessageDirection.ServerToClient ||
                    payload.Header.Channel != NetworkChannel.Reliable)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedDirection);
                    return;
                }
                if (!IsReadyPeer(payload.Connection))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.HandshakeRequired, disconnect: true);
                    return;
                }

                AnimationNetworkWireCodecResult codec =
                    AnimationNetworkWireCodec.TryReadAcknowledgement(
                        payload.Bytes,
                        out AnimationNetworkIntentAcknowledgement acknowledgement);
                if (codec != AnimationNetworkWireCodecResult.Success)
                {
                    Reject(in payload,
                        AnimationNetworkEndpointFailureKind.MalformedPayload,
                        codec);
                    return;
                }

                _sink.OnAcknowledgement(payload.Connection, in acknowledgement);
            }
            catch (Exception exception)
            {
                Reject(in payload,
                    AnimationNetworkEndpointFailureKind.HandlerException,
                    exception: exception);
            }
            finally
            {
                _dispatching = false;
            }
        }

        private void HandleResyncRequest(in NetworkMessagePayload payload)
        {
            if (!TryEnterDispatch(in payload))
                return;
            try
            {
                if (Role != AnimationNetworkEndpointRole.Authority ||
                    payload.Direction != NetworkMessageDirection.ClientToServer ||
                    payload.Header.Channel != NetworkChannel.Reliable)
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.UnexpectedDirection);
                    return;
                }
                if (!IsReadyPeer(payload.Connection))
                {
                    Reject(in payload, AnimationNetworkEndpointFailureKind.HandshakeRequired, disconnect: true);
                    return;
                }

                AnimationNetworkWireCodecResult codec =
                    AnimationNetworkWireCodec.TryReadResyncRequest(
                        payload.Bytes,
                        out AnimationNetworkResyncRequest request);
                if (codec != AnimationNetworkWireCodecResult.Success)
                {
                    Reject(in payload,
                        AnimationNetworkEndpointFailureKind.MalformedPayload,
                        codec);
                    return;
                }

                _sink.OnResyncRequest(payload.Connection, in request);
            }
            catch (Exception exception)
            {
                Reject(in payload,
                    AnimationNetworkEndpointFailureKind.HandlerException,
                    exception: exception);
            }
            finally
            {
                _dispatching = false;
            }
        }

        private bool TryEnterDispatch(in NetworkMessagePayload payload)
        {
            AssertOwnerThread();
            if (_disposed)
                return false;
            if (!_dispatching)
            {
                _dispatching = true;
                return true;
            }

            ReportFailure(
                AnimationNetworkEndpointFailureKind.ReentrantDispatch,
                payload.Connection,
                payload.Header.MessageId,
                payload.Direction,
                default,
                default,
                NetworkSendStatus.Invalid,
                null);
            return false;
        }

        private bool IsExpectedHandshakeDirection(in NetworkMessagePayload payload)
        {
            if (Role == AnimationNetworkEndpointRole.Authority)
                return payload.Direction == NetworkMessageDirection.ClientToServer;
            return payload.Direction == NetworkMessageDirection.ServerToClient ||
                   payload.Direction == NetworkMessageDirection.ServerBroadcast;
        }

        private bool IsAcceptablePeer(INetConnection connection)
        {
            if (Role == AnimationNetworkEndpointRole.Authority)
                return IsUsableConnection(connection);
            return connection == null || IsUsableConnection(connection);
        }

        private bool IsReadyPeer(INetConnection connection)
        {
            if (Role == AnimationNetworkEndpointRole.Authority)
                return IsUsableConnection(connection) &&
                       _authorityPeers.TryGetValue(connection, out PeerState state) &&
                       state.Ready;
            return (_clientAuthority == null || IsUsableConnection(_clientAuthority)) &&
                   _clientReady &&
                   (connection == null || ConnectionsEqual(connection, _clientAuthority));
        }

        private void InvalidatePeer(INetConnection connection)
        {
            if (Role == AnimationNetworkEndpointRole.Authority)
            {
                if (connection != null)
                    _authorityPeers.Remove(connection);
            }
            else
            {
                _clientAuthority = null;
                _clientReady = false;
            }
        }

        private void Reject(
            in NetworkMessagePayload payload,
            AnimationNetworkEndpointFailureKind kind,
            AnimationNetworkWireCodecResult codec = AnimationNetworkWireCodecResult.Invalid,
            AnimationNetworkHandshakeResult handshake = AnimationNetworkHandshakeResult.Invalid,
            Exception exception = null,
            bool disconnect = false)
        {
            ReportFailure(
                kind,
                payload.Connection,
                payload.Header.MessageId,
                payload.Direction,
                codec,
                handshake,
                NetworkSendStatus.Invalid,
                exception);
            InvalidatePeer(payload.Connection);
            if (disconnect)
                TryDisconnect(payload.Connection);
        }

        private void ReportFailure(
            AnimationNetworkEndpointFailureKind kind,
            INetConnection connection,
            ushort messageId,
            NetworkMessageDirection direction,
            AnimationNetworkWireCodecResult codec,
            AnimationNetworkHandshakeResult handshake,
            NetworkSendStatus sendStatus,
            Exception exception)
        {
            if (_reportingFailure)
                return;

            var failure = new AnimationNetworkEndpointFailure(
                kind,
                connection,
                messageId,
                direction,
                codec,
                handshake,
                sendStatus,
                exception);
            _reportingFailure = true;
            try
            {
                _sink.OnFailure(in failure);
            }
            finally
            {
                _reportingFailure = false;
            }
        }

        private void TryDisconnect(INetConnection connection)
        {
            if (connection == null)
                return;
            try
            {
                _endpoint.Disconnect(connection);
            }
            catch (Exception exception)
            {
                ReportFailure(
                    AnimationNetworkEndpointFailureKind.EndpointException,
                    connection,
                    0,
                    NetworkMessageDirection.Unknown,
                    default,
                    default,
                    NetworkSendStatus.Invalid,
                    exception);
            }
        }

        private static NetworkSendResult CodecFailure(
            AnimationNetworkWireCodecResult codec,
            INetConnection connection)
        {
            return NetworkSendResult.Fail(
                codec == AnimationNetworkWireCodecResult.DestinationTooSmall
                    ? NetworkSendStatus.PayloadTooLarge
                    : NetworkSendStatus.InvalidPayload,
                connection: connection);
        }

        private static bool IsUsableConnection(INetConnection connection)
        {
            return connection != null && connection.IsConnected && connection.IsAuthenticated;
        }

        private static bool ConnectionsEqual(INetConnection left, INetConnection right)
        {
            return ReferenceEquals(left, right) ||
                   left != null && right != null && left.Equals(right);
        }

        private void AssertUsable()
        {
            AssertOwnerThread();
            if (_disposed)
                throw new ObjectDisposedException(nameof(AnimationNetworkEndpoint));
        }

        private void AssertOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != _ownerThreadId)
                throw new InvalidOperationException("AnimationNetworkEndpoint is owner-thread-affine.");
        }
    }
}
