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

        // Weight of one sample in the jitter average. LiteNetLib reports latency roughly once
        // per second, so 0.2 settles in about five samples without overreacting to a spike.
        private const double JitterSampleWeight = 0.2d;
        private const double JitterHistoryWeight = 0.8d;

        private readonly NetPeer _peer;
        private int _lastRoundTripMs;
        private int _latencySamples;

        internal NetPeer Peer => _peer;
        internal bool IsServerSide { get; }

        public int ConnectionId { get; }
        public string RemoteAddress { get; }
        public bool IsConnected => _peer.ConnectionState == ConnectionState.Connected;
        public bool IsAuthenticated { get; private set; }
        public int Ping => _peer.Ping;
        public ConnectionQuality Quality => Classify(_peer.Ping);
        public double Jitter { get; private set; }
        public long BytesSent => _peer.Statistics.BytesSent;
        public long BytesReceived => _peer.Statistics.BytesReceived;
        public ulong PlayerId { get; set; }

        /// <summary>
        /// Exponentially weighted mean of the absolute RTT delta. The first sample only sets the
        /// baseline; later samples move the average by <see cref="JitterSampleWeight"/>.
        /// </summary>
        internal void UpdateLatency(int roundTripMs)
        {
            if (_latencySamples == 0)
            {
                _lastRoundTripMs = roundTripMs;
                _latencySamples = 1;
                return;
            }

            int delta = roundTripMs - _lastRoundTripMs;
            if (delta < 0)
            {
                delta = -delta;
            }

            _lastRoundTripMs = roundTripMs;
            Jitter = Jitter * JitterHistoryWeight + delta * JitterSampleWeight;

            if (_latencySamples < int.MaxValue)
            {
                _latencySamples++;
            }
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
