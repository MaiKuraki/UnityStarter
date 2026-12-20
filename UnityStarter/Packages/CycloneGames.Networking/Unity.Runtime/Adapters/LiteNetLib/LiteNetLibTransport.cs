using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using CycloneGames.Networking.Security;
using LiteNetLib;

namespace CycloneGames.Networking.LiteNetLib
{
    public sealed class LiteNetLibTransportOptions
    {
        /// <summary>Listen port on the server, connect port on the client. A host uses one value for both.</summary>
        public ushort Port = 9050;
        /// <summary>Connect target used when <c>StartClient</c> receives no address. The listener always binds all interfaces.</summary>
        public string RemoteHost = "127.0.0.1";
        public string ConnectionKey = string.Empty;
        public int MaxConnections = 64;
        public int UpdateIntervalMs = 15;
        public int DisconnectTimeoutMs = 5000;
    }

    /// <summary>
    /// LiteNetLib transport. Channel ids map one-to-one onto LiteNetLib channels, so ordered
    /// traffic on one channel never blocks another. A host starts a listener and a client
    /// against loopback, which keeps peer accounting identical to a remote session.
    /// </summary>
    /// <remarks>
    /// The owner thread drives <see cref="PollEvents"/>; nothing here depends on a game loop.
    /// A Unity client uses <c>LiteNetLibTransportPump</c>; a headless host polls in its own loop.
    /// </remarks>
    public sealed class LiteNetLibTransport : IPollableTransport, INetworkLifecycleProvider, INetworkFeatureProvider, IDisposable
    {
        public const byte ChannelReliable = 0;
        public const byte ChannelReliableUnordered = 1;
        public const byte ChannelUnreliable = 2;
        public const byte ChannelSequenced = 3;
        public const byte ChannelCount = 4;

        // The transport keeps a running mean of RTT samples. Once the count passes this bound the
        // accumulator is halved so a long session cannot drift toward an old value.
        private const int RttSampleRebaseThreshold = 1024;

        private readonly LiteNetLibTransportOptions _options;
        private readonly Dictionary<int, LiteNetLibConnection> _connections;
        private readonly List<LiteNetLibConnection> _connectionScratch;

        private NetManager _server;
        private NetManager _client;
        private Listener _serverListener;
        private Listener _clientListener;

        private long _bytesSent;
        private long _bytesReceived;
        private int _packetsSent;
        private int _packetsReceived;
        private int _droppedPackets;
        private int _rttSum;
        private int _rttSamples;

        private NetworkLifecycleState _state = NetworkLifecycleState.Stopped;
        private TransportError _lastError;
        private string _lastErrorMessage = string.Empty;
        private bool _disposed;

        public LiteNetLibTransport(LiteNetLibTransportOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (options.MaxConnections <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "MaxConnections must be positive.");
            }

            if (options.UpdateIntervalMs <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "UpdateIntervalMs must be positive.");
            }

            if (options.DisconnectTimeoutMs <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "DisconnectTimeoutMs must be positive.");
            }

            // Sized to the configured cap so a full server never resizes either collection.
            _connections = new Dictionary<int, LiteNetLibConnection>(options.MaxConnections);
            _connectionScratch = new List<LiteNetLibConnection>(options.MaxConnections);
        }

        public bool IsServer => _server != null && _server.IsRunning;
        public bool IsClient => _client != null && _client.IsRunning;
        public bool IsRunning => IsServer || IsClient;
        public bool IsEncrypted => false;
        public bool Available => true;

        public NetworkBackendFeatures Features => NetworkBackendFeatures.RealtimeTransport;

        public NetworkTransportCapabilities Capabilities => new NetworkTransportCapabilities(
            "LiteNetLib",
            NetworkTransportFeatureFlags.Client
            | NetworkTransportFeatureFlags.Server
            | NetworkTransportFeatureFlags.Host
            | NetworkTransportFeatureFlags.Reliable
            | NetworkTransportFeatureFlags.Unreliable
            | NetworkTransportFeatureFlags.Sequenced
            | NetworkTransportFeatureFlags.Fragmentation
            | NetworkTransportFeatureFlags.DedicatedServerCompatible
            | NetworkTransportFeatureFlags.MainThreadOnly,
            NetworkChannelFlags.All,
            _options.MaxConnections,
            NetworkConstants.MaxMTU,
            NetworkConstants.MaxMTU,
            NetworkConstants.DefaultMTU);

        public event Action<INetConnection> OnClientConnected;
        public event Action<INetConnection> OnClientDisconnected;
        public event Action OnConnectedToServer;
        public event Action OnDisconnectedFromServer;
        public event Action<INetConnection, TransportError, string> OnError;
        public event Action<INetConnection, ArraySegment<byte>, int> OnDataReceived;

        /// <summary>
        /// Connection this process uses to reach the authority. Null when the process runs
        /// without a client manager, which is the dedicated-server case.
        /// </summary>
        internal LiteNetLibConnection AuthorityConnection
        {
            get
            {
                if (_client == null || _client.FirstPeer == null)
                {
                    return null;
                }

                int id = _client.FirstPeer.Id | LiteNetLibConnection.ClientSideIdFlag;
                return _connections.TryGetValue(id, out LiteNetLibConnection connection) ? connection : null;
            }
        }

        /// <summary>
        /// Live connections. The collection is the internal table; callers read it in place.
        /// </summary>
        internal Dictionary<int, LiteNetLibConnection>.ValueCollection Connections => _connections.Values;

        /// <summary>Live connection count. Used by diagnostics and integration tests.</summary>
        public int ConnectionCount => _connections.Count;

        public int GetChannelId(NetworkChannel channel)
        {
            switch (channel)
            {
                case NetworkChannel.Reliable: return ChannelReliable;
                case NetworkChannel.ReliableUnordered: return ChannelReliableUnordered;
                case NetworkChannel.Unreliable: return ChannelUnreliable;
                case NetworkChannel.UnreliableSequenced: return ChannelSequenced;
                default:
                    throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unknown network channel.");
            }
        }

        public int GetMaxPacketSize(int channelId)
        {
            // LiteNetLib fragments anything above the negotiated MTU, and a lost fragment forces
            // the whole message to be resent. Report the pre-discovery floor so callers size a
            // message to one packet; chunking at the application layer is cheaper than letting
            // the transport fragment.
            return Math.Max(0, NetConstants.InitialMtu - NetworkWireProtocol.HeaderLength);
        }

        public NetworkStatistics GetStatistics()
        {
            float averageRtt = _rttSamples == 0 ? 0f : (float)_rttSum / _rttSamples;
            return new NetworkStatistics(
                _bytesSent,
                _bytesReceived,
                _packetsSent,
                _packetsReceived,
                _connections.Count,
                _droppedPackets,
                averageRtt);
        }

        public NetworkLifecycleSnapshot GetLifecycleSnapshot()
        {
            return new NetworkLifecycleSnapshot(
                _state,
                Features,
                _lastError,
                _lastErrorMessage,
                Available,
                IsRunning,
                IsServer,
                IsClient,
                IsEncrypted);
        }

        public void StartServer()
        {
            if (_disposed)
            {
                return;
            }

            Stop();
            _serverListener = new Listener(this, true);
            _server = CreateManager(_serverListener);
            if (!_server.Start(_options.Port))
            {
                Fail(TransportError.Unexpected, "Listener failed to bind port " + _options.Port + ".");
                return;
            }

            _state = NetworkLifecycleState.ServerRunning;
        }

        public void StartClient(string address)
        {
            if (_disposed)
            {
                return;
            }

            string target = string.IsNullOrEmpty(address) ? _options.RemoteHost : address;

            // A host keeps its listener alive and adds a client against loopback. Both managers
            // poll independently, so the host's own player is an ordinary connection.
            if (_client == null)
            {
                _clientListener = new Listener(this, false);
                _client = CreateManager(_clientListener);
                if (!_client.Start())
                {
                    Fail(TransportError.Unexpected, "Client socket failed to start.");
                    return;
                }
            }

            _client.Connect(target, _options.Port, _options.ConnectionKey);
            _state = IsServer ? NetworkLifecycleState.HostRunning : NetworkLifecycleState.StartingClient;
        }

        public void Stop()
        {
            if (_client != null)
            {
                _client.Stop();
                _client = null;
                _clientListener = null;
            }

            if (_server != null)
            {
                _server.Stop();
                _server = null;
                _serverListener = null;
            }

            if (_connections.Count > 0)
            {
                _connectionScratch.Clear();
                foreach (KeyValuePair<int, LiteNetLibConnection> pair in _connections)
                {
                    _connectionScratch.Add(pair.Value);
                }

                _connections.Clear();
                for (int i = 0; i < _connectionScratch.Count; i++)
                {
                    OnClientDisconnected?.Invoke(_connectionScratch[i]);
                }

                _connectionScratch.Clear();
            }

            _state = NetworkLifecycleState.Stopped;
        }

        public void PollEvents()
        {
            if (_server != null)
            {
                _server.PollEvents();
            }

            if (_client != null)
            {
                _client.PollEvents();
            }
        }

        public void Disconnect(INetConnection connection)
        {
            if (connection is LiteNetLibConnection target)
            {
                target.Peer.Disconnect();
                RemoveConnection(target);
            }
        }

        public NetworkSendResult Send(INetConnection connection, in ArraySegment<byte> payload, int channelId)
        {
            if (connection is not LiteNetLibConnection target || !target.IsConnected)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId, connection);
            }

            if (payload.Array == null || payload.Count <= 0)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId, connection);
            }

            if (channelId < 0 || channelId >= ChannelCount)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.ChannelUnavailable, channelId, connection);
            }

            target.Peer.Send(
                payload.Array,
                payload.Offset,
                payload.Count,
                (byte)channelId,
                ToDeliveryMethod(channelId));

            _bytesSent += payload.Count;
            _packetsSent++;
            return NetworkSendResult.Accepted(payload.Count, channelId, connection);
        }

        public NetworkSendResult Broadcast(IReadOnlyList<INetConnection> connections, in ArraySegment<byte> payload, int channelId)
        {
            if (connections == null)
            {
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload, channelId);
            }

            NetworkSendResult last = NetworkSendResult.Fail(NetworkSendStatus.NotConnected, channelId);
            int accepted = 0;
            for (int i = 0; i < connections.Count; i++)
            {
                NetworkSendResult result = Send(connections[i], in payload, channelId);
                if (result.Status == NetworkSendStatus.Accepted)
                {
                    accepted++;
                    last = result;
                }
            }

            return accepted == 0 ? last : NetworkSendResult.Accepted(payload.Count, channelId);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Stop();
        }

        private NetManager CreateManager(Listener listener)
        {
            return new NetManager(listener)
            {
                ChannelsCount = ChannelCount,
                UpdateTime = _options.UpdateIntervalMs,
                DisconnectTimeout = _options.DisconnectTimeoutMs,
                AutoRecycle = true,
                UnsyncedEvents = false,
            };
        }

        private static DeliveryMethod ToDeliveryMethod(int channelId)
        {
            switch (channelId)
            {
                case ChannelReliable: return DeliveryMethod.ReliableOrdered;
                case ChannelReliableUnordered: return DeliveryMethod.ReliableUnordered;
                case ChannelUnreliable: return DeliveryMethod.Unreliable;
                case ChannelSequenced: return DeliveryMethod.Sequenced;
                default: return DeliveryMethod.ReliableOrdered;
            }
        }

        private void Fail(TransportError error, string message)
        {
            _lastError = error;
            _lastErrorMessage = message ?? string.Empty;
            _state = NetworkLifecycleState.Faulted;
            OnError?.Invoke(null, error, _lastErrorMessage);
        }

        private void HandlePeerConnected(NetPeer peer, bool serverSide)
        {
            var connection = new LiteNetLibConnection(peer, serverSide);
            _connections[connection.ConnectionId] = connection;

            if (serverSide)
            {
                _state = NetworkLifecycleState.ServerRunning;
                OnClientConnected?.Invoke(connection);
            }
            else
            {
                _state = IsServer ? NetworkLifecycleState.HostRunning : NetworkLifecycleState.ClientRunning;
                OnConnectedToServer?.Invoke();
            }
        }

        private void HandlePeerDisconnected(NetPeer peer, bool serverSide)
        {
            int id = serverSide ? peer.Id : peer.Id | LiteNetLibConnection.ClientSideIdFlag;
            if (_connections.TryGetValue(id, out LiteNetLibConnection connection))
            {
                RemoveConnection(connection);
            }

            if (!serverSide)
            {
                _state = IsServer ? NetworkLifecycleState.HostRunning : NetworkLifecycleState.Stopped;
            }
        }

        private void RemoveConnection(LiteNetLibConnection connection)
        {
            if (connection == null || !_connections.Remove(connection.ConnectionId))
            {
                return;
            }

            if (connection.IsServerSide)
            {
                OnClientDisconnected?.Invoke(connection);
            }
            else
            {
                OnDisconnectedFromServer?.Invoke();
            }
        }

        private void HandleReceive(NetPeer peer, NetPacketReader reader, byte channel, bool serverSide)
        {
            int length = reader.AvailableBytes;
            if (length <= 0)
            {
                reader.Recycle();
                return;
            }

            int id = serverSide ? peer.Id : peer.Id | LiteNetLibConnection.ClientSideIdFlag;
            if (!_connections.TryGetValue(id, out LiteNetLibConnection connection))
            {
                _droppedPackets++;
                reader.Recycle();
                return;
            }

            // The subscriber consumes the span before returning; nothing outlives this callback.
            ArraySegment<byte> payload = reader.GetRemainingBytesSegment();
            _bytesReceived += payload.Count;
            _packetsReceived++;
            OnDataReceived?.Invoke(connection, payload, channel);
            reader.Recycle();
        }

        private void HandleLatency(NetPeer peer, int latency, bool serverSide)
        {
            _rttSum += latency;
            _rttSamples++;
            if (_rttSamples > RttSampleRebaseThreshold)
            {
                _rttSum /= 2;
                _rttSamples /= 2;
            }

            int id = serverSide ? peer.Id : peer.Id | LiteNetLibConnection.ClientSideIdFlag;
            if (_connections.TryGetValue(id, out LiteNetLibConnection connection))
            {
                connection.UpdateLatency(latency);
            }
        }

        private sealed class Listener : INetEventListener
        {
            private readonly LiteNetLibTransport _owner;
            private readonly bool _serverSide;

            internal Listener(LiteNetLibTransport owner, bool serverSide)
            {
                _owner = owner;
                _serverSide = serverSide;
            }

            public void OnConnectionRequest(ConnectionRequest request)
            {
                if (_owner._server != null && _owner._server.ConnectedPeersCount < _owner._options.MaxConnections)
                {
                    request.AcceptIfKey(_owner._options.ConnectionKey);
                }
                else
                {
                    request.Reject();
                }
            }

            public void OnPeerConnected(NetPeer peer)
            {
                _owner.HandlePeerConnected(peer, _serverSide);
            }

            public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
            {
                _owner.HandlePeerDisconnected(peer, _serverSide);
            }

            public void OnNetworkError(IPEndPoint endPoint, SocketError socketError)
            {
                _owner.Fail(TransportError.Unexpected, socketError.ToString());
            }

            public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod)
            {
                _owner.HandleReceive(peer, reader, channelNumber, _serverSide);
            }

            public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType)
            {
                reader.Recycle();
            }

            public void OnNetworkLatencyUpdate(NetPeer peer, int latency)
            {
                _owner.HandleLatency(peer, latency, _serverSide);
            }
        }
    }
}
