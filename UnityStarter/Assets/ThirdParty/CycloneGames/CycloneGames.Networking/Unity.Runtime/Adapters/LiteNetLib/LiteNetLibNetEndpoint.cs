using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.Logging;
using CycloneGames.Networking.Serialization;
using CycloneGames.Networking.Security;

namespace CycloneGames.Networking.LiteNetLib
{
    /// <summary>
    /// Validation and replay limits for <see cref="LiteNetLibNetEndpoint"/>.
    /// </summary>
    public sealed class LiteNetLibEndpointOptions
    {
        public bool EnableMessageValidation = true;
        public bool RejectReplays = true;
        public INetworkInboundRateLimiter RateLimiter;
        public int MaxPayloadSize = NetworkConstants.DefaultMaxPayloadSize;
        public int MaxReplayConnections = 256;
        public int MaxReplayStreamsPerConnection = 64;
        public double ReplayIdleTimeoutSeconds = 30d;
        public INetworkPayloadProtector Protector;
        public bool RequirePayloadProtection;

        /// <summary>
        /// Per-message requirements. Null leaves every message unconstrained.
        /// </summary>
        public MessageSecurityPolicyRegistry Policies;
    }

    /// <summary>
    /// Canonical message endpoint over <see cref="LiteNetLibTransport"/>. Builds the Cyclone
    /// envelope, validates inbound frames, and dispatches to registered handlers. One endpoint
    /// per session and role; the transport underneath may host a listener, a client, or both.
    /// </summary>
    public sealed class LiteNetLibNetEndpoint
        : INetworkMessageEndpoint, INetworkSerializedMessageEndpoint, IDisposable
    {
        private readonly LiteNetLibTransport _transport;
        private readonly LiteNetLibEndpointOptions _options;
        private readonly NetworkMessageHandlerRegistry _handlers = new NetworkMessageHandlerRegistry(64);
        private readonly MessageValidator _validator;
        private readonly NetworkReplayGuard _replayGuard;
        private readonly int _ownerThreadId;
        private static readonly LogChannel Log = NetworkingLiteNetLibAdapterLog.Channel;
        private readonly byte[] _sendBuffer = new byte[NetworkConstants.MaxMTU];
        private readonly byte[] _unprotectBuffer = new byte[NetworkConstants.MaxMTU];
        private readonly List<LiteNetLibConnection> _broadcastScratch = new List<LiteNetLibConnection>(64);

        private int _sendSequence;
        private int _handlerFailures;
        private bool _subscribed;
        private bool _disposed;

        public LiteNetLibNetEndpoint(LiteNetLibTransport transport, LiteNetLibEndpointOptions options = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _options = options ?? new LiteNetLibEndpointOptions();
            ValidateOptions(_options);
            _validator = new MessageValidator(_options.MaxPayloadSize);
            _replayGuard = new NetworkReplayGuard(
                _options.MaxReplayConnections,
                _options.MaxReplayStreamsPerConnection,
                _options.ReplayIdleTimeoutSeconds);
            _ownerThreadId = Environment.CurrentManagedThreadId;

            Subscribe();
        }

        public INetTransport Transport => _transport;

        /// <summary>
        /// Number of handler invocations that threw. A non-zero value means a registered handler
        /// has a defect; the endpoint keeps running so the rest of the frame is still delivered.
        /// </summary>
        public int HandlerFailures => _handlerFailures;

        public bool IsAcceptingMessages => !_disposed && _transport.IsRunning;

        public int GetMaxPayloadSize(ushort messageId, NetworkChannel channel)
        {
            int channelId;
            try
            {
                channelId = _transport.GetChannelId(channel);
            }
            catch (ArgumentOutOfRangeException)
            {
                return 0;
            }

            int transportLimit = _transport.GetMaxPacketSize(channelId);
            if (transportLimit <= 0)
            {
                return 0;
            }

            int limit = Math.Min(_options.MaxPayloadSize, transportLimit);
            if (_options.Protector != null)
            {
                limit -= _options.Protector.Overhead;
            }

            return limit <= 0 ? 0 : limit;
        }

        public NetworkMessageHandlerLease RegisterHandler(ushort messageId, NetworkMessageHandler handler)
        {
            EnsureOwnerThread();
            return _handlers.Register(messageId, handler);
        }

        public NetworkSendResult SendToServer(
            ushort messageId,
            ReadOnlySpan<byte> payload,
            NetworkChannel channel = NetworkChannel.Reliable)
        {
            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            LiteNetLibConnection connection = _transport.AuthorityConnection;
            if (connection == null)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel));
            }

            return SendToConnection(connection, messageId, payload, channel);
        }

        /// <summary>
        /// Serializes through the endpoint frame-building path and sends the value.
        /// The caller owns the serializer dependency; this adapter does not reference a concrete codec package.
        /// </summary>
        NetworkSendResult INetworkSerializedMessageEndpoint.SendToServer<T>(
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel) where T : struct
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            LiteNetLibConnection connection = _transport.AuthorityConnection;
            if (connection == null)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel));
            }

            return SendSerializedToConnection(
                connection,
                messageId,
                in value,
                serializer,
                channel);
        }

        public NetworkSendResult SendToClient(
            INetConnection connection,
            ushort messageId,
            ReadOnlySpan<byte> payload,
            NetworkChannel channel = NetworkChannel.Reliable)
        {
            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            if (connection is not LiteNetLibConnection target || !target.IsServerSide)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel), connection);
            }

            return SendToConnection(target, messageId, payload, channel);
        }

        NetworkSendResult INetworkSerializedMessageEndpoint.SendToClient<T>(
            INetConnection connection,
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel) where T : struct
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            if (connection is not LiteNetLibConnection target || !target.IsServerSide)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel), connection);
            }

            return SendSerializedToConnection(
                target,
                messageId,
                in value,
                serializer,
                channel);
        }

        public NetworkSendResult BroadcastToClients(
            ushort messageId,
            ReadOnlySpan<byte> payload,
            NetworkChannel channel = NetworkChannel.Reliable)
        {
            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0 || payload.Length > limit)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId);
            }

            int frameLength = BuildFrame(messageId, channel, payload);
            return SendFrameToServerConnections(frameLength, channelId);
        }

        NetworkSendResult INetworkSerializedMessageEndpoint.BroadcastToClients<T>(
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel) where T : struct
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            EnsureOwnerThread();
            if (!IsAcceptingMessages)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotRunning, channelId: ResolveChannelOrZero(channel));
            }

            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.ChannelUnavailable, channelId);
            }

            uint sequence = NextSendSequence();
            if (!TryBuildSerializedFrame(
                    messageId,
                    channel,
                    in value,
                    serializer,
                    limit,
                    sequence,
                    out int frameLength))
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId);
            }

            return SendFrameToServerConnections(frameLength, channelId);
        }

        public NetworkSendResult Broadcast(
            IReadOnlyList<INetConnection> connections,
            ushort messageId,
            ReadOnlySpan<byte> payload,
            NetworkChannel channel = NetworkChannel.Reliable)
        {
            EnsureOwnerThread();
            if (connections == null || connections.Count == 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel));
            }

            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0 || payload.Length > limit)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId);
            }

            int frameLength = BuildFrame(messageId, channel, payload);
            return SendFrameToConnections(connections, frameLength, channelId);
        }

        NetworkSendResult INetworkSerializedMessageEndpoint.Broadcast<T>(
            IReadOnlyList<INetConnection> connections,
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel) where T : struct
        {
            if (connections == null || connections.Count == 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId: ResolveChannelOrZero(channel));
            }

            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            EnsureOwnerThread();
            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.ChannelUnavailable, channelId);
            }

            uint sequence = NextSendSequence();
            if (!TryBuildSerializedFrame(
                    messageId,
                    channel,
                    in value,
                    serializer,
                    limit,
                    sequence,
                    out int frameLength))
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId);
            }

            return SendFrameToConnections(connections, frameLength, channelId);
        }

        private NetworkSendResult SendFrameToServerConnections(
            int frameLength,
            int channelId)
        {
            // Sending can complete a disconnect synchronously, which mutates the connection
            // table. Snapshot first so the loop iterates a stable set.
            _broadcastScratch.Clear();
            foreach (LiteNetLibConnection candidate in _transport.Connections)
            {
                if (candidate.IsServerSide)
                {
                    _broadcastScratch.Add(candidate);
                }
            }

            return SendFrameToConnections(
                _broadcastScratch,
                frameLength,
                channelId);
        }

        private NetworkSendResult SendFrameToConnections(
            IReadOnlyList<INetConnection> connections,
            int frameLength,
            int channelId)
        {
            var frame = new ArraySegment<byte>(_sendBuffer, 0, frameLength);
            int accepted = 0;
            NetworkSendResult last =
                NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId);

            for (int index = 0; index < connections.Count; index++)
            {
                NetworkSendResult result =
                    _transport.Send(connections[index], in frame, channelId);
                if (result.Status == NetworkSendStatus.Accepted)
                {
                    accepted++;
                    last = result;
                }
            }

            return accepted == 0
                ? last
                : NetworkSendResult.Accepted(frameLength, channelId);
        }

        public void Disconnect(INetConnection connection)
        {
            EnsureOwnerThread();
            _transport.Disconnect(connection);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Unsubscribe();
        }

        internal byte[] FrameBuffer => _sendBuffer;

        internal int BuildFrame(ushort messageId, NetworkChannel channel, ReadOnlySpan<byte> payload)
        {
            uint sequence = NextSendSequence();
            return BuildFrame(messageId, channel, payload, sequence);
        }

        private int BuildFrame(
            ushort messageId,
            NetworkChannel channel,
            ReadOnlySpan<byte> payload,
            uint sequence)
        {
            NetworkMessageFlags flags = GetMessageFlags(channel);
            Span<byte> frameBody = _sendBuffer.AsSpan(NetworkWireProtocol.HeaderLength);
            int bodyLength;

            if (_options.Protector != null)
            {
                if (!_options.Protector.TryProtect(
                        payload,
                        messageId,
                        channel,
                        sequence,
                        frameBody,
                        out bodyLength))
                {
                    throw new InvalidOperationException("Payload protection failed.");
                }

                flags |= NetworkMessageFlags.Encrypted;
            }
            else
            {
                if (payload.Length > frameBody.Length)
                {
                    throw new InvalidOperationException("Frame exceeds the send buffer.");
                }

                payload.CopyTo(frameBody);
                bodyLength = payload.Length;
            }

            return CompleteFrameInPlace(messageId, channel, bodyLength, sequence, flags);
        }

        private int CompleteFrameInPlace(
            ushort messageId,
            NetworkChannel channel,
            int payloadLength,
            uint sequence,
            NetworkMessageFlags flags)
        {
            int frameLength = NetworkFrameCodec.GetFrameLength(payloadLength);
            if (frameLength > _sendBuffer.Length)
            {
                throw new InvalidOperationException("Frame exceeds the send buffer.");
            }

            var bodySpan = new ReadOnlySpan<byte>(
                _sendBuffer,
                NetworkWireProtocol.HeaderLength,
                payloadLength);
            uint checksum = NetworkFrameCodec.ComputeChecksum(messageId, channel, flags, sequence, bodySpan);
            var header = new NetworkEnvelopeHeader(
                messageId,
                channel,
                payloadLength,
                sequence,
                checksum,
                flags);
            NetworkFrameCodec.WriteHeader(_sendBuffer, 0, header);
            return frameLength;
        }

        private uint NextSendSequence()
        {
            uint sequence = unchecked((uint)Interlocked.Increment(ref _sendSequence));
            if (sequence == 0u)
            {
                sequence = unchecked((uint)Interlocked.Increment(ref _sendSequence));
            }

            return sequence;
        }

        private NetworkSendResult SendToConnection(
            LiteNetLibConnection connection,
            ushort messageId,
            ReadOnlySpan<byte> payload,
            NetworkChannel channel)
        {
            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.ChannelUnavailable, channelId, connection);
            }

            if (payload.Length <= 0 || payload.Length > limit)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId, connection);
            }

            int frameLength = BuildFrame(messageId, channel, payload);
            return _transport.Send(connection, new ArraySegment<byte>(_sendBuffer, 0, frameLength), channelId);
        }

        private NetworkSendResult SendSerializedToConnection<T>(
            LiteNetLibConnection connection,
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel) where T : struct
        {
            int channelId = _transport.GetChannelId(channel);
            int limit = GetMaxPayloadSize(messageId, channel);
            if (limit <= 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.ChannelUnavailable, channelId, connection);
            }

            uint sequence = NextSendSequence();
            if (!TryBuildSerializedFrame(
                    messageId,
                    channel,
                    in value,
                    serializer,
                    limit,
                    sequence,
                    out int frameLength))
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId, connection);
            }

            return _transport.Send(
                connection,
                new ArraySegment<byte>(_sendBuffer, 0, frameLength),
                channelId);
        }

        private bool TryBuildSerializedFrame<T>(
            ushort messageId,
            NetworkChannel channel,
            in T value,
            INetSerializer serializer,
            int maximumPayloadSize,
            uint sequence,
            out int frameLength) where T : struct
        {
            int payloadLength;

            if (_options.Protector == null)
            {
                // The serializer writes into the final frame body, avoiding an intermediate
                // payload buffer and a second copy before LiteNetLib queues the packet.
                serializer.Serialize(
                    in value,
                    _sendBuffer,
                    NetworkWireProtocol.HeaderLength,
                    out payloadLength);

                if (payloadLength <= 0 || payloadLength > maximumPayloadSize)
                {
                    frameLength = 0;
                    return false;
                }

                frameLength = CompleteFrameInPlace(
                    messageId,
                    channel,
                    payloadLength,
                    sequence,
                    GetMessageFlags(channel));
                return true;
            }

            serializer.Serialize(in value, _unprotectBuffer, 0, out payloadLength);
            if (payloadLength <= 0 || payloadLength > maximumPayloadSize)
            {
                frameLength = 0;
                return false;
            }

            frameLength = BuildFrame(
                messageId,
                channel,
                new ReadOnlySpan<byte>(_unprotectBuffer, 0, payloadLength),
                sequence);
            return true;
        }

        private static NetworkMessageFlags GetMessageFlags(NetworkChannel channel)
        {
            switch (channel)
            {
                case NetworkChannel.Reliable:
                    return NetworkMessageFlags.Reliable | NetworkMessageFlags.Ordered;
                case NetworkChannel.ReliableUnordered:
                    return NetworkMessageFlags.Reliable;
                case NetworkChannel.UnreliableSequenced:
                    return NetworkMessageFlags.Ordered;
                default:
                    return NetworkMessageFlags.None;
            }
        }

        private static void ValidateOptions(LiteNetLibEndpointOptions options)
        {
            int maximumPayloadSize =
                NetworkConstants.MaxMTU - NetworkWireProtocol.HeaderLength;
            if (options.MaxPayloadSize <= 0 || options.MaxPayloadSize > maximumPayloadSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    $"MaxPayloadSize must be between 1 and {maximumPayloadSize}.");
            }

            if (options.MaxReplayConnections <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    "MaxReplayConnections must be positive.");
            }

            if (options.MaxReplayStreamsPerConnection <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    "MaxReplayStreamsPerConnection must be positive.");
            }

            if (options.ReplayIdleTimeoutSeconds <= 0d
                || double.IsNaN(options.ReplayIdleTimeoutSeconds)
                || double.IsInfinity(options.ReplayIdleTimeoutSeconds))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    "ReplayIdleTimeoutSeconds must be finite and positive.");
            }

            if (options.RequirePayloadProtection && options.Protector == null)
            {
                throw new ArgumentException(
                    "RequirePayloadProtection needs an INetworkPayloadProtector.",
                    nameof(options));
            }

            if (options.Protector != null
                && (options.Protector.Overhead < 0
                    || options.Protector.Overhead >= options.MaxPayloadSize))
            {
                throw new ArgumentException(
                    "Protector overhead must be non-negative and smaller than MaxPayloadSize.",
                    nameof(options));
            }
        }

        private void HandleDataReceived(INetConnection connection, ArraySegment<byte> frame, int channelId)
        {
            EnsureOwnerThread();
            if (!IsAcceptingMessages || frame.Array == null)
            {
                return;
            }

            NetworkFrameResult frameResult = NetworkFrameCodec.TryReadPayload(frame, out NetworkEnvelopeHeader header, out ArraySegment<byte> body);
            if (frameResult != NetworkFrameResult.Valid || body.Array == null)
            {
                return;
            }

            int routeLimit = GetMaxPayloadSize(header.MessageId, header.Channel);
            int wireLimit = routeLimit + (_options.Protector != null ? _options.Protector.Overhead : 0);
            if (routeLimit <= 0 || header.PayloadLength > wireLimit)
            {
                return;
            }

            bool encrypted = (header.Flags & NetworkMessageFlags.Encrypted) != 0;
            if (_options.RequirePayloadProtection && !encrypted)
            {
                return;
            }

            ReadOnlyMemory<byte> plaintext =
                new ReadOnlyMemory<byte>(body.Array, body.Offset, body.Count);
            if (encrypted)
            {
                if (_options.Protector == null)
                {
                    return;
                }

                if (!_options.Protector.TryUnprotect(
                        plaintext.Span,
                        header.MessageId,
                        header.Channel,
                        header.Sequence,
                        _unprotectBuffer,
                        out int recovered))
                {
                    return;
                }

                plaintext = new ReadOnlyMemory<byte>(_unprotectBuffer, 0, recovered);
                header = new NetworkEnvelopeHeader(
                    header.MessageId,
                    header.Channel,
                    recovered,
                    header.Sequence,
                    header.Checksum,
                    header.Flags);
            }

            if (_options.EnableMessageValidation && _validator.Validate(header.MessageId, header.PayloadLength) != ValidationResult.Valid)
            {
                return;
            }

            if (_options.Policies != null && !IsPolicySatisfied(_options.Policies, header.MessageId, connection, plaintext.Length))
            {
                return;
            }

            double monotonicSeconds =
                _options.RateLimiter != null || _options.RejectReplays
                    ? MonotonicSeconds()
                    : 0d;
            int bucketId = connection.ConnectionId + 1;
            if (_options.RateLimiter != null
                && !_options.RateLimiter.TryConsume(
                    bucketId,
                    plaintext.Length,
                    monotonicSeconds))
            {
                return;
            }

            // A captured frame carries a valid checksum, so range checks alone cannot tell a
            // replay from a fresh send. The guard rejects a sequence already seen on the stream.
            if (_options.RejectReplays)
            {
                if (!_replayGuard.TryAccept(
                        bucketId,
                        header.MessageId,
                        header.Sequence,
                        monotonicSeconds))
                {
                    return;
                }
            }

            NetworkMessageDirection direction = connection is LiteNetLibConnection peer && peer.IsServerSide
                ? NetworkMessageDirection.ClientToServer
                : NetworkMessageDirection.ServerToClient;

            var message = NetworkMessagePayload.FromMemory(
                connection,
                direction,
                in header,
                plaintext);
            try
            {
                _handlers.TryDispatch(in message);
            }
            catch (Exception e)
            {
                // A handler fault must not abort the poll loop and strand later frames.
                _handlerFailures++;
                Log.Error(e, "Message handler " + header.MessageId + " threw.");
            }
        }

        private void Subscribe()
        {
            if (_subscribed)
            {
                return;
            }

            _transport.OnDataReceived += HandleDataReceived;
            _transport.OnClientDisconnected += HandleClientDisconnected;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
            {
                return;
            }

            _transport.OnDataReceived -= HandleDataReceived;
            _transport.OnClientDisconnected -= HandleClientDisconnected;
            _subscribed = false;
        }

        private bool IsPolicySatisfied(
            MessageSecurityPolicyRegistry policies,
            ushort messageId,
            INetConnection connection,
            int plaintextLength)
        {
            MessageSecurityPolicy policy = policies.GetPolicy(messageId);

            if (plaintextLength > policy.MaxPayloadSize)
            {
                return false;
            }

            if (policy.RequireAuthenticatedConnection && !connection.IsAuthenticated)
            {
                return false;
            }

            if (policy.RequireEncryptedTransport && !_transport.IsEncrypted)
            {
                return false;
            }

            // A signature requirement is satisfied only when a protector is installed; without
            // one there is nothing that can authenticate the message.
            if (policy.RequireSignature && _options.Protector == null)
            {
                return false;
            }

            return true;
        }

        private void HandleClientDisconnected(INetConnection connection)
        {
            // Drop the window with the connection; a long-lived server would otherwise retain one
            // entry per peer that ever joined.
            _replayGuard.Forget(connection.ConnectionId + 1);
            _options.RateLimiter?.RemoveConnection(connection.ConnectionId + 1);
        }

        private int ResolveChannelOrZero(NetworkChannel channel)
        {
            try
            {
                return _transport.GetChannelId(channel);
            }
            catch (ArgumentOutOfRangeException)
            {
                return 0;
            }
        }

        private static double MonotonicSeconds()
        {
            // Stopwatch timestamps are monotonic and unaffected by wall-clock adjustments, which
            // is what a replay window needs.
            return (double)System.Diagnostics.Stopwatch.GetTimestamp()
                   / System.Diagnostics.Stopwatch.Frequency;
        }

        private void EnsureOwnerThread()
        {
            if (Environment.CurrentManagedThreadId != _ownerThreadId)
            {
                throw new InvalidOperationException("The endpoint is owned by the thread that created it.");
            }
        }
    }
}
