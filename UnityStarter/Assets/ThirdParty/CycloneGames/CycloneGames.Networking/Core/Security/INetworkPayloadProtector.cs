using System;

namespace CycloneGames.Networking.Security
{
    /// <summary>
    /// Optional payload transform applied after the frame header is decided and before the frame
    /// is handed to the transport. Implementations supply confidentiality, integrity, or both.
    /// </summary>
    /// <remarks>
    /// Only the payload is transformed. The header stays in clear so a receiver can route the
    /// frame without first holding a session key. An implementation that needs header integrity
    /// passes <paramref name="messageId"/>, <paramref name="channel"/>, and
    /// <paramref name="sequence"/> as associated data to its AEAD, which authenticates them
    /// without encrypting them.
    ///
    /// Implementations run on the endpoint's owner thread and must not allocate on the hot path.
    /// </remarks>
    public interface INetworkPayloadProtector
    {
        /// <summary>
        /// Bytes added to every message. Callers subtract this from the route budget before
        /// accepting a payload, so an oversized message is rejected before it reaches the socket.
        /// </summary>
        int Overhead { get; }

        /// <summary>
        /// Writes the protected form of <paramref name="plaintext"/> into
        /// <paramref name="destination"/>. Returns false when the destination is too small or the
        /// message cannot be protected.
        /// </summary>
        bool TryProtect(
            ReadOnlySpan<byte> plaintext,
            ushort messageId,
            NetworkChannel channel,
            uint sequence,
            Span<byte> destination,
            out int written);

        /// <summary>
        /// Writes the recovered plaintext into <paramref name="destination"/>. Returns false when
        /// authentication fails, the message was truncated, or the key is unavailable.
        /// </summary>
        bool TryUnprotect(
            ReadOnlySpan<byte> ciphertext,
            ushort messageId,
            NetworkChannel channel,
            uint sequence,
            Span<byte> destination,
            out int written);
    }
}
