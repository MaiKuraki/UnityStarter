# Runtime contracts

English | [简体中文](RuntimeContracts.SCH.md) | [Package entry](../README.md)

This reference covers the rules that must remain stable across Runtime, Editor, adapters, tests, and protocol rollout.

## Protocol identity

A `NetworkProtocolManifest` owns a message range and contains complete `NetworkMessageDescriptor` values. Registration validates the full candidate before mutating the catalog. Conflicting ranges or descriptors return `false` without partial publication. Registering the same definition again is idempotent.

The manifest fingerprint is deterministic over message ID, contract ID, owner, schema hash, channel, payload budget, and protocol identity. Free-form metadata is reported separately and does not decide compatibility. Fingerprint equality proves schema agreement only; authentication remains a separate boundary.

## Frame and validation order

The stable frame begins with `CN`, a header length byte, flags, message ID, channel, a zero reserved byte, sequence number, payload length, and checksum. The header is 21 bytes and little-endian.

Validate in this order:

1. Parse the fixed header and reject invalid lengths, flags, channel, reserved byte, and checksum.
2. Check message ID and payload size against the catalog descriptor.
3. Apply per-message direction and security policy.
4. Apply rate limit and replay protection.
5. Deserialize only the validated payload.

`MessageSecurityPolicyRegistry` can require an authenticated connection, encrypted transport, or signed payload. A policy that cannot be satisfied rejects the frame. `RequireSignature` is satisfied only when a protector is installed, and `RequireEncryptedTransport` only when the transport reports `IsEncrypted`.

## Security boundary

`NetworkSecurityPipeline` composes rate limiting, replay protection, and signing. `HmacSha256NetworkMessageSigner` authenticates the stable wire header and payload, requires at least 32 bytes of key material, and excludes transport-local connection and player identity.

Derive session or peer keys outside the package, rotate them explicitly, and dispose signers. The frame checksum is not a replacement for a MAC. Store, exchange, and revoke keys through a target-validated security boundary. Redact keys, tokens, payloads, account identifiers, and remote error bodies from logs.

## Buffers, pools, and ownership

`NetworkBufferPoolInstance` owns retained storage. `NetworkBuffer` is a generation-checked lease whose copies share one identity. Dispose one copy to invalidate all copies. Return buffers exactly once on the owner's lifecycle path.

`NetworkBufferPoolInstance.GetMemorySnapshot()` reports pool counts, capacities, admissions, and reuse counters. `TrimIdleStep(targetIdleCount, maxWork)` releases idle buffers with bounded work. Clearing sensitive bytes is explicit and costs CPU.

`NetworkMessageCatalog` is cold-start state. Register manifests before traffic and clear them at session teardown. `RateLimiter` owns per-connection token state; remove disconnected peers and prune idle entries. `NetworkReplayGuard` owns bounded per-connection stream windows; clear it on shutdown.

## Runtime profiles

`NetworkRuntimeProfile` combines three independent axes:

| Axis | Values |
| --- | --- |
| `NetworkPerformanceTier` | `Low`, `Medium`, `High`, `Server` |
| `NetworkSessionScale` | `Coop` (8), `Room` (32), `Battle` (128), `Massive` (1024) |
| `NetworkEndpointRole` | `Client`, `ListenHost`, `DedicatedServer` |

Capacities use the larger of the tier and session requirements. Rates come from the tier axis. A server derives `NetworkSessionTuning` and clients apply it as a ceiling with `min(local, server)`. `Massive` with `ListenHost` is rejected because a player-hosted endpoint cannot safely absorb that connection scale.

`NetworkConstants` contains protocol invariants and baseline values. `NetworkDeploymentDefaults` carries per-composition budgets such as connection count, tick rate, send rate, MTU, buffers, and pools. Do not mutate process-wide constants to tune one game.

`NetworkCapabilityProbe.Measure(NetworkProbeParameters)` measures a fixed workload over MTU-sized and 64 KiB payload classes. The returned `NetworkCapabilityScore` carries the parameter identity that produced it. Scores are comparable only when that identity matches the threshold table and the scripting backend is the same. Cache the score per install and calibrate thresholds on target device classes.

## Deterministic simulation

`IDeterministicSimulation<TInput, TState>` is fixed-step. `TInput` and `TState` must be unmanaged. The simulation must be a pure function of state and input, and state equality is used for reconciliation. Encode any fixed delta inside `TInput`; do not pass variable frame time.

`LockstepManager<TInput>` and `DesyncDetector<THasher>` are single-owner objects. Their callbacks run synchronously on the owner thread. A wrong-thread call fails in Editor and Development builds.

`DesyncDetector.EvaluateRemoteHash` returns one of `HashMatch`, `HashMismatch`, `FrameUnavailable`, or `Expired`. Only a confirmed mismatch raises `OnDesyncDetected`. Unavailable and expired results are blind spots, not proof of synchronization.

## Long-running contracts

Replication ticks are 32-bit modular counters. Use `NetworkTickMath` for elapsed comparisons. `NetworkReplicatedObject.NEVER_SENT` is `-1`, so writers must call `NetworkTickMath.AvoidSentinel` before storing a wrapped tick.

Rollback frame indices are a separate contract. They index a ring buffer and fail fast at `int.MaxValue`; resynchronize before advancing again.

Periodic reclamation is explicit. Poll incomplete fragment groups once per network tick. On disconnect and shutdown, remove rate-limit, replication, acknowledgement, catalog, and handler state owned by that connection or session. `NetworkMaintenanceCoordinator` provides a bounded orchestration seam for periodic and connection-scoped cleanup.

## Persistence

Core, Unity Runtime, pools, catalogs, profilers, and simulation helpers do not automatically write files or Unity preference stores. Runtime caches are reconstructible state and must be cleared by their owner.

`NetworkBootstrapPreset` is a user-created `ScriptableObject` stored at a project-selected path. An approved Windows LAN host request can modify an operating-system firewall rule outside the project. Optional backend calls can create service-side sessions, matches, tickets, or accounts. Retention and deletion policy remain product and backend responsibilities.
