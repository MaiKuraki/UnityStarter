using System;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>
    /// Resolves location-backed animation references through one explicit asset scope. Embedded clips remain
    /// caller-owned and bypass AssetManagement while the scope is active.
    /// </summary>
    public sealed class AssetManagementAnimationClipResolver : IAnimationClipResolver
    {
        private readonly AnimationClipAssetScope _scope;

        public AssetManagementAnimationClipResolver(AnimationClipAssetScope scope)
        {
            _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        }

        public bool TryResolve(in AnimationClipReference reference, out AnimationClip clip)
        {
            clip = null;
            if (_scope.IsClosing || _scope.IsDisposed)
            {
                return false;
            }

            if (reference.EffectiveMode == AnimationClipReferenceMode.Embedded)
            {
                return reference.TryGetEmbeddedClip(out clip);
            }

            var assetReference = new AssetRef<AnimationClip>(reference.Location);
            return _scope.TryGetClip(in assetReference, out clip);
        }
    }
}
