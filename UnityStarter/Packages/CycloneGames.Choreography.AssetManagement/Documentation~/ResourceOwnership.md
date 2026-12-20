# Resource ownership

`AssetManagementResourceProvider` is a bridge between Choreography handles and one
`IAssetPackage`. It does not own the package and does not implement AssetManagement cache policy.

## Reference mapping

| Choreography field | AssetManagement use |
| --- | --- |
| `Address` | `LoadAssetAsync` location |
| `Tag` | bucket |
| Constructor `owner` | load owner |
| `Provider`, `Group` | Choreography routing metadata |

## Lease model

One successful distinct reference creates one `ResourceEntry` and one backend
`IAssetHandle<UnityEngine.Object>`. The entry implements `IChoreographyResourceHandle`.

Repeated loads of the same reference increment `RefCount` and return the same handle object.
Releasing one lease decrements the count. The backend handle is disposed when the count reaches
zero.

The provider is not thread-safe. All methods are intended for the Unity main thread.

## Pending and failed requests

`PendingRequestCount` remains raised until the backend handle completes or the final lease is
released. Completion observation is idempotent.

A request at the retained-entry ceiling or a null backend handle returns `FailedResourceHandle`.
That handle reports `IsDone`, `Succeeded == false`, carries an error string and releases no backend
resource.

## Shutdown

The only safe animation shutdown order is:

1. Stop Choreography instances.
2. Tick once so pending animation end commands commit.
3. Clear inactive AnimationRuntime native cache.
4. Release Choreography resource handles.
5. Dispose the runtime graph and scheduler.

`ReleaseAll` force-releases every retained entry and resets the active lease count. Use it only when
the host has already stopped every consumer.

## Capacity

The default retained ceiling is `4_096`. The absolute ceiling is `65_536`. Capacity counts
distinct retained references, not request count and not backend cache bytes.
