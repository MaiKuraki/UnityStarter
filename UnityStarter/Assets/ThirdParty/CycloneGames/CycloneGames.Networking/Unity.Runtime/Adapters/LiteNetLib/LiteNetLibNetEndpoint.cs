using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.Logging;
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
        public int MaxPayloadSize = NetworkConstants.DefaultMaxPayloadSize;
        public int MaxReplayConnections = 256;
        public int MaxReplayStreamsPerConnection = 64;
        public double ReplayIdleTimeoutSeconds = 30d;
        public INetworkPayloadProtector Protector;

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
    public sealed class LiteNetLibNetEndpoint : INetworkMessageEndpoint, IDisposable
    {
        private readonly LiteNetLibTransport _transport;
        private readonly LiteNetLibEndpointOptions _options;
        private readonly NetworkMessageHandlerRegistry _handlers = new NetworkMessageHandlerRegistry(64);
        private readonly MessageValidator _validator;
        private readonly NetworkReplayGuard _replayGuard;
        private readonly int _ownerThreadId;
        private static readonly LogChannel Log = NetworkingLiteNetLibAdapterLog.Channel;
        private readonly byte[] _sendBuffer = new byte[NetworkConstants.MaxMTU];
        private readonly byte[] _protectBuffer = new byte[NetworkConstants.MaxMTU];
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
            var frame = new ArraySegment<byte>(_sendBuffer, 0, frameLength);
            int accepted = 0;
            NetworkSendResult last = NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId);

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

            for (int i = 0; i < _broadcastScratch.Count; i++)
            {
                NetworkSendResult result = _transport.Send(_broadcastScratch[i], in frame, channelId);
                if (result.Status == NetworkSendStatus.Accepted)
                {
                    accepted++;
                    last = result;
                }
            }

            return accepted == 0 ? last : NetworkSendResult.Accepted(frameLength, channelId);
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
            var frame = new ArraySegment<byte>(_sendBuffer, 0, frameLength);
            int accepted = 0;
            NetworkSendResult last = NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId);

            for (int i = 0; i < connections.Count; i++)
            {
                NetworkSendResult result = _transport.Send(connections[i], in frame, channelId);
                if (result.Status == NetworkSendStatus.Accepted)
                {
                    accepted++;
                    last = result;
                }
            }

            return accepted == 0 ? last : NetworkSendResult.Accepted(frameLength, channelId);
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
            uint sequence = unchecked((uint)Interlocked.Increment(ref _sendSequence));
            if (sequence == 0u)
            {
                sequence = unchecked((uint)Interlocked.Increment(ref _sendSequence));
            }

            NetworkMessageFlags flags = GetMessageFlags(channel);
            ReadOnlySpan<byte> body = payload;

            if (_options.Protector != null)
            {
                if (!_options.Protector.TryProtect(payload, messageId, channel, sequence, _protectBuffer, out int protectedLength))
                {
                    throw new InvalidOperationException("Payload protection failed.");
                }

                body = new ReadOnlySpan<byte>(_protectBuffer, 0, protectedLength);
                flags |= NetworkMessageFlags.Encrypted;
            }

            int frameLength = NetworkFrameCodec.GetFrameLength(body.Length);
            if (frameLength > _sendBuffer.Length)
            {
                throw new InvalidOperationException("Frame exceeds the send buffer.");
            }

            body.CopyTo(new Span<byte>(_sendBuffer, NetworkWireProtocol.HeaderLength, body.Length));

            var bodySpan = new ReadOnlySpan<byte>(_sendBuffer, NetworkWireProtocol.HeaderLength, body.Length);
            uint checksum = NetworkFrameCodec.ComputeChecksum(messageId, channel, flags, sequence, bodySpan);
            var header = new NetworkEnvelopeHeader(messageId, channel, body.Length, sequence, checksum, flags);
            NetworkFrameCodec.WriteHeader(_sendBuffer, 0, header);
            return frameLength;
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

            ReadOnlySpan<byte> plaintext = new ReadOnlySpan<byte>(body.Array, body.Offset, body.Count);
            if ((header.Flags & NetworkMessageFlags.Encrypted) != 0)
            {
                if (_options.Protector == null)
                {
                    return;
                }

                if (!_options.Protector.TryUnprotect(plaintext, header.MessageId, header.Channel, header.Sequence, _unprotectBuffer, out int recovered))
                {
                    return;
                }

                plaintext = new ReadOnlySpan<byte>(_unprotectBuffer, 0, recovered);
            }

            if (_options.EnableMessageValidation && _validator.Validate(header.MessageId, header.PayloadLength) != ValidationResult.Valid)
            {
                return;
            }

            if (_options.Policies != null && !IsPolicySatisfied(_options.Policies, header.MessageId, connection, plaintext.Length))
            {
                return;
            }

            // A captured frame carries a valid checksum, so range checks alone cannot tell a
            // replay from a fresh send. The guard rejects a sequence already seen on the stream.
            if (_options.RejectReplays)
            {
                int replayKey = connection.ConnectionId + 1;
                if (!_replayGuard.TryAccept(replayKey, header.MessageId, header.Sequence, MonotonicSeconds()))
                {
                    return;
                }
            }

            NetworkMessageDirection direction = connection is LiteNetLibConnection peer && peer.IsServerSide
                ? NetworkMessageDirection.ClientToServer
                : NetworkMessageDirection.ServerToClient;

            var message = new NetworkMessagePayload(connection, direction, in header, plaintext);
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
