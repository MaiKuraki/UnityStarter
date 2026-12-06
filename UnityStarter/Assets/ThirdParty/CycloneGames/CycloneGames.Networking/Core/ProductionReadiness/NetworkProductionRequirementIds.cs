using System;

namespace CycloneGames.Networking
{
    public readonly struct NetworkProductionScenarioId : IEquatable<NetworkProductionScenarioId>
    {
        public readonly string Value;

        public NetworkProductionScenarioId(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Production readiness scenario id must not be null or empty.", nameof(value));
            }

            Value = value;
        }

        public bool Equals(NetworkProductionScenarioId other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is NetworkProductionScenarioId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }
    }

    public readonly struct NetworkProductionRequirementId : IEquatable<NetworkProductionRequirementId>
    {
        public readonly string Value;

        public NetworkProductionRequirementId(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Production readiness requirement id must not be null or empty.", nameof(value));
            }

            Value = value;
        }

        public bool Equals(NetworkProductionRequirementId other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is NetworkProductionRequirementId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }
    }

    public readonly struct NetworkFaultId : IEquatable<NetworkFaultId>
    {
        public readonly string Value;

        public NetworkFaultId(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Network fault id must not be null or empty.", nameof(value));
            }

            Value = value;
        }

        public bool Equals(NetworkFaultId other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is NetworkFaultId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }
    }

    public enum NetworkReadinessSeverity : byte
    {
        Info = 0,
        Warning = 1,
        Required = 2,
        Critical = 3
    }

    public static class NetworkProductionRequirementIds
    {
        public static readonly NetworkProductionRequirementId RuntimeProfile = new NetworkProductionRequirementId("runtime.profile");
        public static readonly NetworkProductionRequirementId ConnectionCapacity = new NetworkProductionRequirementId("capacity.connections");
        public static readonly NetworkProductionRequirementId PayloadBudget = new NetworkProductionRequirementId("capacity.payload");
        public static readonly NetworkProductionRequirementId TickBudget = new NetworkProductionRequirementId("simulation.tick_budget");
        public static readonly NetworkProductionRequirementId TimeoutCoherence = new NetworkProductionRequirementId("session.timeout_coherence");
        public static readonly NetworkProductionRequirementId SessionSearch = new NetworkProductionRequirementId("session.search");
        public static readonly NetworkProductionRequirementId Reconnection = new NetworkProductionRequirementId("session.reconnection");
        public static readonly NetworkProductionRequirementId HostMigration = new NetworkProductionRequirementId("session.host_migration");
        public static readonly NetworkProductionRequirementId NodeCapabilities = new NetworkProductionRequirementId("node.capabilities");
        public static readonly NetworkProductionRequirementId ProtocolManifest = new NetworkProductionRequirementId("protocol.manifest");
        public static readonly NetworkProductionRequirementId FaultCoverage = new NetworkProductionRequirementId("fault.coverage");
    }

    public static class NetworkFaultIds
    {
        public static readonly NetworkFaultId Latency = new NetworkFaultId("net.latency");
        public static readonly NetworkFaultId Jitter = new NetworkFaultId("net.jitter");
        public static readonly NetworkFaultId PacketLoss = new NetworkFaultId("net.packet_loss");
        public static readonly NetworkFaultId PacketDuplication = new NetworkFaultId("net.packet_duplication");
        public static readonly NetworkFaultId PacketReorder = new NetworkFaultId("net.packet_reorder");
        public static readonly NetworkFaultId BandwidthCap = new NetworkFaultId("net.bandwidth_cap");
        public static readonly NetworkFaultId ClientDisconnect = new NetworkFaultId("session.client_disconnect");
        public static readonly NetworkFaultId HostDisconnect = new NetworkFaultId("session.host_disconnect");
        public static readonly NetworkFaultId ReconnectStorm = new NetworkFaultId("session.reconnect_storm");
        public static readonly NetworkFaultId BackendUnavailable = new NetworkFaultId("backend.unavailable");
        public static readonly NetworkFaultId ProtocolMismatch = new NetworkFaultId("protocol.mismatch");
        public static readonly NetworkFaultId ClockDrift = new NetworkFaultId("simulation.clock_drift");
        public static readonly NetworkFaultId MobileSuspend = new NetworkFaultId("platform.mobile_suspend");
        public static readonly NetworkFaultId WebGLThrottle = new NetworkFaultId("platform.webgl_throttle");
    }
}
