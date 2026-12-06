using System;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>
    /// One local ownership share of an <see cref="AssetRef{AnimationClip}"/> backend lease.
    /// Disposal is idempotent when it succeeds; a failed final backend release remains retryable.
    /// </summary>
    public sealed class AnimationClipLease : IDisposable
    {
        private AnimationClipLeaseSet _owner;
        private readonly AnimationClipLeaseSet.Entry _entry;
        private readonly int _generation;

        internal AnimationClipLease(
            AnimationClipLeaseSet owner,
            AnimationClipLeaseSet.Entry entry,
            int generation)
        {
            _owner = owner;
            _entry = entry;
            _generation = generation;
        }

        public AssetRef<AnimationClip> Reference => _entry.Reference;

        /// <summary>True while this local lease still contributes to the scope's active count.</summary>
        public bool IsActive => _owner != null && _owner.IsLeaseActive(_entry, _generation);

        /// <summary>Returns the clip only after its backend operation succeeded and this lease remains active.</summary>
        public bool TryGetClip(out AnimationClip clip)
        {
            if (_owner != null && _owner.TryGetClip(_entry, _generation, out clip))
            {
                return true;
            }

            clip = null;
            return false;
        }

        public void Dispose()
        {
            AnimationClipLeaseSet owner = _owner;
            if (owner == null)
            {
                return;
            }

            if (owner.ReleaseLease(_entry, _generation))
            {
                _owner = null;
            }
        }
    }
}
