using System;
using CycloneGames.Choreography.Core;
using UnityEngine;

namespace CycloneGames.Choreography.AnimationRuntime
{
    /// <summary>
    /// Maps a Choreography resource reference to a clip already owned by the Choreography resource scope.
    /// This class never loads, retains or releases a resource.
    /// </summary>
    public sealed class ChoreographyAnimationClipResolver
    {
        private readonly IUnityChoreographyResourceResolver _resources;

        public ChoreographyAnimationClipResolver(IUnityChoreographyResourceResolver resources)
        {
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        public bool TryResolve(
            in ChoreographyResourceReference reference,
            out AnimationClip clip)
        {
            if (reference.Kind != ChoreographyResourceKind.Animation
                && reference.Kind != ChoreographyResourceKind.Generic)
            {
                clip = null;
                return false;
            }

            return _resources.TryGetAsset(in reference, out clip) && clip != null;
        }
    }
}
