using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using Cysharp.Threading.Tasks;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement
{
    /// <summary>
    /// Main-thread-affine cold-path collection of animation clip backend leases. Distinct
    /// <see cref="AssetRef{AnimationClip}"/> values share one <see cref="IAssetHandle{TAsset}"/> and one local
    /// retain count per logical caller.
    /// </summary>
    public sealed class AnimationClipLeaseSet : IDisposable
    {
        internal enum LoadState : byte
        {
            Pending,
            Ready,
            Failed
        }

        internal sealed class Entry
        {
            public AssetRef<AnimationClip> Reference;
            public IAssetHandle<AnimationClip> Handle;
            public int RefCount;
            public int Generation;
            public LoadState State;
            public bool BackendDisposed;
        }

        private readonly IAssetPackage _package;
        private readonly Dictionary<AssetRef<AnimationClip>, Entry> _entries =
            new Dictionary<AssetRef<AnimationClip>, Entry>();
        private int _localLeaseCount;
        private int _peakLocalLeaseCount;
        private int _peakDistinctClipCount;
        private int _generation;
        private long _retainRequestCount;
        private long _backendRequestCount;
        private long _reusedLeaseCount;
        private long _rejectedRequestCount;
        private long _releasedBackendCount;
        private long _releaseFailureCount;
        private bool _closing;
        private bool _disposed;

        public AnimationClipLeaseSet(
            IAssetPackage package,
            AnimationClipAssetScopeKind kind,
            string owner,
            string bucket,
            string tag)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
            Kind = kind;
            Owner = RequireContext(owner, nameof(owner));
            Bucket = RequireContext(bucket, nameof(bucket));
            Tag = RequireContext(tag, nameof(tag));
        }

        public AnimationClipAssetScopeKind Kind { get; }
        public string Owner { get; }
        public string Bucket { get; }
        public string Tag { get; }
        public bool IsClosing => _closing;
        public bool IsDisposed => _disposed;

        /// <summary>
        /// Adds one local retain. Repeated references share one backend request. This method is cold-path and
        /// must run on the Unity main thread along with the asset package it targets.
        /// </summary>
        public AnimationClipLeaseStatus TryRetain(
            in AssetRef<AnimationClip> reference,
            out AnimationClipLease lease)
        {
            lease = null;
            _retainRequestCount++;
            if (_closing || _disposed)
            {
                return AnimationClipLeaseStatus.ScopeUnavailable;
            }

            if (!reference.IsValid)
            {
                _rejectedRequestCount++;
                return AnimationClipLeaseStatus.InvalidReference;
            }

            if (_entries.TryGetValue(reference, out Entry entry))
            {
                entry.RefCount++;
                _localLeaseCount++;
                _reusedLeaseCount++;
                UpdatePeaks();
                ObserveCompletion(entry);
                lease = new AnimationClipLease(this, entry, entry.Generation);
                return AnimationClipLeaseStatus.Reused;
            }

            _backendRequestCount++;
            IAssetHandle<AnimationClip> handle;
            try
            {
                handle = _package.LoadAssetAsync<AnimationClip>(
                    reference.Location,
                    bucket: Bucket,
                    tag: Tag,
                    owner: Owner);
            }
            catch
            {
                _rejectedRequestCount++;
                throw;
            }

            if (handle == null)
            {
                _rejectedRequestCount++;
                return AnimationClipLeaseStatus.BackendRejected;
            }

            entry = new Entry
            {
                Reference = reference,
                Handle = handle,
                RefCount = 1,
                Generation = NextGeneration(),
                State = LoadState.Pending
            };
            _entries.Add(reference, entry);
            _localLeaseCount++;
            UpdatePeaks();
            ObserveCompletion(entry);
            lease = new AnimationClipLease(this, entry, entry.Generation);
            return AnimationClipLeaseStatus.Acquired;
        }

        /// <summary>Resolves only a currently owned, successfully completed clip.</summary>
        public bool TryGetClip(in AssetRef<AnimationClip> reference, out AnimationClip clip)
        {
            clip = null;
            if (_closing || _disposed || !reference.IsValid)
            {
                return false;
            }

            if (!_entries.TryGetValue(reference, out Entry entry))
            {
                return false;
            }

            ObserveCompletion(entry);
            if (entry.BackendDisposed || entry.State != LoadState.Ready || entry.Handle == null)
            {
                return false;
            }

            try
            {
                clip = entry.Handle.Asset;
            }
            catch
            {
                entry.State = LoadState.Failed;
                return false;
            }

            if (clip == null)
            {
                entry.State = LoadState.Failed;
                return false;
            }

            return true;
        }

        public AnimationClipAssetScopeSnapshot GetSnapshot()
        {
            int pending = 0;
            int ready = 0;
            int failed = 0;
            int activeDistinct = 0;
            foreach (KeyValuePair<AssetRef<AnimationClip>, Entry> pair in _entries)
            {
                Entry entry = pair.Value;
                if (entry.BackendDisposed)
                {
                    continue;
                }

                activeDistinct++;
                ObserveCompletion(entry);
                switch (entry.State)
                {
                    case LoadState.Ready:
                        ready++;
                        break;
                    case LoadState.Failed:
                        failed++;
                        break;
                    default:
                        pending++;
                        break;
                }
            }

            return new AnimationClipAssetScopeSnapshot(
                Kind,
                _localLeaseCount,
                activeDistinct,
                pending,
                ready,
                failed,
                _peakLocalLeaseCount,
                _peakDistinctClipCount,
                _retainRequestCount,
                _backendRequestCount,
                _reusedLeaseCount,
                _rejectedRequestCount,
                _releasedBackendCount,
                _releaseFailureCount,
                _closing,
                _disposed);
        }

        /// <summary>Closes the scope and releases every backend handle. Failed releases remain retryable.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _closing = true;
            ExceptionDispatchInfo firstFailure = null;
            foreach (KeyValuePair<AssetRef<AnimationClip>, Entry> pair in _entries)
            {
                Entry entry = pair.Value;
                if (entry.BackendDisposed)
                {
                    continue;
                }

                try
                {
                    DisposeBackend(entry);
                }
                catch (Exception exception)
                {
                    _releaseFailureCount++;
                    if (firstFailure == null)
                    {
                        firstFailure = ExceptionDispatchInfo.Capture(exception);
                    }
                }
            }

            if (firstFailure != null)
            {
                firstFailure.Throw();
                return;
            }

            _entries.Clear();
            _localLeaseCount = 0;
            _disposed = true;
        }

        internal bool IsLeaseActive(Entry entry, int generation)
        {
            if (_disposed || entry.BackendDisposed || entry.Generation != generation || entry.RefCount <= 0)
            {
                return false;
            }

            return _entries.TryGetValue(entry.Reference, out Entry current) && ReferenceEquals(current, entry);
        }

        internal bool TryGetClip(Entry entry, int generation, out AnimationClip clip)
        {
            if (!IsLeaseActive(entry, generation) || _closing)
            {
                clip = null;
                return false;
            }

            return TryGetClip(in entry.Reference, out clip);
        }

        internal bool ReleaseLease(Entry entry, int generation)
        {
            if (_disposed || entry.BackendDisposed || entry.Generation != generation || entry.RefCount <= 0)
            {
                return true;
            }

            if (!_entries.TryGetValue(entry.Reference, out Entry current) || !ReferenceEquals(current, entry))
            {
                return true;
            }

            if (entry.RefCount > 1)
            {
                entry.RefCount--;
                _localLeaseCount--;
                return true;
            }

            try
            {
                DisposeBackend(entry);
            }
            catch
            {
                _releaseFailureCount++;
                throw;
            }

            _entries.Remove(entry.Reference);
            return true;
        }

        private void ObserveCompletion(Entry entry)
        {
            if (entry.State != LoadState.Pending || entry.BackendDisposed || entry.Handle == null)
            {
                return;
            }

            try
            {
                UniTaskStatus status = entry.Handle.Task.Status;
                if (status == UniTaskStatus.Pending)
                {
                    return;
                }

                entry.State = status == UniTaskStatus.Succeeded
                    && string.IsNullOrEmpty(entry.Handle.Error)
                    && entry.Handle.Asset != null
                        ? LoadState.Ready
                        : LoadState.Failed;
            }
            catch
            {
                entry.State = LoadState.Failed;
            }
        }

        private void DisposeBackend(Entry entry)
        {
            IAssetHandle<AnimationClip> handle = entry.Handle;
            if (handle == null)
            {
                int unreleasedLeaseCount = entry.RefCount;
                entry.BackendDisposed = true;
                entry.RefCount = 0;
                _localLeaseCount -= unreleasedLeaseCount;
                return;
            }

            int leaseCount = entry.RefCount;
            handle.Dispose();
            entry.Handle = null;
            entry.BackendDisposed = true;
            entry.RefCount = 0;
            _localLeaseCount -= leaseCount;
            _releasedBackendCount++;
        }

        private int NextGeneration()
        {
            _generation++;
            if (_generation == 0)
            {
                _generation++;
            }

            return _generation;
        }

        private void UpdatePeaks()
        {
            if (_localLeaseCount > _peakLocalLeaseCount)
            {
                _peakLocalLeaseCount = _localLeaseCount;
            }

            int activeDistinct = _entries.Count;
            if (activeDistinct > _peakDistinctClipCount)
            {
                _peakDistinctClipCount = activeDistinct;
            }
        }

        private static string RequireContext(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Animation clip ownership metadata must be explicit and non-empty.",
                    parameterName);
            }

            return value;
        }
    }
}
