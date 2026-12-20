using System;
using LiteNetLib;

namespace CycloneGames.Networking.LiteNetLib
{
    /// <summary>
    /// Wraps one LiteNetLib peer. A host runs a listener and a client that allocate peer ids
    /// from independent counters, so the connection id sets bit 30 on the client side to keep
    /// both directions distinguishable inside a single session.
    /// </summary>
    internal sealed class LiteNetLibConnection : INetConnection
    {
        internal const int ClientSideIdFlag = 1 << 30;

        private readonly NetPeer _peer;
        private RttStatistics _rtt;

        internal NetPeer Peer => _peer;
        internal bool IsServerSide { get; }

        public int ConnectionId { get; }
        public string RemoteAddress { get; }
        public bool IsConnected => _peer.ConnectionState == ConnectionState.Connected;
        public bool IsAuthenticated { get; private set; }
        public int Ping => _peer.Ping;
        public ConnectionQuality Quality => ConnectionQualityPolicy.Classify(_peer.Ping, _rtt.Jitter);
        public double Jitter => _rtt.Jitter;
        public long BytesSent => _peer.Statistics.BytesSent;
        public long BytesReceived => _peer.Statistics.BytesReceived;
        public ulong PlayerId { get; set; }

        internal void UpdateLatency(int roundTripMs)
        {
            _rtt.Sample(roundTripMs);
        }

        /// <summary>
        /// Marks the connection authenticated and binds the identity in one step. Setting the
        /// flag and the id separately would allow a window where one is true and the other is zero.
        /// </summary>
        internal void MarkAuthenticated(ulong playerId)
        {
            PlayerId = playerId;
            IsAuthenticated = true;
        }

        internal LiteNetLibConnection(NetPeer peer, bool isServerSide)
        {
            _peer = peer ?? throw new ArgumentNullException(nameof(peer));
            IsServerSide = isServerSide;
            ConnectionId = isServerSide ? peer.Id : peer.Id | ClientSideIdFlag;
            RemoteAddress = peer.Address != null ? peer.Address.ToString() : string.Empty;
        }


        public bool Equals(INetConnection other)
        {
            return other is LiteNetLibConnection connection && connection.ConnectionId == ConnectionId;
        }

        public override bool Equals(object obj)
        {
            return obj is LiteNetLibConnection other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ConnectionId;
        }
    }
}
