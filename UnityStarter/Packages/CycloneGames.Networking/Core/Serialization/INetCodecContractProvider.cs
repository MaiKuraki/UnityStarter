namespace CycloneGames.Networking.Serialization
{
    /// <summary>
    /// Optional contract exposed by a serializer adapter that has a stable wire identity.
    /// </summary>
    public interface INetCodecContractProvider
    {
        NetworkCodecContract CodecContract { get; }
    }
}
