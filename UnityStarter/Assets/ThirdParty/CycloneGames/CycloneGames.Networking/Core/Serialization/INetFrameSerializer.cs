using System;

namespace CycloneGames.Networking.Serialization
{
    /// <summary>
    /// Optional serializer contract for canonical frame deserialization.
    /// </summary>
    /// <remarks>
    /// Implementations can validate that the formatter consumed the complete payload without
    /// copying it. This is stricter than <see cref="INetSerializer.Deserialize{T}(ReadOnlySpan{byte})"/>,
    /// which remains the span-based compatibility surface for existing adapters.
    /// Implementations must consume the memory synchronously and must not retain it.
    /// </remarks>
    public interface INetFrameSerializer
    {
        T DeserializeFrame<T>(ReadOnlyMemory<byte> data) where T : struct;
    }
}
