namespace CycloneGames.Networking.Serialization
{
    /// <summary>
    /// Optional endpoint capability that can serialize a value directly into its frame-building path.
    /// </summary>
    /// <remarks>
    /// The transport remains byte-oriented. Product composition selects one <see cref="INetSerializer"/>
    /// and reuses it for the session. Implementations must reject values that exceed their transport
    /// route limits.
    /// </remarks>
    public interface INetworkSerializedMessageEndpoint : INetworkMessageEndpoint
    {
        NetworkSendResult SendToServer<T>(
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel = NetworkChannel.Reliable) where T : struct;

        NetworkSendResult SendToClient<T>(
            INetConnection connection,
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel = NetworkChannel.Reliable) where T : struct;

        NetworkSendResult BroadcastToClients<T>(
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel = NetworkChannel.Reliable) where T : struct;

        NetworkSendResult Broadcast<T>(
            System.Collections.Generic.IReadOnlyList<INetConnection> connections,
            ushort messageId,
            in T value,
            INetSerializer serializer,
            NetworkChannel channel = NetworkChannel.Reliable) where T : struct;
    }
}
