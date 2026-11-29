using System;
using LiteNetLib;

namespace CycloneGames.Networking.LiteNetLib
{
    /// <summary>
    /// Wraps one LiteNetLib peer. A host runs a listener and a client that allocate peer ids
    /// from independent counters, so the connection id sets the high bit on the client side
    /// to keep both directions distinguishable inside a single session.
    /// </summary>
    internal sealed class LiteNetLibConnection : INetConnection
    {
        private const int ClientSideIdFlag = 1 << 30;

        private readonly NetPeer _peer;

        internal NetPeer Peer => _peer;
        internal bool IsServerSide { get; }

        public int ConnectionId { get; }
        public string RemoteAddress { get; }
        public bool IsConnected => _peer.ConnectionState == ConnectionState.Connected;
        public bool IsAuthenticated { get; set; }
        public int Ping => _peer.Ping;
        public ConnectionQuality Quality => Classify(_peer.Ping);
        public double Jitter { get; set; }
        public long BytesSent => _peer.Statistics.BytesSent;
        public long BytesReceived => _peer.Statistics.BytesReceived;
        public ulong PlayerId { get; set; }

        internal LiteNetLibConnection(NetPeer peer, bool isServerSide)
        {
            _peer = peer ?? throw new ArgumentNullException(nameof(peer));
            IsServerSide = isServerSide;
            ConnectionId = isServerSide ? peer.Id : peer.Id | ClientSideIdFlag;
            RemoteAddress = peer.Address != null ? peer.Address.ToString() : string.Empty;
        }

        private static ConnectionQuality Classify(int rttMs)
        {
            if (rttMs < 50) return ConnectionQuality.Excellent;
            if (rttMs < 100) return ConnectionQuality.Good;
            if (rttMs < 200) return ConnectionQuality.Fair;
            return ConnectionQuality.Poor;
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
