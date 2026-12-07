# CycloneGames.Choreography.AssetManagement

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package connects Choreography resource loading to `CycloneGames.AssetManagement`.
`AssetManagementResourceProvider` implements both `IResourceProvider` and
`IUnityChoreographyResourceResolver`, so one provider can own preload leases and expose loaded
Unity objects to animation, audio or other presentation adapters.

It does not schedule playback or own Playable graphs.

## Installation

Install `com.cyclone-games.choreography.asset-management` in Unity `2022.3.0f1` or newer. The
current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.choreography.asset-management` |
| Runtime assembly | `CycloneGames.Choreography.AssetManagement` |
| Direct dependencies | `com.cyclone-games.choreography`, `com.cyclone-games.asset-management` |
| Runtime namespace | `CycloneGames.Choreography.AssetManagement` |

Install `com.cyclone-games.choreography.animation-runtime` when loaded animation clips are sampled
by AnimationRuntime.

## Quick Start

Create the resource provider with an explicit owner and bounded retained request count, then
register it with Choreography:

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.AssetManagement;

var resources = new AssetManagementResourceProvider(
    assetPackage,
    owner: "Choreography.World.12",
    maximumRetainedRequestCount: 4_096);

var registry = new ChoreographyProviderRegistry();
registry.RegisterResources(resources);
```

Choreography preload calls `Load` and retains the returned `IChoreographyResourceHandle`.
Presentation adapters call `TryGetAsset` only while that lease is active.

## Core Concepts

`ChoreographyResourceReference.Address` becomes the AssetManagement location.
`ChoreographyResourceReference.Tag` becomes the AssetManagement bucket. `Provider` and `Group`
remain Choreography routing metadata.

Repeated loads of the same reference share one backend handle and one retained entry. The backend
handle is disposed after the final lease for that reference is released.

The default constructor ceiling is `4_096`. The absolute limit is `65_536`. An explicit count must
be positive and no greater than the absolute limit.

## First Workflow

1. Create or receive an initialized `IAssetPackage`.
2. Construct `AssetManagementResourceProvider` with an owner identity.
3. Register it as the Choreography resource provider.
4. Let Choreography preload retain resource handles.
5. Expose resolved clips or other Unity assets through `TryGetAsset`.
6. Stop playback and clear the presentation backend.
7. Release Choreography resource handles.
8. Dispose the provider or call `ReleaseAll`.

See [Resource ownership](Documentation~/ResourceOwnership.md) for the lock-free lease model and
release ordering.

## Lifecycle and Threading

Loading, completion observation, resolution and release are main-thread-affine. `TryGetAsset`
does not start a load; it performs a dictionary lookup and checks backend completion and type.

The provider has no worker thread or background continuation owned by this package.

## Performance and Capacity

`Load` performs one dictionary lookup for an existing reference. New references allocate a retained
entry and backend load handle. `TryGetAsset` adds no string formatting or collection scan.

The retained-request ceiling prevents an unbounded bridge dictionary. It does not replace the
AssetManagement provider's own cache and memory budgets.

## Diagnostics and Limitations

`GetMemoryStats()` reports retained requests, active leases, pending loads, peaks, backend request
and reuse counts, failures, rejections and released requests.

A rejected ceiling request or null backend handle returns a terminal failed handle. Its `Release`
method is a safe no-op.

## Validation

| Assembly | Coverage |
| --- | --- |
| `CycloneGames.Choreography.AssetManagement.Tests.Editor` | Pending completion, shared leases, failed handles and capacity rejection |
| `CycloneGames.Choreography.Integration.Tests.PlayMode` | AnimationRuntime cache cleanup before backend release |

Run the package suite in EditMode and the integration suite in PlayMode.
