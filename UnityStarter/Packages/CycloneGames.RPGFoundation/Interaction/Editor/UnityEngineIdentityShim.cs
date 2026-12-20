// Package-local Unity object query adapter. Unity 6.6 provides a sort-free FindObjectsByType overload;
// earlier editors require the explicit FindObjectsSortMode.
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
