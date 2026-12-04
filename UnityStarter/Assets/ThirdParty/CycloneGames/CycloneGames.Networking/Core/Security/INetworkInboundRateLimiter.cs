namespace CycloneGames.Networking.Security
{
    /// <summary>
    /// Optional per-connection inbound traffic budget used by canonical endpoints.
    /// </summary>
    public interface INetworkInboundRateLimiter
    {
        bool TryConsume(int connectionId, int payloadBytes, double currentTime);

        void RemoveConnection(int connectionId);
    }
}
