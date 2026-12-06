# CycloneGames.Networking

English | [简体中文](README.SCH.md)

CycloneGames.Networking provides transport-neutral contracts for message catalogs, fixed frames, bounded memory, replication, deterministic simulation, reconnection, security policy, and diagnostics. Unity bridges and optional SDK adapters live in separate assemblies.

## Features and boundaries

The package provides:

- Explicit message manifests with stable contract identities, schema hashes, channels, and payload budgets.
- A 21-byte little-endian frame format with structural validation and checksum verification.
- Bounded buffers, queues, replay windows, rate limits, reconnection reservations, and simulation histories.
- Replication, interest, prediction, lockstep, rollback, and session recovery primitives.
- Unity runtime bridges, Editor diagnostics, LAN host permission guidance, and optional transport and serializer adapters.

The product owns topology, authority, authentication, matchmaking, backend deployment, protocol rollout, and gameplay policy. The package does not provide an RPC framework, service locator, automatic state replication, TLS termination, or key management.

Runtime and Editor code are separated. Core is a plain C# assembly and does not reference Unity. Mirror, Mirage, Nakama, LiteNetLib, MessagePack, and Newtonsoft.Json adapters compile only when their packages and assembly references are present.

## Installation

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.networking` |
| Package version | `1.0.0` |
| Unity | `2022.3` or newer within the project's supported range |
| Project Unity version in this repository | `2022.3.62f3` |
| Required CycloneGames packages | `com.cyclone-games.hash` `1.0.0`, `com.cyclone-games.deterministic-math` `1.0.0`, `com.cyclone-games.logging` `1.0.0` |
| Required third-party package | `com.cysharp.unitask` `2.5.0` |

This repository keeps the package under `Assets/ThirdParty/CycloneGames/CycloneGames.Networking`. Add an explicit asmdef reference to:

- `CycloneGames.Networking.Core` for transport-neutral contracts.
- `CycloneGames.Networking.Unity.Runtime` for Unity-facing runtime helpers.
- `CycloneGames.Networking.Integrations.Logging` when `INetworkingDiagnostics` should write through `CycloneGames.Logging`.
- An adapter assembly listed in [Transport and serializer integrations](Documentation~/TransportAndSerialization.md) when that backend is used.

Optional assemblies have `autoReferenced: false` where declared. Referencing Core does not activate or install an adapter SDK.

## Quick start

The first step is to define a stable wire contract and register it before traffic begins. This example is a Runtime composition step:

```csharp
using System;
using CycloneGames.Networking;

const ushort MoveCommandId = NetworkConstants.UserMsgIdMin;
const string MoveCommandContract = "MyGame.MoveCommand";
const ulong MoveCommandSchema = 0x40F83747A60877A5UL;

var catalog = new NetworkMessageCatalog();
NetworkProtocolManifest manifest = new NetworkProtocolManifestBuilder(
        "MyGame",
        MoveCommandId,
        (ushort)(MoveCommandId + 31))
    .AddMessage(
        MoveCommandContract,
        MoveCommandId,
        MoveCommandSchema,
        NetworkChannel.UnreliableSequenced,
        maxPayloadSize: 96)
    .Build();

if (!catalog.TryRegisterProtocolManifest(manifest))
{
    throw new InvalidOperationException("The protocol manifest conflicts with the active catalog.");
}
```

Keep the contract string and schema hash in source-controlled protocol tests. A schema, encoding, unit, quantization, authority, or semantic change requires a new contract identity and a coordinated endpoint rollout.

After the catalog is registered, select an adapter that implements `INetworkMessageEndpoint`, encode domain messages with the owning codec, register handlers, and keep each `NetworkMessageHandlerLease` until teardown. The byte span passed to a handler is valid only during that callback.

## Core concepts

The global message ID space is:

| Range | IDs | Owner |
| --- | ---: | --- |
| System | `0-999` | Framework transport and control contracts |
| Module | `1000-29999` | CycloneGames and domain package manifests |
| User | `30000-65535` | Product-owned manifests |

`NetworkMessageDescriptor` contains stable wire facts only: message ID, contract ID, owner, schema hash, default channel, and maximum payload size. It does not store CLR type names. `NetworkMessageCatalog` accepts complete manifests, rejects range and descriptor conflicts before mutation, and exposes a deterministic `ProtocolFingerprint`.

`NetworkWireProtocol.HeaderLength` is 21 bytes. `NetworkFrameCodec` validates magic, header length, flags, channel, reserved bytes, sequence, payload length, and checksum before deserialization. The FNV-1a checksum detects accidental corruption and parser disagreement. It is not a MAC.

Every transport and endpoint has one composition-selected owner thread. Core transports may use any owner thread. Unity adapters use the Unity main thread because they hold Unity and SDK objects. Calls, callbacks, polling, and shutdown remain on that owner unless an API explicitly documents otherwise.

## First workflow

A typical Runtime session starts in this order:

1. Create a `NetworkMessageCatalog` and register every protocol manifest.
2. Create the selected adapter and endpoint in the application composition root.
3. Configure channel support, payload budgets, validation, replay policy, rate limits, and payload protection.
4. Register message handlers and retain their leases.
5. Run update and polling on the owner thread.
6. Unregister handlers, stop the transport, release buffers, and dispose the endpoint and adapter in reverse order.

For a complete adapter flow, use the [LiteNetLib guide](Unity.Runtime/Adapters/LiteNetLib/README.md) or read [Runtime contracts](Documentation~/RuntimeContracts.md).

## Lifecycle and threading

`NetworkBufferPoolInstance` owns pooled storage. Each `Get` returns one generation-checked lease that must be disposed exactly once. Copies share the same lease identity; disposing any copy invalidates the others. Do not read or write one lease concurrently.

`NetworkRuntimeContext` is created explicitly, receives services before `Build()`, and then freezes. Adapter instances own their runtime context, connection wrappers, callback bindings, bounded mutable state, and shutdown. There is no static adapter accessor.

Replication and simulation histories are instance-owned. `LockstepManager<TInput>` and `DesyncDetector<THasher>` capture their constructing thread as owner. Editor and Development builds reject wrong-thread calls. Release hot paths do not add locks or queues.

## Diagnostics and limits

Core exposes `INetworkingDiagnostics` without referencing Unity or a concrete logging backend. `NetworkingLogWriterAdapter` maps the Core contract to a shared `ILogWriter`. Ordinary sink failures are contained and cannot alter simulation or registry state. `OutOfMemoryException` propagates to the host.

`NetworkCapabilityProbe` measures checksum, copy, and pool work over fixed workloads. Its score is diagnostic input for hardware classification, not proof of end-to-end network throughput. Profile the selected transport, serializer, backend, payload distribution, and target Player before assigning production budgets.

## Validation

Run the repository test wrapper from the repository root:

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.Networking.Tests.Editor' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/networking-editmode'
```

Optional serializer and provider tests run only when their package dependencies and define constraints are active. Player, IL2CPP, backend interoperability, packet loss, shutdown, and long-running soak tests remain part of release validation.

## Documentation

- [Runtime contracts](Documentation~/RuntimeContracts.md)
- [Transport and serializer integrations](Documentation~/TransportAndSerialization.md)
- [LiteNetLib adapter](Unity.Runtime/Adapters/LiteNetLib/README.md)
- [LAN host permissions](Unity.Runtime/Platform/Permissions/README.md)
