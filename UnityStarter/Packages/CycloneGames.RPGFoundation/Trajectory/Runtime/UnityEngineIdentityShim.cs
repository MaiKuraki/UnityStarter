// Package-local Unity object identity adapter. Unity 6.6 exposes EntityId; earlier editors expose a
// signed 32-bit instance ID. Each assembly keeps only the adapter it uses so runtime packages do not
// reference Editor-only scene query APIs.
using UnityEngine;

namespace CycloneGames.UnityObjectIdentity
{
    /// <summary>
    /// Maps a Unity object to a 64-bit identity token for dictionaries, comparisons and contracts that
    /// must stay engine-independent. Tokens are session-scoped: never persist or replicate them.
    /// </summary>
    internal static class UnityObjectId
    {
        internal const ulong None = 0UL;

        internal static ulong Of(Object target)
        {
            if (target == null)
            {
                return None;
            }

#if UNITY_6000_6_OR_NEWER
            return EntityId.ToULong(target.GetEntityId());
#else
            // Zero-extend: a negative instance id must not sign-extend into 0xFFFF_FFFF_xxxx_xxxx,
            // which would render as a huge token and break equality with the uint-truncated form
            // used elsewhere in the repository.
            return unchecked((ulong)(uint)target.GetInstanceID());
#endif
        }
    }
}
