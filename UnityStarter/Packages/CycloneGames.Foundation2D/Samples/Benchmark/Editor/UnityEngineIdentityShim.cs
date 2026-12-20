// Package-local Unity identity adapter. Unity 6.6 uses EntityId; Unity 2022 LTS exposes a 32-bit
// instance id. Keep one copy in the assembly that uses it and keep version boundaries aligned
// across package copies. InternalsVisibleTo consumers must use inline branches to avoid CS0436.
using UnityEngine;

namespace CycloneGames.UnityObjectIdentity
{
    /// <summary>
    /// Returns every loaded object of a type, optionally including inactive ones. Results are unordered.
    /// </summary>
    internal static class UnityObjectQuery
    {
        internal static T[] FindAll<T>(bool includeInactive) where T : Object
        {
            FindObjectsInactive inactive = includeInactive
                ? FindObjectsInactive.Include
                : FindObjectsInactive.Exclude;

#if UNITY_6000_6_OR_NEWER
            return Object.FindObjectsByType<T>(inactive);
#else
            return Object.FindObjectsByType<T>(inactive, FindObjectsSortMode.None);
#endif
        }
    }
}
