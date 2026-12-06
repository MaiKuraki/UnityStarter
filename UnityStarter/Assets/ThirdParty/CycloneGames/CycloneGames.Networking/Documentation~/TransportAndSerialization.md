# Transport and serializer integrations

English | [简体中文](TransportAndSerialization.SCH.md) | [Package entry](../README.md)

All adapters receive canonical bytes through `INetworkMessageEndpoint`. They do not select a serializer or discover message types. Optional adapters use `autoReferenced: false` unless their asmdef states otherwise and compile only when package-derived define constraints pass.

## Transport adapters

| Adapter | Runtime boundary | Important limits |
| --- | --- | --- |
| Mirror | Unity client, server, or host bridge | Mirror SDK calls stay on the Unity main thread. The payload ceiling is bounded by configured limits, `NetworkMessages.MaxContentSize`, framing overhead, and transport reachability. |
| Mirage | Unity client and server bridge | SDK calls stay on the Unity main thread. Host-local and remote-client routes have distinct send permissions. Missing socket factories report a zero ceiling. |
| Nakama | Client authentication, socket, socket match, presence, and matchmaking | Reliable match-state channel. Socket callbacks and continuations must remain on the Unity main thread. Connect, send, close, and operation state are bounded and generation-checked. |
| LiteNetLib | Standalone or Unity transport and canonical endpoint | Four channels map directly to LiteNetLib delivery modes. The receive and logic threads are internal; `PollEvents` moves queued events to the owner thread. |

An unsupported channel, capability, unknown non-system message ID, invalid payload, or unavailable backend fails explicitly. The product composes the adapter and owns backend SDK lifecycle, authentication policy, recipient policy, reconnect UX, and shutdown ordering.

## Serializer adapters

| Serializer | Activation | Contract |
| --- | --- | --- |
| `UnityJsonSerializerAdapter` | Included in Unity Runtime | Managed string and UTF-8 work. Limited by `JsonUtility`; not a zero-GC hot path. |
| `NewtonsoftJsonSerializerAdapter` | `com.unity.nuget.newtonsoft-json` | Managed string work. Type-name handling is disabled by default. Polymorphism requires an explicit allow-list binder. |
| `MessagePackSerializerAdapter` | `com.messagepack-csharp.unity` `[4.0.0,5.0.0)` and the matching NuGet assemblies | Direct writes into caller-owned payload storage. The default AOT profile requires generated formatters and enforces payload and depth limits. |

## MessagePack profile

`MessagePackSerializerAdapter.CodecContract` identifies the MessagePack version, formatter chain, framing, and compression configuration. `NetworkSessionProtocol` binds that contract to every active manifest.

Each DTO needs explicit keys and a generated formatter entry under the default AOT profile:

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

Enable a custom `MessageProcessor` only when every peer uses the same framing or compression profile. A custom processor or formatter chain requires a distinct `NetworkCodecContract`. Without a processor, the adapter requires complete payload consumption and rejects trailing bytes. With a processor enabled, the processor owns framing and trailing-data validation.

## LiteNetLib send path

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

Without a protector, the serializer writes directly into the frame body. With a protector, plaintext first enters the endpoint working buffer. The frame buffer never escapes the handler callback.

## Stripping and live update

Keep the Networking MessagePack adapter in the AOT Player. Hot-update assemblies may contain DTOs, generated formatters, profile settings, or protocol composition, but must not contain a second copy of the adapter assembly. Before executing a hot-update assembly, read the build output's `AOT.bytes` metadata list and load each required assembly through `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly`.

The adapter carries `[assembly: Preserve]`, which controls managed-code stripping only. It does not register formatters or discover types. For project-owned external types, add a project-level `link.xml` under the host `Assets` folder.
