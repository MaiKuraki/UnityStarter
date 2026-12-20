using System;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>
    /// Owns animation clip leases for one profile, world/session or actor lifetime.
    /// Close playback and clear native Playable caches before disposing this scope.
    /// </summary>
    public sealed class AnimationClipAssetScope : IDisposable
    {
        private readonly AnimationClipLeaseSet _leases;

        public AnimationClipAssetScope(
            IAssetPackage package,
            AnimationClipAssetScopeKind kind,
            string owner,
            string bucket,
            string tag)
        {
            _leases = new AnimationClipLeaseSet(package, kind, owner, bucket, tag);
        }

        public AnimationClipAssetScopeKind Kind => _leases.Kind;
        public string Owner => _leases.Owner;
        public string Bucket => _leases.Bucket;
        public string Tag => _leases.Tag;
        public bool IsClosing => _leases.IsClosing;
        public bool IsDisposed => _leases.IsDisposed;

        /// <summary>Low-level lease collection for callers that manage several logical retain identities.</summary>
        public AnimationClipLeaseSet Leases => _leases;

        public AnimationClipLeaseStatus TryRetain(
            in AssetRef<AnimationClip> reference,
            out AnimationClipLease lease)
        {
            return _leases.TryRetain(in reference, out lease);
        }

        public bool TryGetClip(in AssetRef<AnimationClip> reference, out AnimationClip clip)
        {
            return _leases.TryGetClip(in reference, out clip);
        }

        public AnimationClipAssetScopeSnapshot GetSnapshot()
        {
            return _leases.GetSnapshot();
        }

        public void Dispose()
        {
            _leases.Dispose();
        }
    }
}
