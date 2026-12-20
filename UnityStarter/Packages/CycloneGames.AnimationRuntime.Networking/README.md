# CycloneGames.AnimationRuntime.Networking

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Package | `com.cyclone-games.animation-runtime-networking` |
| Unity | 2022.3 or newer |
| Core assembly | `CycloneGames.AnimationRuntime.Networking.Core` |
| Unity assembly | `CycloneGames.AnimationRuntime.Networking.Runtime` |
| Dependencies | AnimationRuntime, Networking, Hash |

## Features and boundaries

This package synchronizes stable animation intent and authoritative integer time. It provides:

- a content catalog keyed by stable animation definition IDs;
- a handshake and intent protocol with explicit wire values;
- role projection for authority, predicted owner, remote replica and dedicated server;
- an endpoint adapter over `INetworkMessageEndpoint`;
- a presenter that applies projected intent to an existing `AnimationRuntimeGraph`.

The package does not replicate poses, Playables, bone transforms, `AnimationPlaybackHandle`, graph slots or Unity object
identities. It does not load clips or own asset leases.

## Installation and dependencies

Install `com.cyclone-games.animation-runtime-networking`. Package Manager resolves:

- `com.cyclone-games.animation-runtime`;
- `com.cyclone-games.networking`;
- `com.cyclone-games.hash`.

The Core assembly has no Unity engine references. The Runtime and EditorRuntime assemblies contain the Unity catalog
asset and presenter integration.

Optional host adapters are separate packages:

- `com.cyclone-games.gameplay-framework-animation-runtime-networking`;
- `com.cyclone-games.gameplay-abilities-animation-runtime-networking`.

## Quick start

Build a local content catalog from stable authoring keys:

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Networking;
using UnityEngine;

// Editor or Runtime authoring. The created asset still needs normal asset persistence.
var asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
asset.Configure(new[]
{
    new AnimationNetworkClipAuthoringEntry
    {
        StableKey = "Character.Attack",
        Revision = "3",
        ClipReference = AnimationClipReference.FromLocation("Characters/Attack"),
        Layer = 1,
        Loop = AnimationLoopMode.Clamp,
        Speed = 1f,
        RootMotionPolicy = new AnimationRootMotionPolicy(
            AnimationRootMotionMode.Provide,
            RootMotionAxis.Horizontal,
            0.8f,
            0f)
    }
});

AnimationNetworkRuntimeContentCatalog catalog = asset.BuildCatalog();
```

Use the same stable keys and catalog content on both peers. The handshake rejects a catalog mismatch.

## Core concepts

### Content identity

`AnimationNetworkContentCatalogBuilder` derives a non-zero `AnimationDefinitionId` from a definition kind and ordinal
stable key. Revision and semantic changes update `ManifestHash`; they do not change the definition identity.

The catalog covers gameplay binding, layer, section, loop, Q16 speed and root-motion semantics. It is immutable after
construction and sorted by definition identity.

Unity clip references stay in `AnimationNetworkContentCatalogAsset`. They remain local to the process and never enter
the wire contract.

### Intent

`AnimationNetworkIntent` carries:

- stream epoch and intent generation;
- entity and stable definition identity;
- authoritative start tick and Q16 tick fraction;
- Q16 speed and Q8 weight;
- loop and section;
- source command correlation;
- operation and role flags.

The intent payload is 48 bytes. The codec uses explicit little-endian fields and rejects wrong lengths, unknown enum
values, non-zero reserved bytes and inconsistent operations.

### Role projection

| Role | Present | Root motion | Clip gameplay events |
| --- | --- | --- | --- |
| `Authority` | Yes | Yes | Yes |
| `OwnerPredicted` | Yes | Yes | No |
| `RemoteReplica` | Yes | No | No |
| `DedicatedServer` | No | No | No |

`AnimationNetworkRoleProjection` accepts each generation once. Duplicate delivery is idempotent. A conflicting payload
for the same generation, an older generation or a stale epoch fails closed.

## First workflow

1. Build and persist `AnimationNetworkContentCatalogAsset`.
2. Exchange the protocol, schema and catalog fingerprints during handshake.
3. Resolve the sent definition ID in the local catalog.
4. Resolve its `AnimationClipReference` through the host's asset layer.
5. Apply the projected intent with `AnimationRuntimeNetworkPresenter`.
6. Stop presentation before closing the graph or releasing clip leases.

The presenter resolves a local clip against one existing graph. It does not load the asset or retain the clip.

Remote presentation uses a suppressed root-motion policy and disables graph clip-event dispatch. Authority keeps both
when the role projection allows them.

## Progressive tutorial

### Add a second intent operation

Send an update for the same stream epoch and a newer generation. Role projection accepts the newer payload and rejects
the old one if it arrives later.

### Replace an epoch

When a new epoch begins, the presenter calls `StopAll()` before accepting presentation from the new epoch. This clears
old animation state without letting old intents mutate the new stream.

### Bind a transport

`AnimationNetworkEndpoint` validates role, direction, channel, authenticated peer and completed handshake before it
calls `IAnimationNetworkEndpointSink`. The endpoint is owner-thread-affine. Transport callbacks must reach it on that
thread; the package creates no worker, queue or transport lifetime.

## Lifecycle and threading

- Build the catalog during a cold authoring or scene-load path.
- Keep the catalog and protocol fingerprints available for handshake.
- Tick the endpoint and presenter on their owner thread.
- Teardown presenter state before disposing the AnimationRuntime graph.
- Release clip leases only after the runtime cache has been cleared.

The role projection and wire codec contain no Unity serialization contract.

## Performance and capacity

- Catalog construction is a cold path.
- Catalog lookup uses binary search over a contiguous identity-sorted array.
- Intent encode, decode and duplicate projection do not allocate after construction.
- The Evidence suite measures warm catalog lookup, 48-byte decode and duplicate projection with `ProfilerRecorder`.
- The protocol keeps explicit fixed-size values instead of Unity object references.

These checks cover allocation behavior, not transport latency. Measure the selected network stack separately.

## Diagnostics and limits

The endpoint rejects messages before the sink when role, direction, channel, authentication or handshake state is
invalid. Projection reports duplicate, conflict, stale epoch and unknown definition statuses.

The presenter reports whether an intent was applied. A host can combine that result with the catalog and graph state
without parsing log text.

Do not rename or renumber protocol fields or message values without a coordinated protocol change and both-side
migration.

## Optional integrations

The Networking package can feed GameplayFramework and GameplayAbilities presentation layers through their separate
optional packages. Those adapters decide how gameplay authority maps to entity identity. The base package only maps
stable animation definitions and projected roles.

## Validation

Run:

```text
CycloneGames.AnimationRuntime.Networking.Tests.Editor
CycloneGames.AnimationRuntime.Networking.Tests.EditorRuntime
CycloneGames.AnimationRuntime.Networking.Tests.Evidence
CycloneGames.AnimationRuntime.Networking.Tests.PlayMode
```

The PlayMode suite verifies epoch replacement and presentation teardown against a real `AnimationRuntimeGraph`.
