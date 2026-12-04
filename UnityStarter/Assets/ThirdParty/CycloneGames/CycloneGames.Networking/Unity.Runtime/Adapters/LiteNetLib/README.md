# CycloneGames.Networking.Adapter.LiteNetLib

English | [简体中文](README.SCH.md)

Transport and canonical message endpoint over [LiteNetLib](https://github.com/revenantx/litenetlib). The assembly carries a `defineConstraints` entry on `CYCLONE_NETWORKING_HAS_LITENETLIB`, derived by `versionDefines` from `com.revenantx.litenetlib`; a project without that package never resolves the reference.

## Channel binding

Each Cyclone channel owns a LiteNetLib channel. A retransmit on one ordered stream cannot stall another.

| Cyclone channel | LiteNetLib channel | Delivery |
| --- | --- | --- |
| `Reliable` | 0 | `ReliableOrdered` |
| `ReliableUnordered` | 1 | `ReliableUnordered` |
| `Unreliable` | 2 | `Unreliable` |
| `UnreliableSequenced` | 3 | `Sequenced` |

Four channels are reserved at manager construction. `GetMaxPacketSize` reports the pre-discovery MTU floor, so callers size a message to one packet instead of triggering transport fragmentation.

## Layering

| Type | Engine dependency | Role |
| --- | --- | --- |
| `LiteNetLibTransport` | none | Sockets, peers, channel routing. Implements `IPollableTransport`; the owner calls `PollEvents`. |
| `LiteNetLibNetEndpoint` | none | Envelope build, validation, replay guard, handler dispatch. |
| `LiteNetLibTransportPump` | `MonoBehaviour` | Reads inspector values, constructs the transport, calls `PollEvents` from `Update`. |

Only the pump references `UnityEngine`. A dedicated server skips it and runs the same transport and endpoint in a plain .NET process.

## Configuration

`LiteNetLibTransportOptions`

| Field | Default | Purpose |
| --- | --- | --- |
| `Port` | `9050` | Listen port on the server, connect port on the client |
| `RemoteHost` | `127.0.0.1` | Fallback target when `StartClient` receives no address |
| `ConnectionKey` | empty | Key compared by `AcceptIfKey`; empty accepts any peer that also sends none |
| `MaxConnections` | `64` | Peer cap enforced in `OnConnectionRequest` |
| `UpdateIntervalMs` | `15` | LiteNetLib logic tick interval |
| `DisconnectTimeoutMs` | `5000` | Peer eviction window |

`LiteNetLibEndpointOptions`

| Field | Default | Purpose |
| --- | --- | --- |
| `MaxPayloadSize` | `1200` | Upper bound before framing; further clamped by the transport channel ceiling |
| `EnableMessageValidation` | `true` | Runs `MessageValidator` on inbound frames |
| `RejectReplays` | `true` | Runs `NetworkReplayGuard` on inbound frames |
| `RateLimiter` | `null` | Optional `INetworkInboundRateLimiter`; the default `RateLimiter` consumes message and plaintext-byte tokens per connection |
| `MaxReplayConnections` | `256` | Replay windows retained across all connections |
| `MaxReplayStreamsPerConnection` | `64` | Message ids tracked per connection |
| `ReplayIdleTimeoutSeconds` | `30` | A window is pruned after this much inactivity |
| `Protector` | `null` | Optional `INetworkPayloadProtector` |
| `RequirePayloadProtection` | `false` | When true, construction requires a protector and inbound frames must carry the `Encrypted` flag |
| `Policies` | `null` | Per-message requirements; null leaves messages unconstrained |

## Composition

The pump reads inspector values, builds the transport, and calls `PollEvents` from `Update`. The start call determines the session role.

| Deployment | Start calls | Pump |
| --- | --- | --- |
| Client | `StartClient(address)` | yes |
| Dedicated server in Unity | `StartServer()` | yes |
| Player-hosted session | `StartServer()`, then `StartClient("127.0.0.1")` | yes |
| Headless .NET server | `StartServer()` | no |

### Client

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartClient("play.example.com");
```

### Player-hosted session

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);

pump.Transport.StartServer();
pump.Transport.StartClient("127.0.0.1");
```

`StartClient` starts a second manager and connects to loopback when a listener already exists. The host's own player is an ordinary connection: it appears in `OnClientConnected`, receives broadcasts, and reports latency like any peer.

Connection ids set bit 30 on the client side, because both managers allocate peer ids from independent counters.

### Dedicated server inside Unity

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartServer();
```

### Headless .NET server

```csharp
var options = new LiteNetLibTransportOptions { Port = 9050, MaxConnections = 64 };
var transport = new LiteNetLibTransport(options);
var endpoint = new LiteNetLibNetEndpoint(transport);

transport.StartServer();

while (running)
{
    transport.PollEvents();
    Thread.Sleep(options.UpdateIntervalMs);
}

endpoint.Dispose();
transport.Dispose();
```

### Initialization order

`AddComponent` runs `Awake` immediately, so `pump.Transport` is non-null by the next statement. With `Initialize On Awake` disabled, call `pump.Initialize()` first; handing a null transport to the endpoint constructor throws.

The pump never promotes itself to `DontDestroyOnLoad`. A session that must survive a scene change lifts its owner:

```csharp
DontDestroyOnLoad(sessionRoot);
```

The endpoint does not own the transport. Dispose the endpoint before the transport, or let the pump dispose both when its GameObject is destroyed.

The transport and endpoint are owned by their creating thread; cross-thread calls throw. The endpoint allocates fixed `MaxMTU` frame and plaintext working buffers at construction and writes frames in place. These buffers avoid an intermediate payload buffer on the adapter send path. Measure serializer, transport, runtime, and product callback allocations in the shipping Player.

### Typed send

`LiteNetLibNetEndpoint` implements the optional Core `INetworkSerializedMessageEndpoint` capability. The concrete type exposes byte-oriented sends; product code composes a serializer through the capability interface:

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

Without a protector, the serializer writes directly into the final frame body. With a protector, plaintext first enters the endpoint-owned working buffer before framing. A broadcast value is serialized once.

Inbound handlers can use `payload.Bytes` for custom binary wire formats. Typed canonical decoding uses `payload.DeserializeFrame<T>(serializer)`; the underlying memory stays private and cannot escape the callback.

## Inbound checks

Five layers run before a frame reaches a handler:

| Layer | Owner | Rejects |
| --- | --- | --- |
| Frame parse | `NetworkFrameCodec.TryReadPayload` | Bad checksum, truncated or oversized frame |
| Range check | `MessageValidator` | Message id above the ceiling, payload outside the size window |
| Policy | `MessageSecurityPolicyRegistry` | Message whose declared requirement is not met |
| Rate limit | `INetworkInboundRateLimiter` | Traffic above the per-connection message or byte budget |
| Replay guard | `NetworkReplayGuard` | A sequence already accepted on that connection and message id |

The replay guard keeps a sliding window per connection and per message id. Without it a captured frame replays cleanly, because its checksum is still valid. `RejectReplays` disables the layer for transports that already guarantee deduplication. Replay time uses a monotonic clock, so wall-clock adjustments cannot reopen a window.

The policy layer is active when `LiteNetLibEndpointOptions.Policies` is set. A message id can require an authenticated connection, an encrypted transport, or a signed payload; a requirement that cannot be satisfied rejects the frame instead of letting it through. `RequireSignature` is satisfied only when a protector is installed, and `RequireEncryptedTransport` only when the transport reports `IsEncrypted`.

Mark a connection authenticated with `LiteNetLibConnection.MarkAuthenticated(playerId)`, which binds the identity and the flag in one step.

Limits come from `LiteNetLibEndpointOptions`: `MaxPayloadSize`, `MaxReplayConnections`, `MaxReplayStreamsPerConnection`, `ReplayIdleTimeoutSeconds`.

## Runtime behaviour

`Start()` spawns a receive thread and a logic thread. Retransmission, heartbeat, and timeout checks run on the logic thread at `UpdateIntervalMs`, independent of the calling thread. `PollEvents` only moves queued events onto the caller's thread.

| Condition | Effect |
| --- | --- |
| `Time.timeScale = 0` | No effect. Neither thread reads Unity time. |
| Main thread stalls, or `PollEvents` is skipped | Connection survives. Events accumulate and are delivered on the next `PollEvents`; handlers run later. |
| Component disabled or GameObject inactive | `PollEvents` stops, so events stop reaching handlers. The connection stays alive. |
| Mobile background | The platform may suspend the process, halting both threads. A suspension longer than `DisconnectTimeout` drops the connection. |
| `Initialize()` never called | `Update` returns without polling. Check `IsInitialized`. |

`DisconnectTimeout` controls how long a silent peer is retained. Raise it when peers legitimately go quiet on a lossy link; lower it on a dedicated server.

A stalled main thread delays business logic, not the transport. Frames already handed to the transport keep transmitting and retransmitting on the logic thread.

## Payload protection

`LiteNetLibEndpointOptions.Protector` accepts an `INetworkPayloadProtector` and applies it around framing. The package ships the seam, not an implementation.

| Step | With protector | Without |
| --- | --- | --- |
| Send | `TryProtect` payload, frame the ciphertext, set `Encrypted` | frame the payload |
| Receive | read header, `TryUnprotect` body | use body as-is |
| Budget | `GetMaxPayloadSize` minus `Overhead` | unchanged |

The header stays in clear so a receiver can route before it holds a session key. Pass `messageId`, `channel`, and `sequence` to the protector as associated data when the implementation needs header integrity.

`RequirePayloadProtection = true` turns the protector from optional collaboration into a session contract. It proves that a protector is installed and that inbound frames carry the `Encrypted` flag; the algorithm's actual strength remains the protector implementation's responsibility.

Algorithm choice, key negotiation, and rotation are out of scope. An implementation needs authenticated encryption with a unique nonce per message; `sequence` is the natural nonce input. Deriving a key from public identifiers alone is encoding, not encryption.
