namespace CycloneGames.Networking
{
    /// <summary>
    /// Common read-only identity surface for module and session protocol contracts.
    /// </summary>
    public interface INetworkProtocolContract
    {
        ulong Fingerprint { get; }
    }
}
