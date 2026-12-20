# CycloneGames.AnimationRuntime.AssetManagement

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Package | `com.cyclone-games.animation-runtime-asset-management` |
| Unity | 2022.3 or newer |
| Runtime assembly | `CycloneGames.AnimationRuntime.Integrations.AssetManagement` |
| Dependencies | AnimationRuntime, AssetManagement, UniTask |

## Features and boundaries

This package connects `AnimationClipReference` locations to caller-owned clip leases from
`CycloneGames.AssetManagement`.

It provides:

- one shared backend handle per distinct `AssetRef<AnimationClip>`;
- local retain counts for multiple animation consumers;
- a synchronous `IAnimationClipResolver` over completed leases;
- scope snapshots for resident and failure diagnostics;
- explicit release ordering for native Playable caches and backend handles.

The application owns `IAssetPackage`. AnimationRuntime borrows the resolved `AnimationClip`. Neither package takes
ownership of the AssetManagement package itself.

## Installation and dependencies

Install `com.cyclone-games.animation-runtime-asset-management`. Package Manager resolves:

- `com.cyclone-games.animation-runtime`;
- `com.cyclone-games.asset-management`;
- `com.cysharp.unitask`.

When the packages are embedded under `Assets`, keep all dependencies under the same Unity project. The runtime
assembly uses explicit assembly references and sets `autoReferenced: false`.

## Quick start

Create one scope for the concrete owner lifetime, retain the clips it needs, then create a resolver:

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Integrations.AssetManagement;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

// Runtime composition. package and graph are owned by the host.
var scope = new AnimationClipAssetScope(
    package,
    AnimationClipAssetScopeKind.Actor,
    owner: "AnimationRuntime.Actor.42",
    bucket: "Animation.Actor.42",
    tag: "Animation.Locomotion");

var clipRef = new AssetRef<AnimationClip>("Characters/Hero/Run.anim");
AnimationClipLeaseStatus status =
    scope.TryRetain(in clipRef, out AnimationClipLease lease);

if (status == AnimationClipLeaseStatus.Acquired
    || status == AnimationClipLeaseStatus.Reused)
{
    var resolver = new AssetManagementAnimationClipResolver(scope);
    if (resolver.TryResolve(
        new AnimationClipReference(clipRef.Location),
        out AnimationClip clip))
    {
        graph.BeginPlayback(
            new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
    }
}
```

`owner`, `bucket` and `tag` are explicit scope metadata. Do not use them as shared singleton names.

## Core concepts

### Scope

`AnimationClipAssetScope` owns local leases and their underlying AssetManagement handles. Closing the scope is final:
new retains are rejected after closure starts.

The scope kind identifies the intended ownership level:

| Kind | Typical owner |
| --- | --- |
| `Profile` | Account or player profile |
| `WorldSession` | Scene, match or world session |
| `Actor` | Character or spawned actor |

### Lease

`AssetRef<AnimationClip>` equality uses `Location`. Repeated retains of one location share a backend handle and
increment the local retain count.

The Editor GUID is not a runtime lease key. Embedded animation clips bypass AssetManagement and remain caller-owned.

### Resolver

`AssetManagementAnimationClipResolver.TryResolve()` reads the current scope state. It is synchronous and never starts a
load. Missing, pending, faulted, canceled, null, released and disposed clips fail closed.

## First workflow

1. Acquire the animation clip lease before playback.
2. Resolve the clip into an `AnimationClipRequest`.
3. Start and update playback in `AnimationRuntimeGraph`.
4. Stop playback and call `ClearCachedPlayables()`.
5. Release the lease or close the scope.

The cache clear must happen before the lease release. `StopAll()` intentionally retains dormant native Playables, so
releasing the AssetManagement handle first can leave a Playable that still references the clip.

```csharp
graph.StopAll();
graph.ClearCachedPlayables();
scope.Dispose();
```

For a caller-owned graph, call `AnimationRuntimeTree.ClearCachedPlayables()` and dispose the tree before releasing
the lease.

## Progressive tutorial

### Add a second owner

Each owner can retain the same `AssetRef<AnimationClip>`. The scope keeps one backend handle and increments the local
retain count for the second lease.

### Inspect residency

`scope.GetSnapshot()` exposes local and distinct lease counts, pending and ready clip counts, peak residency,
backend request and reuse counts, rejected requests and release failures.

Use the snapshot to detect an owner that never releases a lease. Do not use it as a frame-by-frame profiling source.

### Handle closure failure

A failed backend `Dispose()` leaves the ownership edge intact. Retry the same lease release or scope closure after
the backend reports a usable state.

## Lifecycle and threading

- Acquire, resolve and release leases on the Unity main thread.
- Do not mutate one scope concurrently from jobs or worker threads.
- A lease belongs to the scope that issued it.
- Scope closure rejects new retains and releases all remaining local ownership when the backend allows it.
- Close or dispose the scope before destroying its owning game object or session.

The steady `Commit` path of AnimationRuntime does not query the lease map or call AssetManagement.

## Performance and capacity

Lease lookup, retain and release are cold-path operations. The lease dictionary exists only while references are
active. Native cache clearing is bounded by the fixed AnimationRuntime layer and playback topology.

This package has no frame-time benchmark. Measure the selected AssetManagement backend separately if its I/O or
resident-object cost is part of a performance budget.

## Diagnostics and limits

The scope snapshot reports:

- local and distinct lease counts;
- pending, ready and failed clip counts;
- local and distinct peaks;
- backend request and reuse counts;
- rejected requests and release failures.

Resolution fails closed for every state that cannot safely provide a live clip. Add backend-specific logging in the
AssetManagement implementation rather than inferring I/O failure from a resolver miss.

## Optional integrations

The package is independent of `CycloneGames.AnimationRuntime.Networking` and
`CycloneGames.AnimationRuntime.Timeline`. A networking presenter that resolves clips through this scope must still let
the host own the lease. Timeline users must clear the runtime tree cache before closing the scope.

## Validation

Run:

```text
CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests.Editor
CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests.PlayMode
```

Provider-specific Player tests should verify backend handle counts after playback stop, native cache clear and scope
closure.
