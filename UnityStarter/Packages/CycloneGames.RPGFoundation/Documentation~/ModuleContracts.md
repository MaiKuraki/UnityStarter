# RPGFoundation module contracts

English | [简体中文](./ModuleContracts.SCH.md)

This reference covers package-wide assembly, ownership, threading, persistence, integration, and diagnostic contracts. Start with the root [README](../README.md) for installation and the first workflow.

## Assembly ownership

| Assembly family | Responsibility | Execution boundary |
| --- | --- | --- |
| `CycloneGames.RPGFoundation.Interaction.Core` | Interaction values, validation, rate limiting, replay window, and authority service | Engine-free C# |
| `CycloneGames.RPGFoundation.Interaction.Runtime` | Detector, interactables, scene composition, and main-thread adapters | Unity Runtime |
| `CycloneGames.RPGFoundation.Interaction.Editor` | Inspectors, validator window, scene tools, and undo-aware edits | Unity Editor |
| `CycloneGames.RPGFoundation.Movement.Core` | Movement values, snapshots, layers, configuration contracts, and deterministic step contracts | Engine-free C# |
| `CycloneGames.RPGFoundation.Movement.Runtime` | 2D/3D components, physics integration, animation presenters, and root motion capture | Unity Runtime |
| `CycloneGames.RPGFoundation.Movement.Editor` | Inspectors and configuration presets | Unity Editor |
| `CycloneGames.RPGFoundation.Projectile.Core` | Projectile world, definitions, state, collision contracts, events, and snapshots | Engine-free C# |
| `CycloneGames.RPGFoundation.Projectile.Runtime` | Unity physics adapters, system component, views, and Factory-backed pooling | Unity Runtime |
| `CycloneGames.RPGFoundation.Projectile.Editor` | Projectile definition and system authoring | Unity Editor |
| `CycloneGames.RPGFoundation.Trajectory.Core` | Queries, solver, path records, buffers, and collision contracts | Engine-free C# |
| `CycloneGames.RPGFoundation.Trajectory.Curves` | Curve sampling that writes caller-owned point arrays | Engine-free C# |
| `CycloneGames.RPGFoundation.Trajectory.Runtime` | 2D/3D Unity physics adapters | Unity Runtime |
| `CycloneGames.RPGFoundation.Trajectory.Editor` | Presets, Scene View probe, gizmos, and workbench | Unity Editor |

Integration and test assemblies use `autoReferenced: false`. Consumers must add explicit asmdef references to the assemblies they call.

## Ownership and lifecycle

- The scene or composition root owns Unity components, ScriptableObject configuration, and scene-authored references.
- A `MovementComponent` or `MovementComponent2D` is the only writer of its simulation state.
- Animation sinks receive immutable frames and action notifications; they do not write simulation state.
- `ProjectileWorld` owns its fixed arrays, handles, hit-event buffer, and snapshot storage.
- `TrajectoryTraceBuffer` is caller-owned. Reuse one buffer per worker, actor, or ability execution.
- `InteractionAuthorityService` is mutable and owner-thread-affine. Registered action arrays are observed by value objects and must not be mutated after publication.
- Disposal and reset are explicit composition-root responsibilities. A module must not dispose product-owned scene objects or transports.

## Threading

| Contract | Rule |
| --- | --- |
| Interaction authority | One owner thread; no internal locking |
| Detector and scene components | Unity main thread |
| Movement runtime | Unity main thread; deterministic step may be supplied by one simulation owner |
| Projectile Core | Caller-selected simulation thread; the world is single-writer |
| Projectile Unity adapters | Unity-supported physics context |
| Trajectory Core | Stateless solver; each thread owns its mutable buffer |
| Trajectory Unity adapters | Unity-supported physics context |

Do not call a module while its owner is destroying objects, mutating active state, or iterating the same buffers.

## Serialization and persistence

The package does not define runtime save files, Editor preferences, PlayerPrefs, EditorPrefs, registry values, or hidden caches. ScriptableObject configuration and serialized scene values belong to the consuming project.

Movement snapshots, projectile snapshots, trajectory queries, and deterministic payloads are transport-friendly values, not persistence schemas. Networking, replay, and save owners define envelope versions, bounds, integrity checks, and storage lifetime.

`TrajectoryGizmoSettings` is an Editor-only exception with an explicit JSON file under `ProjectSettings/`. It does not write EditorPrefs, PlayerPrefs, or SessionState.

## Optional integrations

DeterministicMath and GameplayFramework adapters use package-derived `versionDefines` and `defineConstraints`. Do not add these capability symbols to PlayerSettings.

| Symbol | Scope |
| --- | --- |
| `CYCLONE_RPGFOUNDATION_HAS_DETERMINISTIC_MATH` | Interaction, Movement, Projectile, and Trajectory deterministic adapters |
| `CYCLONE_RPGFOUNDATION_HAS_GAMEPLAY_FRAMEWORK` | Interaction GameplayFramework adapter |
| `CYCLONE_RPGFOUNDATION_HAS_GAMEPLAY_ABILITIES` | Movement GameplayAbilities adapter |
| `CYCLONE_RPGFOUNDATION_HAS_UNITY_AI_NAVIGATION` | Movement Unity AI Navigation adapter |
| `CYCLONE_RPGFOUNDATION_HAS_ASTAR_PATHFINDING` | Movement A* Pathfinding adapter |
| `CYCLONE_RPGFOUNDATION_HAS_AGENTS_NAVIGATION` | Movement Agents Navigation adapter |
| `CYCLONE_RPGFOUNDATION_HAS_AGENTS_NAVIGATION_CROWDS` | Optional Agents Navigation crowd capability |

Network integration lives in separate packages:

| Package | Scope |
| --- | --- |
| `CycloneGames.RPGFoundation.Interaction.Networking` | Interaction request, result, cancellation, and authority bridge |
| `CycloneGames.RPGFoundation.Movement.Networking` | Movement input, snapshot, correction, authority transfer, history, and reconciliation |
| `CycloneGames.RPGFoundation.Projectile.Networking` | Projectile spawn, snapshot, correction, hit, despawn, and full-state contracts |

## Diagnostics

Modules emit messages through stable `LogChannel` categories under `CycloneGames.RPGFoundation.*`. Diagnostics depend on `com.cyclone-games.logging`; modules do not initialize, replace, flush, or shut down the process writer.

Without an installed backend, `NullLogWriter` discards messages. Product composition can install `com.cyclone-games.logging.pipeline`, add `com.cyclone-games.logging.unity`, or provide another `ILogWriter`.

## Validation

Run the affected module tests after changing assemblies, moving files, changing integration references, or changing serialized contracts:

```text
CycloneGames.RPGFoundation.Interaction.Tests.Editor
CycloneGames.RPGFoundation.Movement.Tests.Editor
CycloneGames.RPGFoundation.Projectile.Tests.Editor
CycloneGames.RPGFoundation.Trajectory.Tests.Editor
```

Run the matching deterministic, GameplayFramework, and networking integration suites when those packages are active. Rebuild generated project files before running the CLI build commands referenced by the root README.
