using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests
{
    public sealed class ControlledAssetPackage : IAssetPackage
    {
        private readonly Dictionary<string, ControlledAnimationHandle> _handles =
            new Dictionary<string, ControlledAnimationHandle>(StringComparer.Ordinal);

        public bool ReturnNullHandle;
        public int LoadCount;
        public string LastLocation;
        public string LastBucket;
        public string LastTag;
        public string LastOwner;

        public string Name => "AnimationRuntimeIntegrationTests";

        public ControlledAnimationHandle Add(
            string location,
            AnimationClip clip = null,
            bool complete = true)
        {
            var handle = new ControlledAnimationHandle();
            if (complete)
            {
                handle.Succeed(clip);
            }

            _handles.Add(location, handle);
            return handle;
        }

        public UniTask<bool> InitializeAsync(
            AssetPackageInitOptions options,
            CancellationToken cancellationToken = default)
        {
            return UniTask.FromResult(true);
        }

        public UniTask DestroyAsync()
        {
            return UniTask.CompletedTask;
        }

        public IAssetHandle<TAsset> LoadAssetAsync<TAsset>(
            string location,
            string bucket = null,
            string tag = null,
            string owner = null,
            CancellationToken cancellationToken = default)
            where TAsset : UnityEngine.Object
        {
            LoadCount++;
            LastLocation = location;
            LastBucket = bucket;
            LastTag = tag;
            LastOwner = owner;

            if (ReturnNullHandle)
            {
                return null;
            }

            if (typeof(TAsset) != typeof(AnimationClip))
            {
                throw new InvalidOperationException(
                    "ControlledAssetPackage only supports AnimationClip requests.");
            }

            if (!_handles.TryGetValue(location, out ControlledAnimationHandle handle))
            {
                throw new InvalidOperationException("No controlled handle was registered for " + location + ".");
            }

            return (IAssetHandle<TAsset>)(object)handle;
        }

        public IInstantiateHandle InstantiateAsync(
            IAssetHandle<GameObject> handle,
            Transform parent = null,
            bool worldPositionStays = false,
            bool setActive = true)
        {
            return null;
        }

        public bool IsAssetCached<TAsset>(string location) where TAsset : UnityEngine.Object
        {
            return false;
        }

        public void SetCacheIdleMemoryBudget(long maxIdleBytes)
        {
        }

        public int TrimIdleCache(AssetCacheRetentionPolicy policy)
        {
            return 0;
        }

        public void ClearBucket(string bucket)
        {
        }

        public void ClearBucketsByPrefix(string bucketPrefix)
        {
        }
    }

    public sealed class ControlledAnimationHandle : IAssetHandle<AnimationClip>
    {
        private readonly UniTaskCompletionSource _completion = new UniTaskCompletionSource();

        public AnimationClip AssetValue;
        public string ErrorValue;
        public int DisposeCount;
        public int DisposeFailuresRemaining;
        public bool Disposed;

        public AnimationClip Asset => Disposed ? null : AssetValue;
        public UnityEngine.Object AssetObject => Asset;
        public bool IsDone => _completion.Task.Status != UniTaskStatus.Pending;
        public float Progress => IsDone ? 1f : 0f;
        public string Error => ErrorValue;
        public UniTask Task => _completion.Task;

        public void Succeed(AnimationClip clip)
        {
            AssetValue = clip;
            ErrorValue = null;
            _completion.TrySetResult();
        }

        public void Fault(string error)
        {
            AssetValue = null;
            ErrorValue = error;
            _completion.TrySetException(new InvalidOperationException(error));
        }

        public void Cancel()
        {
            AssetValue = null;
            ErrorValue = null;
            _completion.TrySetCanceled();
        }

        public void WaitForAsyncComplete()
        {
        }

        public void Dispose()
        {
            DisposeCount++;
            if (Disposed)
            {
                return;
            }

            if (DisposeFailuresRemaining > 0)
            {
                DisposeFailuresRemaining--;
                throw new InvalidOperationException("Injected backend lease disposal failure.");
            }

            Disposed = true;
            AssetValue = null;
        }
    }
}
