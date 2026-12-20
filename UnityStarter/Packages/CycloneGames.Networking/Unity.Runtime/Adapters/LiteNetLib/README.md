# CycloneGames.Networking.Adapter.LiteNetLib

English | [简体中文](README.SCH.md) | [Networking package](../../../README.md)

`LiteNetLibTransport` and `LiteNetLibNetEndpoint` provide a byte transport and canonical message endpoint over [LiteNetLib](https://github.com/revenantx/litenetlib).

## Features and boundaries

- Four Cyclone channels map to independent LiteNetLib channels and delivery modes.
- `LiteNetLibNetEndpoint` performs frame parsing, policy checks, rate limiting, replay protection, and handler dispatch.
- `LiteNetLibTransportPump` exposes the transport to Unity scenes and calls `PollEvents` from `Update`.
- The adapter does not choose a serializer, authenticate users, negotiate encryption keys, or own product business logic.

Only `LiteNetLibTransportPump` references `UnityEngine`. A headless server can use `LiteNetLibTransport` and `LiteNetLibNetEndpoint` from a plain .NET process.

## Installation

Install `com.revenantx.litenetlib` in the project. The adapter assembly uses the package-derived define `CYCLONE_NETWORKING_HAS_LITENETLIB` and `autoReferenced: false`.

Add an asmdef reference to `CycloneGames.Networking.Adapter.LiteNetLib` only in assemblies that use the adapter. The project must also resolve `CycloneGames.Networking.Core`, `CycloneGames.Networking.Unity.Runtime`, `CycloneGames.Logging.Core`, and the LiteNetLib assembly.

## Quick start

Runtime client:

```csharp
using CycloneGames.Networking.LiteNetLib;
using UnityEngine;

var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartClient("play.example.com");
```

Runtime player-hosted session:

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);

pump.Transport.StartServer();
pump.Transport.StartClient("127.0.0.1");
```

The host player is an ordinary loopback connection and receives the same connection, broadcast, and latency callbacks as other peers.

## Core concepts

| Cyclone channel | LiteNetLib channel | Delivery |
| --- | ---: | --- |
| `Reliable` | 0 | `ReliableOrdered` |
| `ReliableUnordered` | 1 | `ReliableUnordered` |
| `Unreliable` | 2 | `Unreliable` |
| `UnreliableSequenced` | 3 | `Sequenced` |

`LiteNetLibTransportOptions` defaults:

| Field | Default |
| --- | ---: |
| `Port` | `9050` |
| `RemoteHost` | `127.0.0.1` |
| `MaxConnections` | `64` |
| `UpdateIntervalMs` | `15` |
| `DisconnectTimeoutMs` | `5000` |

`LiteNetLibEndpointOptions` defaults `MaxPayloadSize` to `1200`, enables structural validation and replay protection, caps replay state at `256` connections and `64` message IDs per connection, and prunes idle replay state after `30` seconds.

## First workflow

The endpoint does not own the transport. Dispose the endpoint before the transport, or let the pump dispose both when its GameObject is destroyed:

```csharp
endpoint.Dispose();
transport.Dispose();
```

For typed sends, use Core's optional capability:

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

Register the protocol manifest in `NetworkMessageCatalog` before traffic. Validate the selected serializer and payload budget separately.

## Lifecycle and threading

`Start()` creates a receive thread and a logic thread for retransmission, heartbeat, and timeout work. `PollEvents` moves queued events onto the caller thread.

Transport and endpoint operations belong to their creating thread. Cross-thread calls throw. Unity handlers run during `PollEvents`; a stalled main thread delays handler delivery while LiteNetLib continues retransmission and timeout work.

`Time.timeScale` does not affect the transport threads. Mobile background suspension can stop both threads, and a suspension longer than `DisconnectTimeoutMs` can drop the connection. The pump does not add `DontDestroyOnLoad`; the session owner decides whether to lift the root object.

## Payload protection

Set `LiteNetLibEndpointOptions.Protector` to an `INetworkPayloadProtector`. The adapter protects and unprotects only the payload; the header stays clear for routing. `RequirePayloadProtection = true` requires a protector at construction and the `Encrypted` frame flag on inbound frames.

`ConnectionKey` is not encryption. An implementation must provide authenticated encryption with a unique nonce. Algorithm choice, key exchange, and rotation remain product responsibilities.

## Diagnostics and limits

Inbound validation order is frame parse, message range check, security policy, rate limit, then replay guard. Failed frames never reach a product handler.

The replay guard uses a monotonic clock. Disable `RejectReplays` only when the underlying transport already guarantees deduplication. Mark an authenticated peer with `LiteNetLibConnection.MarkAuthenticated(playerId)` so authentication and identity are committed together.

## Validation

Run the Networking EditMode and Performance suites with the exact LiteNetLib package installed. Verify client, Unity dedicated server, player-hosted loopback, and headless server startup paths. Build the target Player and test packet loss, reconnect, suspension, payload protection, handler exceptions, and shutdown ordering.

## Documentation

- [Networking package](../../../README.md)
- [Runtime contracts](../../../Documentation~/RuntimeContracts.md)
- [Transport and serializer integrations](../../../Documentation~/TransportAndSerialization.md)
