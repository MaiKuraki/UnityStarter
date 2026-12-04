# CycloneGames.Networking

English | [简体中文](README.SCH.md)

CycloneGames.Networking provides transport-neutral Core contracts for message protocols, transport integration, bounded memory ownership, replication planning, deterministic simulation, session recovery, security policy, and diagnostics. Pure C# contracts stay in Core; Unity behavior, Editor tooling, serializers, and third-party SDK bridges stay in separate assemblies. Topology, authority, authentication, key management, matchmaking, backend deployment, schema rollout, and content compatibility remain product-owned.

## Table of Contents

- [Overview](#overview)
- [Architecture](#architecture)
- [Quick Start](#quick-start)
- [Core Concepts](#core-concepts)
- [Performance Tiers and Session Scaling](#performance-tiers-and-session-scaling)
- [Usage Guide](#usage-guide)
- [Advanced Topics](#advanced-topics)
- [Common Scenarios](#common-scenarios)
- [Performance and Memory](#performance-and-memory)
- [Troubleshooting](#troubleshooting)
- [Validation](#validation)
- [Related Packages](#related-packages)
- [Memory Diagnostics and Bounded Maintenance](#memory-diagnostics-and-bounded-maintenance)

If you are new to this module, read Overview, Quick Start, then Steps 1 through 6 in order. Each step adds one concept and ends with a runnable code sample. If you already work with transport layers, start at Core Concepts, then Advanced Topics for the protocol, security and long-running contracts.

## Overview

The module separates transport-neutral Core contracts from Unity runtime bridges, SDK adapters, and serializer adapters. Protocol registration uses manifests with explicit ID ranges, contract identities, payload budgets, channels, and fingerprints. Bounded buffers, queues, rate-limit state, sequence windows, reconnection reservations, and simulation histories are owned explicitly by the product composition root or its subsystems. Replication, interest, prediction, lockstep, rollback, session, and host-handoff primitives are building blocks for explicit product composition.

RPC frameworks, generic Service Locators, and automatic state-variable replication stay outside the module. Request, response, command, and notification semantics are product-owned contract-identified messages. Composition is explicit and instance-owned.

### Key Features

- Transport, connection, runtime-context, serializer, and canonical message-endpoint contracts.
- Manifest-only protocol registration with explicit ID ranges, contract identities, payload budgets, channels, and fingerprints.
- Bounded buffers, queues, rate-limit state, sequence windows, reconnection reservations, and simulation histories.
- Replication, interest, prediction, lockstep, rollback, session, and host-handoff primitives.
- Unity runtime bridges, LAN-host permission guidance, Editor diagnostics, and optional backend/serializer integrations.

## Architecture

This asset-style package lives below `Assets/ThirdParty/CycloneGames`; its `package.json` does not install dependencies. `Packages/manifest.json`, `packages-lock.json`, asmdef references and conditions, platform settings, and Unity's actual compilation result determine activation.

| Assembly | Role | Activation requirement |
| --- | --- | --- |
| `CycloneGames.Networking.Core` | Pure C# contracts, implementations, and module-local diagnostics; `noEngineReferences: true`. | Auto-referenced; requires only `CycloneGames.DeterministicMath.Core` and `CycloneGames.Hash.Core`. |
| `CycloneGames.Networking.Integrations.Logging` | Optional bridge from `INetworkingDiagnostics` to the shared writer; `noEngineReferences: true`. | `autoReferenced: false`; requires Core and Logging. |
| `CycloneGames.Networking.Unity.Runtime` | Unity bridges, baseline JSON serializer, prediction, interest, compression, and diagnostics. | Auto-referenced; requires Core and Logging. |
| `CycloneGames.Networking.Platform.Permissions` | Unity-facing LAN-host permission contract and platform implementations. | Auto-referenced; requires UniTask and Logging. |
| `CycloneGames.Networking.Editor` | Bootstrap preset/diagnostics and LAN-host permission window. | Editor only; requires Core and Logging. |
| `CycloneGames.Networking.DOD.Runtime` | NativeContainer-backed interest managers; it does not schedule Jobs or use Burst. | Explicit asmdef reference; requires `Unity.Collections` and `Unity.Mathematics`. |
| `CycloneGames.Networking.Tests.Editor` | EditMode tests. | Test Runner only; explicit asmdef reference. |
| `CycloneGames.Networking.Serializer.NewtonsoftJson` | Newtonsoft JSON adapter. | Explicit asmdef reference; requires `com.unity.nuget.newtonsoft-json`. |
| `CycloneGames.Networking.Serializer.MessagePack` | Package-local MessagePack adapter with `MessagePackNetworkProfile`. | Explicit asmdef reference; requires `com.messagepack-csharp.unity` in `[4.0.0,5.0.0)` and the matching `MessagePack` NuGet package. |
| `CycloneGames.Networking.Adapter.Mirror` | Mirror transport bridge. | Explicit asmdef reference; requires `com.mirror-networking.mirror`. |
| `CycloneGames.Networking.Adapter.Mirage` | Mirage transport bridge. | Explicit asmdef reference; requires `com.miragenet.mirage`. |
| `CycloneGames.Networking.Adapter.Nakama` | Nakama client/backend bridge. | Explicit asmdef reference; requires `com.heroiclabs.nakama-unity` and UniTask. |

An optional assembly is eligible to compile when its target platform matches, every assembly reference resolves, its `versionDefines` capability symbols are generated, and its `defineConstraints` pass. `autoReferenced: false` does not disable assembly compilation; it means a consumer must add an explicit asmdef reference before using that assembly's API. Do not duplicate generated capability symbols in PlayerSettings.

Core, Unity Runtime, Permissions, Editor, Tests, DOD, NewtonsoftJson, and the domain Networking packages use direct assembly references. Mirror, Mirage, Nakama, and MessagePack adapters compile only when Unity Package Manager resolves their declared packages. The MessagePack adapter uses `[4.0.0,5.0.0)` and `CYCLONEGAMES_HAS_MESSAGEPACK`; the remaining optional adapter `versionDefines` expressions do not enforce a version range. The product must pin and verify each exact SDK version at integration time. A consumer that does not install an optional dependency does not reference or use its adapter assembly.

### Ownership

```mermaid
flowchart LR
    Product[Product composition root] --> Core[Networking.Core]
    Product --> Unity[Networking.Unity.Runtime]
    Product -. explicit opt-in .-> DOD[Networking.DOD.Runtime]
    Adapter[Transport/backend adapter] --> Core
    Adapter --> SDK[Optional SDK]
    Serializer[Serializer adapter] --> Core
    Serializer --> Library[Optional library]
    Family[Domain Networking package] --> Core
```

- Core stays free of Unity, backend SDKs, optional serializer libraries, and domain Networking packages.
- Adapters translate lifecycle, identity, channels, and byte delivery; product authority and gameplay policy stay with the product.
- Each adapter instance owns its runtime context, connection wrappers, callback bindings, bounded mutable state, and shutdown. Composition uses no static adapter accessor.
- `NetworkRuntimeContext` is created explicitly, accepts services before `Build()`, then freezes. It is an instance-scoped composition object.
- Domain packages own non-overlapping ranges inside the Module range. Game-specific contracts use a product-owned User-range manifest.

## Quick Start

1. Choose topology and backend from product requirements, then install and lock only the selected SDK.
2. Add explicit asmdef references to Core, Unity Runtime, and the selected optional assemblies.
3. Construct the selected adapter as the product's `INetworkMessageEndpoint` in the composition root.
4. Encode domain messages into canonical bytes with the owning protocol codec, register a non-generic `NetworkMessageHandler`, and retain its `NetworkMessageHandlerLease` until shutdown. The callback span is valid only while the handler is running.
5. Build every protocol manifest and register it through `INetworkMessageCatalog.TryRegisterProtocolManifest` before accepting traffic.
6. Configure message policies, optional rate limiting, sequence protection, signing, payload/wire-byte budgets, logging redaction, and shutdown ownership.
7. Run bootstrap diagnostics, focused tests, target Player builds, and backend interoperability tests for every shipping platform.

`INetworkMessageEndpoint` selects no serializer and discovers no message types. `GetMaxPayloadSize` combines the protocol descriptor, configured adapter budget, channel support, and backend packet limit. Duplicate handler registration fails immediately; the default handler registry is bounded to 1,024 live registrations; disposing a stale or copied lease cannot remove a newer registration.

### Unified logging

Networking Core owns `INetworkingDiagnostics`, `NetworkingDiagnosticLevel`, `NullNetworkingDiagnostics`, and the canonical `NetworkingDiagnosticCategories.Root`. It avoids references to `ILogWriter`, `LogChannel`, Unity, or a concrete backend. `RollbackNetcode` overloads without diagnostics use the no-op sink; the explicit diagnostics overload supports a pure host implementation.

`NetworkingDiagnosticLevel` has the same stable numeric profile as `LogSeverity`: `Trace = 0`, `Debug = 1`, `Info = 2`, `Warning = 3`, `Error = 4`, `Fatal = 5`, and `None = 6`. `NetworkingLogWriterAdapter` maps the six output levels exactly; `None` and unknown values are disabled and dropped. Core diagnostics are a best-effort side channel: ordinary exceptions from a custom sink or shared writer are contained and cannot change rollback admission or simulation control flow. `OutOfMemoryException` propagates to the host so its process-level resource-exhaustion policy can run. Sinks must remain non-blocking, bounded, and safe for the caller's simulation thread.

Core is an assembly boundary. The combined `com.cyclone-games.networking` package root also contains non-Core assemblies and declares `com.cyclone-games.logging` as a dependency.

`NetworkingLogWriterAdapter` in `CycloneGames.Networking.Integrations.Logging` optionally maps that Core-local contract to an explicit `ILogWriter` or the current `LogRuntime.Writer`. Non-Core logging-producing assemblies continue to centralize category ownership in internal facades such as `NetworkingUnityRuntimeLog`, `NetworkingEditorLog`, `NetworkingMirrorAdapterLog`, `NetworkingMirageAdapterLog`, and `NetworkingPermissionsLog`. Stable specialized categories remain unchanged.

Install and own the concrete backend only at the application composition root; Core diagnostics and the adapter leave its lifecycle to the host.

### Define a product protocol

`ContractId` is a stable, printable-ASCII wire identity. `SchemaHash` is the checked-in FNV-1a64 value of that exact string. Neither value may come from a CLR type name, reflection, `GetHashCode`, initialization order, or Unity object identity.

```csharp
using System;
using CycloneGames.Networking;

private const ushort MoveCommandId = NetworkConstants.UserMsgIdMin;
private const string MoveCommandContract = "MyGame.MoveCommand";
private const ulong MoveCommandSchema = 0x40F83747A60877A5UL;

var manifest = new NetworkProtocolManifestBuilder(
    "MyGame",
    MoveCommandId,
    (ushort)(MoveCommandId + 31))
{
    ProtocolId = "com.mycompany.mygame.networking"
}
.AddMessage(
    MoveCommandContract,
    MoveCommandId,
    MoveCommandSchema,
    NetworkChannel.UnreliableSequenced,
    maxPayloadSize: 96)
.Build();

if (!catalog.TryRegisterProtocolManifest(manifest))
    throw new InvalidOperationException("Protocol manifest conflicts with the active catalog.");
```

Freeze the canonical string and its literal hash in protocol tests. Any incompatible field, encoding, unit, quantization, authority, or semantic change requires a new contract identity and coordinated endpoint rollout.

## Core Concepts

### Manifest-only catalog

The global message space has three ranges:

| Range | IDs | Owner |
| --- | ---: | --- |
| System | `0-999` | Framework-level transport and control contracts. |
| Module | `1000-29999` | Explicit CycloneGames/domain package manifests. |
| User | `30000-65535` | Product-owned manifests. |

`NetworkMessageDescriptor` contains only stable wire facts: `MessageId`, `ContractId`, `Owner`, `SchemaHash`, `DefaultChannel`, and `MaxPayloadSize`. It does not store a runtime type name.

`NetworkMessageCatalog` accepts complete `NetworkProtocolManifest` instances only. Registration validates the manifest before mutation, rejects overlapping ranges or conflicting IDs, and commits the range and all descriptors under one lock. Registering the same protocol definition again is idempotent. `MessageCount`, `ManifestCount`, `TryGet`, `TryGetRegisteredRange`, and `ProtocolFingerprint` expose the resulting catalog state.

The manifest and catalog fingerprints are deterministic over the stable contract facts. Free-form metadata is reported separately; compatibility is decided by exact fingerprint equality. A fingerprint match proves schema agreement only; it does not authenticate a peer.

### Fixed frame

`NetworkFrameCodec` defines a 21-byte little-endian header followed by payload bytes. Parsing rejects invalid segments, wrong magic, unexpected header lengths, invalid flags/channels, non-zero reserved bytes, negative/truncated/trailing payloads, and checksum mismatch when requested.

The FNV-1a checksum detects accidental corruption and parser disagreement; it is not a MAC. Validate the frame and descriptor payload budget before deserialization. Serializer settings, compression rules, quantization ranges, and baselines are contract-pinned protocol state.

## Performance Tiers and Session Scaling

One runtime profile cannot fit every device and every session. A flagship PC hosting a 4-player co-op game, a mid-range phone joining a 128-player battle, and a dedicated server absorbing 1,024 connections need different budgets while speaking the same protocol at a cadence the whole session agrees on. The profile system composes two independent axes and an endpoint role into one `NetworkRuntimeProfile`.

```mermaid
flowchart LR
    subgraph Inputs
        HW[Hardware capability<br/>NetworkPerformanceTier]
        SC[Session size<br/>NetworkSessionScale]
        RO[Endpoint role<br/>NetworkEndpointRole]
    end
    subgraph Classification
        SYS[Static heuristics<br/>cores / memory / VRAM]
        PRB[NetworkCapabilityProbe<br/>measured hot-path score]
        SYS --> HW
        PRB --> HW
    end
    HW --> CMP[NetworkProfileComposer]
    SC --> CMP
    RO --> CMP
    CMP --> PROF[NetworkRuntimeProfile]
    PROF -->|server derives| TUN[NetworkSessionTuning<br/>rate ceiling]
    TUN -->|client clamps<br/>min local server| PROF2[Client profile]
```

The three questions the system answers separately:

| Axis | Question | Values |
| --- | --- | --- |
| `NetworkPerformanceTier` | How strong is this machine? | `Low`, `Medium`, `High`, `Server` |
| `NetworkSessionScale` | How large is this session? | `Coop` (8), `Room` (32), `Battle` (128), `Massive` (1024) |
| `NetworkEndpointRole` | What does this endpoint do? | `Client`, `ListenHost`, `DedicatedServer` |

### Step 1: Take a tier profile

```csharp
using CycloneGames.Networking;

NetworkRuntimeProfile profile = NetworkDeviceProfiles.ForTier(NetworkPerformanceTier.Medium);
```

Tier specs only tune capacity (pools, buffers, connection counts) and rates. Protocol values (MTU, payload limits, message format) are identical on every tier, so a Low-tier phone and a High-tier PC interoperate in the same session.

### Step 2: Classify the local device

```csharp
// Static heuristics: core count and memory. Works everywhere, no measurement.
NetworkPerformanceTier tier = NetworkDeviceProfiles.Classify(
    SystemInfo.processorCount, SystemInfo.systemMemorySize, isDedicatedServer: false);

// Richer input: unreported dimensions (0) never participate in the decision.
var hardware = new NetworkHardwareInfo(
    logicalProcessorCount: SystemInfo.processorCount,
    systemMemoryMB: SystemInfo.systemMemorySize,
    graphicsMemoryMB: SystemInfo.graphicsMemorySize);
NetworkPerformanceTier tier2 = NetworkDeviceProfiles.Classify(hardware);
```

Threshold tables are data, not code. `NetworkTierThresholds.CreateStandard()` fits devices with generous memory and cooling; `CreateConstrained()` fits memory/thermally constrained devices. The platform layer picks the table; core code encodes no device-category assumptions. Pass an explicit `NetworkTierThresholds` per call, or give each `NetworkTierRegistry` instance its own thresholds.

### Step 3: Compose tier with session scale and role

```csharp
// A low-end device joining a large battle as a pure client.
NetworkRuntimeProfile profile = NetworkProfileComposer.Compose(
    NetworkPerformanceTier.Low, NetworkSessionScale.Battle, NetworkEndpointRole.Client);
```

Composition rules, and the reasoning behind them:

- Capacities take `max(tier, scale)` per knob. A weak device in a large session still gets the buffers the session demands; a strong device in a small session keeps its budget.
- Rates come from the tier axis only. Freshness is a function of what the machine sustains, not of how many participants there are.
- Clients ignore connection counts. `MaxConnections` only applies to endpoints that accept connections. A pure client keeps the builder default because the value has no meaning for a single-connection endpoint.
- `Massive` scale rejects `ListenHost` at composition time. A player-hosted instance cannot absorb thousand-connection pressure; the failure is explicit, not a runtime collapse.
- Anything past `Massive` is an architecture problem, not a profile problem: world partitioning, interest management and sharding live above this system.

### Step 4: Measure instead of guessing

Core count is a poor proxy for networking throughput: heterogeneous big.LITTLE cores and 2x to 3x per-core spreads across architectures make static tables misjudge real devices. `NetworkCapabilityProbe` measures the actual hot path (checksum + copy + pool churn) in a bounded time budget:

```csharp
double scoreMBps = NetworkCapabilityProbe.MeasureThroughputMBps();
var hardware = new NetworkHardwareInfo(
    SystemInfo.processorCount, SystemInfo.systemMemorySize,
    SystemInfo.graphicsMemorySize, benchmarkScoreMBps: scoreMBps);
NetworkPerformanceTier tier = NetworkDeviceProfiles.Classify(hardware);
```

The probe runs multiple warmed rounds over MTU-sized and 64 KB payloads, scores each round by its worse payload class, and returns the median. A single GC pause, scheduler hiccup or VM time-slice gap affects one round, not the result. Cache the score per install instead of re-probing every launch.

Scores are comparable only within the same scripting backend. Calibrate the benchmark ceilings in `NetworkTierThresholds` on the target backend and device class, then cache the score per install.

- Do not classify from an Editor-measured score using player-calibrated thresholds. Use static heuristics in the Editor.
- The shipped ceilings (800/2500, 500/1500 MB/s) are starting points; recalibrate them per backend.
- Recalibrate threshold data when the scripting backend changes.

### Step 5: Let the server set the cadence

Rates are a session-level contract. If every endpoint derived cadence from its own tier, two peers could disagree on input/snapshot timing, which produces asymmetric simulation timing. The server derives a tuning from its own profile and hands it to clients during session setup (the wire transport belongs to the handshake/adapter layer):

```csharp
// Server side:
NetworkSessionTuning tuning = NetworkSessionTuning.FromProfile(serverProfile);
// ... send tuning to clients through the session handshake ...

// Client side:
NetworkRuntimeProfile tuned = tuning.ApplyTo(localProfile);
```

`ApplyTo` clamps with ceiling semantics: effective rates are `min(local, server)` per knob. A client on a weak uplink may run slower than the ceiling, but no endpoint may run faster, so session cadence stays single-sourced. Local capacity budgets (pools, buffers) are never overridden.

### Protocol invariants vs deployment defaults

`NetworkConstants` contains only protocol invariants and baseline values: message-id ranges, MTU limits, tick-rate bounds and baseline defaults. These are compile-time constants because changing them changes the wire contract. Deployment budgets (connection count, tick/send rate, MTU, buffer and pool sizes, timeouts) belong to an instance of `NetworkDeploymentDefaults` passed to `NetworkRuntimeProfileBuilder`. Each composition root can use different budgets without mutating a process-wide constant.

### Step 6: Customize without touching core code

Every table in the system is replaceable data. Games override at composition/bootstrap time, before any profile is consumed:

```csharp
// Retune one tier for this product:
NetworkTierRegistry tiers = NetworkTierRegistry.CreateStandard();
tiers.RegisterTierOverride(NetworkPerformanceTier.Low,
    new NetworkTierSpec("tier-low", "Studio Low", maxConnections: 8, sendRate: 10));

// Retune one session scale (this root owns its overrides):
var scales = new NetworkSessionScaleRegistry();
scales.RegisterScaleOverride(
    NetworkSessionScale.Coop, new NetworkScaleSpec(4, maxConnections: 4));

// Or bypass the tables entirely:
NetworkRuntimeProfile custom = NetworkDeviceProfiles.ForSpec(
    new NetworkTierSpec("tournament", "Tournament Rules", sendRate: 60));
```

### Fairness and consistency guarantees

When differently-profiled devices share a session, the design keeps three invariants:

1. Protocol is locked. MTU, payload limits and message formats are uniform across tiers; there is nothing to mismatch.
2. Cadence is single-sourced. Rates come from the server ceiling; no device runs faster than the session, and authority-sensitive decisions (damage validation, simulation) stay server-side.
3. Capacity is self-affecting only. A smaller local buffer can only degrade the experience of the device that owns it; deterministic overflow policies (`RejectNew` / `DropOldest`) drop that device's own queued data, never a peer's.

One convention the integration layer must uphold: interpolation delay is a session constant (e.g. 100 ms, agreed via session tuning), not derived from local buffer capacity. `SnapshotBufferSize` exists to absorb jitter, not to stretch delay; otherwise weaker devices would see the world later than strong ones.

## Usage Guide

### Runtime building blocks

- Replication planners, spatial indices, state caches, send budgets, and packet builders are primitives; the product remains the authority for relevance and overload policy.
- Unity interest managers offer grid, group, team-visibility, and composite choices. The DOD assembly offers two explicitly disposable NativeContainer-backed alternatives: `NativeGridInterestManager` and `NativeTeamVisibilityInterestManager`. It is a NativeContainer-backed collection, not an ECS; no Jobs or Burst.
- Prediction, interpolation, lag compensation, lockstep, rollback, reconnection, session directory, matchmaking coordination, and host handoff are independent capabilities.
- `QuantizedVector3`, `QuantizedQuaternion`, and `DeltaCompressor` use explicit little-endian encodings and fixed quantization configuration. Quantization and delta baselines belong to the protocol manifest and endpoint rollout.
- `ActorRouteTable` is an in-process helper, not a distributed router. Give it one owner and an external capacity policy.
- `LocalLoopTransport` supports deterministic in-process development; latency, loss, NAT, encryption, multi-client load, and release transport behavior are out of scope.

### Optional transport and backend adapters

| Adapter | Boundary | Contract limits |
| --- | --- | --- |
| Mirror | Client/server/host Unity bridge. | All Mirror SDK access, lifecycle work, sends, broadcasts, disconnects, and callbacks stay on the Unity main owner thread. There is no cross-thread send queue. The reported payload ceiling is the configured limit capped by `NetworkMessages.MaxContentSize` after the worst-case `ArraySegment<byte>` prefix and Cyclone header; a missing or unqueryable transport reports zero. |
| Mirage | Client/server Unity bridge. | All Mirage SDK access stays on the Unity main owner thread. Server sends, broadcasts, and disconnects accept authenticated remote-client routes only; host-local and client-to-authority routes have distinct internal roles. The reported payload ceiling is capped by assigned `SocketFactory` limits after Mirage message-ID, packed-length, and Cyclone-header overhead; missing factories report zero. |
| Nakama | Client-side auth, socket, realtime match, presence, and matchmaking bridge. | Reliable match-state channel only. Injected `ISocket` callbacks and task continuations must remain on the Unity main owner thread; violations fail immediately and are not queued. Every connect epoch uses a new socket: adapter-owned sockets rotate automatically, while an injected socket must be newly created, disconnected, unused, and owned by no other adapter. Pending sends, live connection routes, and socket-close operations are bounded. `SendToServer` requires an authoritative match; server-to-client and server-broadcast endpoint routes are unsupported; presence-origin state is dispatched as peer-to-peer. |

Mirror and Mirage allocate one managed connection wrapper for each live directional route and reuse it for packet dispatch, error reporting, statistics, and lifecycle callbacks. Disconnect, backend-object replacement, server/client stop, and adapter destruction invalidate the wrapper, remove it from the owner cache, and release its backend reference. Mirage host mode intentionally has separate authority and host-local wrappers because those routes have different send permissions. This removes per-packet struct-to-`INetConnection` boxing in adapter dispatch. Nakama likewise caches one bounded wrapper per authority or peer route; match replacement, presence leave, stop, and destruction remove the route before notification and clear adapter, presence, and target references. Invalidated wrappers keep only stable value diagnostics and reject routing or mutation. These are adapter-local allocation and lifetime properties, not an end-to-end zero-allocation claim because SDK serialization, transports, delegates, and product handlers may still allocate. Compile and test each adapter with the exact SDK version used by the product before relying on its runtime behavior.

Adapters use explicit instance references and receive canonical bytes through `INetworkMessageEndpoint`; they do not select a serializer. Unsupported channels, capabilities, unknown non-system message IDs, or operations fail explicitly. Product code must handle `NetworkSendStatus`/boolean failure and backend exceptions according to the called API.

`NakamaNetAdapter.TrySendMatchState` is a backend service primitive rather than an `INetworkMessageEndpoint` authority route. It follows Nakama target-presence semantics; the product owns authorization and recipient policy when using it directly. SDK references exposed by the Nakama integration remain subject to the same Unity main-owner-thread contract.

The adapter keeps its synchronous queue/control API and socket-event signatures, but delegates asynchronous SDK work to observed `UniTask` workers. `.Forget()` is the terminal exception observer for these detached workers; it does not own or add cancellation. Expected provider faults are routed through `OnError`; any exception that escapes that boundary is published through UniTask's unobserved-exception pipeline instead of escaping an `async void` callback. Every product observer (`OnConnectedToServer`, disconnect, route, presence, match-state, data, matchmaker, and error notifications) is isolated from the transport state machine. After any observer that can re-enter lifecycle code, the adapter revalidates socket epoch, match, and connection before continuing dispatch. Observer exceptions are published once through the same UniTask pipeline.

Connect work is bounded to one active provider operation plus one coalesced latest request. A duplicate `StartClient` during the same `StartingClient` generation is idempotent. A restart requested after `Stop`, client/socket replacement, or a re-entrant failure observer overwrites the sole latest slot and starts on the next Unity `Update` after the active worker reaches a terminal state; this one-frame handoff prevents synchronous provider failures from creating recursive retry loops. `Stop`, `Initialize`, and destruction invalidate queued work. There is no predecessor-task chain. If the active provider task never terminates, the latest request remains blocked and capacity stays constant rather than growing. The adapter does not reconnect the same socket. Adapter-owned sockets therefore receive a new `UnitySocket` dispatcher for each epoch, and the retired dispatcher is destroyed after its tracked close terminates. A process-wide weak registry claims every adapter-owned or injected socket before event binding, so an `ISocket` exposed by one adapter cannot be injected into another adapter and two adapters cannot bind the same fresh socket. Replacing or destroying an adapter releases an unused injected-socket claim; once a connection epoch begins, or when an adapter-owned socket is relinquished, that socket remains retired while referenced. Call `Initialize` with a new disconnected `ISocket` before restarting an injected socket. Replacing a socket also requests close of the previous connected or connecting instance before publishing the replacement. Mutating APIs reject use after destruction; `Stop` remains an idempotent teardown no-op after destruction.

Device authentication has a separate adapter-wide single-flight gate, including across injected-client replacement. Stop or timeout cancels only the current connection's wait. `ClearSession` and `Initialize` advance a session/authentication epoch; an older provider result remains observed until terminal but is discarded and cannot restore the cleared or replaced session. `ClearSession` also invalidates an active, coalesced, or next-frame scheduled connect request, so logout cannot trigger an automatic reauthentication during the handoff window. A later explicit authentication waits for the old real request to terminate before creating another. The adapter keeps the provider task observed until it reaches a terminal state and fails on the configured wait timeout. Request cancellation belongs to the SDK adapter.

Leave-match, matchmaker-add, matchmaker-remove, and matched-join SDK operations each have a single-flight gate. Stop invalidates their state generation and unbinds socket events, but those Nakama SDK methods do not accept the adapter cancellation token: each gate remains held until the underlying SDK task actually reaches a terminal state. Socket delegates capture their bound socket identity and event generation, and physical socket replacement prevents a retired Unity event queue from targeting the new epoch. Sends are admitted only while that binding is active; stale send faults are suppressed, pooled payload memory is returned only after the provider task is terminal, and successful byte/packet counters remain adapter-lifetime statistics. A provider task that never completes therefore fails closed by blocking another operation of that kind instead of allowing unbounded task growth; the composition/lifecycle policy replaces that adapter instance.

Socket close operations are deduplicated by socket object identity rather than by one adapter-wide task. The in-flight slot is published before calling the SDK, so synchronous completion, failure, or event re-entry cannot start a duplicate close. During `Initialize` replacement, capacity is reserved first, old socket events are unbound and the replacement state is committed, and only then is the old provider close started; an inline `Closed` callback therefore cannot re-enter a half-published replacement transaction. Up to four ordinary distinct closes may be pending concurrently; one additional slot is reserved for adapter destruction so teardown cannot be starved by reconnect churn. A fifth ordinary close reports `TransportError.Congestion` at most once until capacity recovers, and socket replacement fails before publishing partial state when it cannot reserve a close slot. Completed slots are reclaimed on the next close or connect request. Adapter-owned Unity dispatchers are destroyed only after their tracked provider close reaches a terminal state. Connecting a socket waits only for that same socket's tracked close, not an unrelated socket shutdown. A late close fault from a retired socket does not dispatch `OnError` against the replacement socket's lifecycle.

Nakama can return an authoritative `MatchId`, a relayed-match `Token`, or both. The adapter rejects a result only when both join credentials are empty and clears the ticket so matchmaking can be retried. A token-only result is still passed to `ISocket.JoinMatchAsync(IMatchmakerMatched)`; the pre-join `OnMatched` callback receives an invalid `NetworkMatchId` because the backend-neutral contract has no token field, while the joined match ID becomes available through adapter match state after the SDK join succeeds. A failed join clears the ticket before reporting the error, so a subsequent matchmaker request is not locked out.

Before shipping, verify the installed SDK version, native/browser transport, callback threads, suspend/resume, shutdown, reconnect, encryption, packet limits, stripping/code generation, and backend outage behavior. Adapter capability flags are declarations, not platform evidence.

### Serializer selection

| Serializer | Assembly and activation | Performance and safety |
| --- | --- | --- |
| `UnityJsonSerializerAdapter` | Included in Unity Runtime as an explicit codec building block. | Managed string/UTF-8 work; not a zero-GC hot-path format; limited by `JsonUtility`. |
| `NewtonsoftJsonSerializerAdapter` | Explicit opt-in assembly; requires `com.unity.nuget.newtonsoft-json`. | Managed string work; default type-name handling is disabled. Polymorphism requires an explicit allow-list binder. |
| `MessagePackSerializerAdapter` | Explicit opt-in assembly; defaults to an AOT-safe `MessagePackNetworkProfile` with Unity formatters. | Writes directly into caller-owned payload storage, retains a bounded thread-local scratch path for `INetWriter`, and enforces profile depth and payload limits. |

#### MessagePack adapter

`MessagePackNetworkProfile` belongs to the Networking package. Installing Networking does not require DataTable or Persistence MessagePack adapters.

The MessagePack and LiteNetLib adapters do not reference each other. Networking Core owns the composition interfaces: `INetSerializer`, `INetFrameSerializer`, `INetworkSerializedMessageEndpoint`, `INetCodecContractProvider`, `NetworkCodecContract`, and `NetworkSessionProtocol`.

##### Codec and session identity

`MessagePackSerializerAdapter.CodecContract` identifies the MessagePack version, formatter chain, framing, and compression configuration. `NetworkSessionProtocol` binds that contract to the complete module set:

```csharp
var serializer = new MessagePackSerializerAdapter();
var sessionProtocol = new NetworkSessionProtocol(
    serializer.CodecContract,
    manifestA,
    manifestB);
```

For the default AOT profile, each network DTO needs explicit keys and a generated formatter entry:

```csharp
using MessagePack;

[MessagePackObject]
public struct ExampleMessage
{
    [Key(0)] public int Sequence;
    [Key(1)] public int Value;
}

[MessagePackSerializable(typeof(ExampleMessage))]
public sealed partial class NetworkSerializationRoots
{
}
```

```mermaid
flowchart LR
    A["Module manifests"] --> S["NetworkSessionProtocol"]
    C["MessagePack codec contract"] --> S
    S --> F["Session fingerprint"]
    F --> H["Exact-match handshake"]
```

Manifest order does not affect the session fingerprint. The handshake compares schema and codec identity; it does not replace authentication or payload integrity.

##### Custom processor

Enable `MessagePackMessageProcessor` only when every peer uses the same framing or compression profile. A custom formatter factory or processor requires a distinct `NetworkCodecContract`:

```csharp
MessagePackSerializerOptions processed =
    MessagePackSerializerOptions.DefaultAot.WithFraming();
var codecContract = new NetworkCodecContract(
    "messagepack",
    1,
    NetworkCodecContract.ComputeImplementationFingerprint(
        "game-messagepack-framed-v1"));
var settings = new MessagePackNetworkProfileSettings(
    allowMessageProcessor: true);

MessagePackNetworkProfile profile = MessagePackNetworkProfile.CreateAot(
    codecContract,
    settings,
    processor: processed.MessageProcessor);
```

The processor is rejected unless `AllowMessageProcessor` is enabled. `CreateValidated` applies the same rule and rejects the built-in codec contract.

##### Send and receive

LiteNetLib sends typed values through the Core capability interface:

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

Without a protector, the serializer writes directly into the frame body. With a protector, plaintext first enters the endpoint working buffer. Inbound handlers can inspect the non-owning `Bytes` span for custom binary codecs. Typed canonical decoding uses:

```csharp
Message actual = payload.DeserializeFrame<Message>(serializer);
```

The frame buffer never escapes the callback. Without a `MessageProcessor`, the adapter requires complete payload consumption and rejects trailing bytes. When a processor is enabled, the processor owns the complete encoded message boundary and must perform its own framing and trailing-data validation.

`LiteNetLibTransportOptions.ConnectionKey` does not provide confidentiality. Configure an authenticated `INetworkPayloadProtector` and set `RequirePayloadProtection = true` when encryption and authenticity are required.

##### HybridCLR and stripping

Keep the Networking MessagePack serializer assembly in the AOT Player. Hot-update assemblies may contain message DTOs, custom factories, profile settings, and protocol composition, but must not include another copy of the adapter assembly. Before loading or executing a hot-update assembly, read the build output's `AOT.bytes` manifest and load each referenced metadata DLL through `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly` with the mode required by the target configuration.

The adapter assembly carries `[assembly: Preserve]` and is compiled only while `CYCLONEGAMES_HAS_MESSAGEPACK` is active. The attribute only controls managed-code stripping; it does not register formatters or perform runtime discovery. When the MessagePack package is absent, the adapter and its preservation attribute do not exist. For broader external-type preservation, add a project-level `link.xml` under the host project's `Assets` folder. Unity 2022.3 does not consume a `link.xml` shipped inside a UPM package.

Serializer selection belongs to product composition. There is no ambient registration or automatic selection from installed packages. `NetworkCodecContract` identifies codec configuration, and `NetworkProtocolManifest` identifies message schemas.

### Editor workflow

Create `Assets/Create/CycloneGames/Networking/Bootstrap Preset`. Its custom Inspector groups validation settings, uses `SerializedObject`/`SerializedProperty`, supports multi-object field editing, and limits action buttons when a safe multi-object result cannot be guaranteed.

- `Tools/CycloneGames/Networking/Bootstrap Diagnostics` inspects configured bootstrap rules in currently open scenes.
- `Tools/CycloneGames/Networking/Run Bootstrap Check` writes the current check result to Console.
- `Tools/CycloneGames/Networking/LAN Host Permission` shows host guidance, local IPv4 candidates, and Windows firewall status/actions.
- Optional adapter Inspectors appear only when their SDK integration assemblies are active.

Diagnostics run on request and rescan scenes only then. Unopened build scenes, Player execution, backend connectivity, and platform certification are outside their scope. Before relying on an authoring workflow, verify Undo/Redo, Prefab Overrides, multi-object editing, domain reload, layout, and asset safety in the current Unity version.

## Advanced Topics

### Security boundary

Treat every frame, payload, sequence, token, backend response, and address as untrusted.

- Parse fixed framing and validate exact lengths before allocation or deserialization.
- Register per-message payload and direction policy; require authentication/encryption/signatures where authority requires them.
- `NetworkSecurityPipelineOptions.RateLimiter` is nullable: a configured instance enables bounded wire-byte charging; `null` means no pipeline rate limiting. Each validation call supplies the actual charge explicitly.
- `NetworkSecurityPipelineOptions.ReplayGuard` is the direct bounded sequence-state owner. Remove peer state on disconnect and clear it on shutdown.
- `HmacSha256NetworkMessageSigner` authenticates exactly the stable 22-byte wire header plus payload. It requires at least 32 bytes of key material, serializes access to its HMAC instance, rents cleared contiguous scratch storage, and excludes transport-local connection/player identity.
- Derive independent session/peer keys, protect them outside this package, rotate them according to an explicit policy, and dispose signers. The frame checksum is never a signature substitute.
- The default message policy is permissive and the default signer is disabled. Shipping composition must replace defaults for sensitive messages.
- Redact keys, tokens, payloads, account identifiers, and remote error bodies from logs and diagnostics.
- Process result enums reserve value 0 for `Invalid` or `Unknown`; compatible, accepted, valid, launched, and authenticated outcomes are explicit nonzero values. Default-initialized result structs therefore fail closed.

Transport encryption, certificate validation, identity proof, key storage, and key exchange stay outside this package. Use a target-validated TLS/DTLS/WSS or platform/backend security boundary and test its real failure modes.

### Long-running contracts

- Replication ticks are 32-bit modular counters. `serverTick`, `LastSentTick` and ack ticks may be negative after the `int.MaxValue` wrap. Every elapsed-time comparison must use `NetworkTickMath`; a raw `int` subtraction is wrong once the counter wraps. The true gap between two comparisons of the same object must stay below 2^31 ticks (about 414 days at 60 tick/s). Simulation frame indices in `RollbackNetcode` are a different contract: they index a ring buffer and fail fast at `int.MaxValue`, requiring resynchronization.
- Periodic reclamation is an explicit host responsibility. Call `IPollableTransport.PollEvents()` (or `FragmentationTransport.PollEvents`) once per network tick to expire incomplete reassembly groups. At disconnect, object destruction and session teardown, call `RateLimiter.PruneExpired` / `RemoveConnection`, `NetworkReplicationStateCache.RemoveConnection` / `RemoveObject`, `NetworkSnapshotAckStore.Remove`, and the message/handler catalog `Clear`. Only `RateLimiter` (capacity-bound) and `PollEvents` reclaim automatically; the other long-lived containers do not.
- Sentinel: `NetworkReplicatedObject.NEVER_SENT` is `-1`. Writers of replication state must keep a stored tick away from that exact value (`NetworkTickMath.AvoidSentinel`), so a wrapped tick is never mistaken for "never sent".
- Optional unified orchestration. `NetworkMaintenanceCoordinator` (Core, instance-scoped, allocation-free) collapses the periodic entry points into `Poll(serverTick)` and the connection-scoped ones into `ReleaseConnection(connectionId)`. Scheduling uses `NetworkTickMath` and stays correct across a tick wrap. `Evaluate(...)` returns deterministic coverage issues plus an FNV-1a64 fingerprint (reusing `CycloneGames.Hash.Core`) for CI comparison. `NetworkMaintenanceRequirements` lists the ids that leak when omitted; the Editor bootstrap diagnostics surfaces missing scene targets. Register thin targets; adapters are product-owned because time semantics differ:

```csharp
sealed class PollTarget : INetworkPeriodicMaintenanceTarget
{
    private readonly FragmentationTransport _transport;
    public PollTarget(FragmentationTransport transport) { _transport = transport; }
    public string MaintenanceId => "transport.poll";
    public int MaintenanceIntervalTicks => 1;
    public void RunPeriodicMaintenance(int tick) { _transport.PollEvents(); }
}

sealed class StateCacheTarget : INetworkConnectionReleaseTarget
{
    private readonly NetworkReplicationStateCache _cache;
    public StateCacheTarget(NetworkReplicationStateCache cache) { _cache = cache; }
    public string MaintenanceId => "statecache.release";
    public void ReleaseConnection(int id) { _cache.RemoveConnection(id); }
}

var coordinator = new NetworkMaintenanceCoordinator();
coordinator.RegisterPeriodic(new PollTarget(transport));
coordinator.RegisterConnectionRelease(new StateCacheTarget(cache));
coordinator.Poll(serverTick);                  // once per network tick
coordinator.ReleaseConnection(connectionId);  // on disconnect
```

### Contract and release rules

- Protocol compatibility is governed by explicit manifests, contract identities, fingerprints, and protocol fingerprints rather than CLR type names.
- Ship all communicating endpoints with a mutually supported manifest window. Reject fingerprint mismatch; never suppress it to keep incompatible peers connected.
- Treat serializer settings, numeric units, quantization, compression, channel semantics, authority, and maximum payload as protocol facts.
- Keep Core genre-neutral. Genre-specific behavior belongs in optional domain packages and cannot reverse the dependency direction.
- Coordinate rollback across client, server, and services so they return to one compatible protocol set. Source rollback does not undo firewall rules or remote backend state.

## Common Scenarios

### Deterministic lockstep simulation

A lockstep simulation transmits fixed-point inputs, validates them against the protocol manifest, and applies them in the same tick order on every peer:

```csharp
public void SendMoveCommand(FPVector2 input, int tick)
{
    Span<byte> payload = stackalloc byte[MoveCommandPayload.Size];
    MoveCommandPayload.Write(input, tick, payload);
    endpoint.Send(MoveCommandId, payload, NetworkChannel.UnreliableSequenced);
}

public void ReceiveMoveCommand(ReadOnlySpan<byte> payload)
{
    MoveCommandPayload.Read(payload, out FPVector2 input, out int tick);
    simulation.EnqueueInput(tick, input);
}
```

#### Single-owner thread and desync validation contract

Every `INetTransport` instance has one composition-selected owner thread. Control, send,
broadcast, polling, event subscription, and synchronous callbacks remain on that thread;
the transport contract provides no lock or implicit cross-thread queue. Pure Core transports
may select any constructing/composition thread. Mirror, Mirage, Nakama, and other Unity
adapters use the Unity main thread because they own Unity and backend SDK objects.

`LockstepManager<TInput>` and `DesyncDetector<THasher>` capture their constructing thread as
owner. All state access and callbacks remain on it. Editor and Development builds fail fast
on a wrong-thread call; release hot paths add no synchronization or queueing. A transport
callback that receives lockstep input must therefore already run on the lockstep owner thread,
or the product must marshal explicitly at its bounded adapter boundary before calling Core.

Core lockstep and transport callbacks are synchronous and do not carry a cancellation token.
During shutdown or session teardown, the owner must stop the transport, detach callbacks, and
clear its bounded queues before releasing the Core objects. Unity adapters perform their
backend-callback cleanup through `OnDisable`/`OnDestroy`; they must not leave backend callbacks
registered across destruction or a domain reload.

`DesyncDetector<THasher>` stamps every hash-history slot with its exact frame. Use
`EvaluateRemoteHash` for an allocation-free `DesyncValidationResult`:

| Verdict | Meaning | `ValidateRemoteHash` compatibility result | Desync event |
| --- | --- | --- | --- |
| `HashMatch` | The exact retained frame hash matches. | `true` | No |
| `HashMismatch` | The exact retained frame hash differs. | `false` | `OnDesyncDetected` fires inline |
| `FrameUnavailable` | The frame is future or was never finalized locally. | `true` | No |
| `Expired` | The frame is outside the retained history window. | `true` | No |

Use `TryGetFrameHash` before sending a historical hash; it reports whether the exact frame
is still retained. `Reset` clears both hashes and frame stamps. Unavailable and expired verdicts are
protocol blind spots, not proof of synchronization; the product decides whether to retry,
request a snapshot, disconnect, or record diagnostics.

`OnDesyncDetected` fires only for confirmed `HashMismatch` results. Blind-spot conditions (unavailable or expired evidence) are surfaced through `OnValidationUnavailable` and
`EvaluateRemoteHash` instead. Frame ordering uses
modular `int` arithmetic and supports `int.MaxValue` to `int.MinValue` rollover; comparisons
separated by `2^31` or more ticks are intentionally unsupported because their ordering is
ambiguous.

### Host-handoff session recovery

A session recovery flow preserves connection state during a host migration:

```csharp
public async Task MigrateHostConnectionAsync(
    NetworkSessionSnapshot snapshot,
    INetworkMessageEndpoint newEndpoint,
    CancellationToken ct)
{
    sessionCoordinator.CaptureReconnectionState(snapshot);
    await sessionCoordinator.HandoffAsync(newEndpoint, snapshot.AuthorityToken, ct);
    replicationPlanner.ResumeFromCheckpoint(snapshot.ReplicationSequence);
}
```

### Rate-limited security pipeline

A security-sensitive endpoint applies rate limiting, replay protection, and message signing before processing:

```csharp
var pipeline = new NetworkSecurityPipeline(
    new NetworkSecurityPipelineOptions
    {
        RateLimiter = sessionRateLimiter,
        ReplayGuard = sessionReplayGuard,
        Signer = sessionSigner,
    });

if (!pipeline.ValidateIncoming(connectionId, messageId, frameHeader, payload, out var error))
{
    LogSecurityEvent(connectionId, error);
    return;
}
```

## Performance and Memory

| Facility | Owner and lifetime | Concurrency rule | Capacity and failure |
| --- | --- | --- | --- |
| `NetworkBufferPoolInstance` | Per-composition-root pool; each `Get` returns one lease disposed exactly once. | Pool bookkeeping is synchronized; buffer contents remain single-owner. | Retention is bounded and configurable. Stale/default/double return fails explicitly; clearing sensitive bytes costs CPU. |
| `NetworkBuffer` | Generation-checked `readonly struct` lease. Copies share the same token. | Never read/write one lease concurrently. | Disposing one copy invalidates all copies. Borrowed spans/segments expire with the lease. |
| `NetworkMessageCatalog` | Composition root registers cold-start manifests. | Catalog mutation/query is locked; do not register per tick. | Conflicts return `false` without partial publication. |
| `LocalLoopTransport` | One in-process development pair; caller stops/disposes it. | Single caller-selected owner thread; Core does not require Unity main-thread polling. | One peer, reliable channel, bounded queues and bounded dispatch; unavailable in release builds. |
| `RateLimiter` | One session/security owner; remove disconnected peers and prune idle state. | Concurrent connection table with per-bucket synchronization. | Bounded tracked connections and token budgets; invalid time or exhausted capacity fails closed. |
| `NetworkReplayGuard` | One session/security owner; clear on shutdown. | Concurrent connection table with locked per-message windows. | Bounded peers/streams and a 64-sequence window; duplicate, stale, invalid, or over-capacity input is rejected. |
| `NetworkProfiler` | Diagnostics owner; reset at session boundaries. | Counters/statistics are synchronized. | Tracked message IDs are capped; stable-copy queries are cold-path and allocate. |
| `NativeGridInterestManager` / `NativeTeamVisibilityInterestManager` | Explicit single owner; caller must `Dispose`. | Mutation and queries run on the caller-selected owner thread; these types do not schedule Jobs. | Persistent native storage grows when configured capacity is exceeded; benchmark real distributions and memory ceilings. |

`NetworkTickId` stores a signed `long`; negative values are invalid. `NetworkTickRate`, network time, server-time estimates, rate limiting, reconnection, and security validation use `double` seconds. Feed them one finite monotonic time source. This avoids short wrap horizons and reduces long-session precision loss, but it does not make simulation deterministic by itself.

Interface calls through `INetReader`/`INetWriter`, JSON conversion, collection growth, diagnostics snapshots, and backend SDK calls may allocate. Pre-size bounded storage and profile the exact serializer, payload, transport, platform, backend, and entity distribution used by the game.

### Persistence

- Core, Unity Runtime, pools, catalogs, profilers, and session/simulation helpers do not automatically write files or Unity preference stores.
- `NetworkBootstrapPreset` is a user-created `ScriptableObject` at an explicit project path. The project decides whether it is version-controlled.
- Runtime caches and queues are reconstructible in-memory state and must be cleared by their owner during session teardown or shutdown.
- An explicitly approved Windows LAN-host action can create or replace a Windows Defender Firewall rule outside the project. Remove that OS rule through Windows settings or administrator tooling to roll it back.
- Optional backend calls can create remote sessions, matches, tickets, accounts, or other service state. Retention, audit, deletion, and schema evolution remain backend/product responsibilities.

### Platform compatibility

| Target | Runtime boundary | Required release validation |
| --- | --- | --- |
| Windows | Core is OS-neutral; Unity and firewall helpers isolate platform behavior. | Standalone/IL2CPP builds, UAC/firewall flow, backend interoperability, load, malicious input, and soak. |
| Linux / Dedicated Server | Core supports non-Unity composition; adapters remain separately activated. | Headless Player/process lifecycle, container/socket behavior, backend SDK, load, and shutdown. |
| macOS | Core has no OS-specific dependency. | Editor/Player build, signing, firewall/network behavior, backend, and soak. |
| iOS | Core is portable; LAN permission layer reports required configuration. | Xcode/IL2CPP, entitlement/privacy prompts, backgrounding, memory pressure, backend, and reconnect. |
| Android | Core is portable; permission helper is guidance only. | Gradle/IL2CPP, Wi-Fi/mobile transitions, backgrounding, memory pressure, backend, and reconnect. |
| WebGL | LAN hosting is unsupported; a browser-compatible adapter is required. | WebGL build, browser websocket behavior, single-thread fallback, memory growth, reconnect, and backend. |
| Future consoles | Core avoids OS-specific contracts; vendor boundaries require adapters. | Vendor toolchain, SDK/network policy, suspend/resume, memory, certification, and platform-specific security. |

Platform support depends on the selected transport, backend, serializer, build backend, and target Player. Validate Player and IL2CPP behavior, long-running stability, allocation, determinism, security, and hardware-tier budgets on every shipping configuration.

## Troubleshooting

| Symptom | Likely cause | Resolution |
| --- | --- | --- |
| Protocol manifest registration fails | Overlapping ID range or conflicting descriptor | Verify range boundaries and contract identities; each ID and contract pair must be unique across manifests |
| Handler registration fails on duplicate | Same message ID registered twice | Unregister the previous handler and lease before registering a new handler for the same ID |
| `NetworkBuffer` span is invalid after disposal | Lease was disposed before the span was consumed | Copy required bytes before disposing or passing ownership of the lease |
| Frame parsing rejects a valid-looking payload | Incorrect magic, reserved byte, or checksum | Validate the codec configuration matches on both endpoints; check for byte-order or alignment issues |
| Backend connection drops during host migration | Reconnection state not captured before migration | Capture all pending sends, sequence windows, and replication state before starting the handoff |
| Signing verification fails after key rotation | Signer not re-keyed for the new session | Derive new session keys, create a fresh signer instance, and validate the key exchange completed on both ends |
| Rate limiter blocks legitimate traffic | Token budget exhausted or peer not properly registered | Check per-connection token replenishment rate and connection registration order; remove stale peers |
| `LocalLoopTransport` unavailable in release build | By design | Use the local loop only during development; test against real transport adapters before shipping |
| IL2CPP build fails with adapter assembly | Missing SDK package or version mismatch | Install the exact supported SDK version; verify `versionDefines` and `defineConstraints` pass |
| Editor diagnostic shows false positive | Diagnostic runs on incomplete bootstrap configuration | Ensure all required bootstrap presets are assigned and scenes are loaded before running diagnostics |

## Validation

Run the following checks for every shipping configuration:

1. Force Unity script refresh/reimport and confirm every active assembly compiles.
2. Run `CycloneGames.Networking.Tests.Editor` and the activated serializer test assemblies.
3. Run every repository domain Networking package test suite whose manifest or adapter references Core.
4. Compile optional Mirror, Mirage, Nakama, and MessagePack assemblies only with the exact supported dependency installed; test both present and absent dependency states. For Nakama, run `CycloneGames.Networking.Adapter.Nakama.Tests.Editor`, verify each SDK fault reports through `OnError` once, subscriber exceptions reach the configured UniTask unobserved-exception pipeline, stale completions cannot mutate state after shutdown/generation changes, two adapters cannot claim the same socket, a socket cannot be reused across epochs, an inline close callback cannot re-enter a half-published replacement, `ClearSession` cancels queued handoff work, and every send terminal path returns its pooled buffer and decrements the pending-send count.
5. Run target Player/IL2CPP builds, stripping checks, backend interoperability, suspend/resume, shutdown, packet-loss/fuzz tests, and long-duration load for every shipping configuration.
6. Profile allocation, throughput, latency, scale, memory ceilings, and NativeContainer performance with representative workloads.
7. Manually verify Inspector Undo/Redo, Prefab Overrides, multi-object editing, domain reload, and asset safety.

## Related Packages

- `CycloneGames.GameplayAbilities`: owns gameplay state, an explicit authority/replica role, and the authoritative `TryExecuteAuthorityAbility` boundary, with no transport bridge of its own.
- `CycloneGames.GameplayAbilities.Networking`: fixed-wire protocol, codec, structural validator, and result mapper for non-predicted authority-owned `AuthorityOnly` activation. It is a protocol integration rather than a transport endpoint; the product endpoint supplies authentication, ownership, replay/rate policy, bounded pending state, authority-ID mapping, and owner-thread marshaling.
- `CycloneGames.GameplayFramework.Networking`
- `CycloneGames.BehaviorTree.Networking`
- `CycloneGames.AIPerception.Networking`
- `CycloneGames.RPGFoundation.Interaction.Networking`
- `CycloneGames.RPGFoundation.Movement.Networking`
- `CycloneGames.RPGFoundation.Projectile.Networking`

## Memory Diagnostics and Bounded Maintenance

`NetworkBufferPoolInstance.GetMemorySnapshot()` exposes fixed pool counts, capacities, admissions, and reuse counters; `TrimIdleStep(targetIdleCount, maxWork)` releases only idle buffers and performs bounded work. `RateLimiter.GetMemorySnapshot()` exposes current/capacity counts plus expiry and rejection statistics without enumerating client keys.

Networking owners expose local snapshots and bounded idle-buffer or expired-rate-entry maintenance. Component-local maintenance is explicit and never acts as a universal package responder. Replication and acknowledgement retention remain owned by protocol-specific integrations, which must supply a confirmed watermark before expiry; generic diagnostics must not infer those values.
