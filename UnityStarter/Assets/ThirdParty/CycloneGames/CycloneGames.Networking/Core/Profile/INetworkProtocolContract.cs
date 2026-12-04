namespace CycloneGames.Networking
{
    /// <summary>
    /// Common read-only compatibility surface for module or session protocol contracts.
    /// </summary>
    public interface INetworkProtocolContract
    {
        ulong Fingerprint { get; }
    }
}
