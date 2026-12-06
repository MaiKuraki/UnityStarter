# Transport 与 Serializer 集成

[English](TransportAndSerialization.md) | 简体中文 | [包入口](../README.SCH.md)

所有 adapter 都通过 `INetworkMessageEndpoint` 接收 canonical bytes，不选择 serializer，也不自动发现 message type。可选 adapter 通常声明 `autoReferenced: false`，并且只在 package-derived define constraint 成立时编译。

## Transport adapter

| Adapter | Runtime 边界 | 主要限制 |
| --- | --- | --- |
| Mirror | Unity client、server 或 host bridge | Mirror SDK 调用必须留在 Unity main thread。Payload ceiling 受配置上限、`NetworkMessages.MaxContentSize`、framing overhead 和 transport 可达性限制。 |
| Mirage | Unity client 与 server bridge | SDK 调用必须留在 Unity main thread。Host-local route 与 remote-client route 的发送权限不同。Socket factory 缺失时报告零 ceiling。 |
| Nakama | 客户端认证、socket、socket match、presence 与 matchmaking | 只支持 reliable match-state channel。Socket callback 与 continuation 必须留在 Unity main thread。Connect、send、close 与 operation state 都有界并带 generation check。 |
| LiteNetLib | Standalone 或 Unity transport 与 canonical endpoint | 四条 channel 直接映射 LiteNetLib delivery mode。接收与逻辑线程由 adapter 管理，`PollEvents` 将排队事件移到 owner thread。 |

不支持的 channel、capability、未注册的非 system message ID、非法 payload 或不可用 backend 都会显式失败。产品负责组合 adapter、backend SDK 生命周期、认证策略、recipient policy、重连 UX 和 shutdown 顺序。

## Serializer adapter

| Serializer | 激活条件 | 契约 |
| --- | --- | --- |
| `UnityJsonSerializerAdapter` | 包含在 Unity Runtime | 产生 managed string 与 UTF-8 工作，受 `JsonUtility` 限制，不是 zero-GC 热路径。 |
| `NewtonsoftJsonSerializerAdapter` | `com.unity.nuget.newtonsoft-json` | 产生 managed string 工作。默认关闭 type-name handling。Polymorphism 需要显式 allow-list binder。 |
| `MessagePackSerializerAdapter` | `com.messagepack-csharp.unity` `[4.0.0,5.0.0)` 与匹配 NuGet assembly | 直接写入 caller-owned payload storage。默认 AOT profile 要求 generated formatter，并执行 payload 与 depth limit。 |

## MessagePack profile

`MessagePackSerializerAdapter.CodecContract` 标识 MessagePack version、formatter chain、framing 和 compression 配置。`NetworkSessionProtocol` 将该 contract 与全部 active manifest 绑定。

默认 AOT profile 下，每个 DTO 都需要显式 key 和 generated formatter entry：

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

只有全部 peer 使用相同 framing 或 compression profile 时才能启用 custom `MessageProcessor`。Custom processor 或 formatter chain 必须使用独立的 `NetworkCodecContract`。未启用 processor 时，adapter 要求 formatter 消费完整 payload 并拒绝 trailing bytes；启用 processor 后，processor 负责 framing 与 trailing-data validation。

## LiteNetLib 发送路径

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

未挂载 protector 时，serializer 直接写入 frame body。挂载 protector 时，plaintext 先进入 endpoint working buffer。Frame buffer 不会逃出 handler callback。

## Stripping 与热更新

Networking MessagePack adapter 必须留在 AOT Player。热更新 assembly 可以包含 DTO、generated formatter、profile settings 或 protocol composition，但不能重复包含 adapter assembly。执行热更新 assembly 前，读取构建输出的 `AOT.bytes` metadata 列表，并通过 `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly` 加载所需 assembly。

Adapter 的 `[assembly: Preserve]` 只控制 managed-code stripping，不注册 formatter，也不发现类型。项目自有外部类型需要保留时，在宿主 `Assets` 下添加项目级 `link.xml`。
