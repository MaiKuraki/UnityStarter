# CycloneGames.Networking.Adapter.LiteNetLib

[English](README.md) | 简体中文 | [Networking 包](../../../README.SCH.md)

`LiteNetLibTransport` 与 `LiteNetLibNetEndpoint` 基于 [LiteNetLib](https://github.com/revenantx/litenetlib) 提供 byte transport 和 canonical message endpoint。

## 功能与边界

- 四条 Cyclone channel 映射到独立的 LiteNetLib channel 与 delivery mode。
- `LiteNetLibNetEndpoint` 执行 frame parse、policy check、rate limit、replay protection 与 handler dispatch。
- `LiteNetLibTransportPump` 将 transport 暴露给 Unity scene，并在 `Update` 中调用 `PollEvents`。
- Adapter 不选择 serializer、不认证用户、不协商加密密钥，也不持有产品业务逻辑。

只有 `LiteNetLibTransportPump` 引用 `UnityEngine`。Headless server 可以在普通 .NET 进程中使用 `LiteNetLibTransport` 与 `LiteNetLibNetEndpoint`。

## 安装与依赖

项目中安装 `com.revenantx.litenetlib`。Adapter assembly 使用 package-derived define `CYCLONE_NETWORKING_HAS_LITENETLIB`，并声明 `autoReferenced: false`。

只在使用 adapter 的 assembly 中添加 `CycloneGames.Networking.Adapter.LiteNetLib` 引用。项目还必须解析 `CycloneGames.Networking.Core`、`CycloneGames.Networking.Unity.Runtime`、`CycloneGames.Logging.Core` 与 LiteNetLib assembly。

## 快速开始

Runtime client：

```csharp
using CycloneGames.Networking.LiteNetLib;
using UnityEngine;

var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartClient("play.example.com");
```

Runtime 玩家自建 host：

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);

pump.Transport.StartServer();
pump.Transport.StartClient("127.0.0.1");
```

主机玩家是普通 loopback connection，会收到与其他 peer 相同的连接、broadcast 和 latency callback。

## 核心概念

| Cyclone channel | LiteNetLib channel | Delivery |
| --- | ---: | --- |
| `Reliable` | 0 | `ReliableOrdered` |
| `ReliableUnordered` | 1 | `ReliableUnordered` |
| `Unreliable` | 2 | `Unreliable` |
| `UnreliableSequenced` | 3 | `Sequenced` |

`LiteNetLibTransportOptions` 默认值：

| 字段 | 默认值 |
| --- | ---: |
| `Port` | `9050` |
| `RemoteHost` | `127.0.0.1` |
| `MaxConnections` | `64` |
| `UpdateIntervalMs` | `15` |
| `DisconnectTimeoutMs` | `5000` |

`LiteNetLibEndpointOptions.MaxPayloadSize` 默认 `1200`，默认开启结构校验和 replay protection，replay state 上限为 `256` 个连接、每连接 `64` 个 message ID，idle state 在 `30` 秒后清理。

## 第一个工作流

Endpoint 不持有 transport。先释放 endpoint，再释放 transport；也可以销毁 pump 所在 GameObject，让 pump 一并处理：

```csharp
endpoint.Dispose();
transport.Dispose();
```

Typed send 使用 Core 的可选 capability：

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

流量开始前将 protocol manifest 注册到 `NetworkMessageCatalog`。所选 serializer 与 payload budget 必须单独验证。

## 生命周期与线程

`Start()` 创建 receive thread 和 logic thread，分别处理接收、重传、heartbeat 与 timeout。`PollEvents` 将排队事件移到调用线程。

Transport 与 endpoint 操作属于创建它们的线程，跨线程调用会抛异常。Unity handler 在 `PollEvents` 中执行；main thread 停摆只延后 handler，LiteNetLib 仍会执行重传和 timeout。

`Time.timeScale` 不影响 transport thread。移动端切后台可能同时暂停两个线程，暂停时间超过 `DisconnectTimeoutMs` 可能断线。Pump 不会自动加入 `DontDestroyOnLoad`，是否跨场景由 session owner 决定。

## Payload protection

将 `LiteNetLibEndpointOptions.Protector` 设为 `INetworkPayloadProtector`。Adapter 只保护 payload，header 保持明文以便路由。`RequirePayloadProtection = true` 要求构造时存在 protector，并要求入站帧带 `Encrypted` flag。

`ConnectionKey` 不提供加密。Protector 必须使用带认证的加密和唯一 nonce。算法、密钥交换与轮换由产品负责。

## 诊断与限制

入站顺序为 frame parse、message range check、security policy、rate limit、replay guard。失败帧不会进入产品 handler。

Replay guard 使用 monotonic clock。只有底层 transport 已保证去重时才关闭 `RejectReplays`。用 `LiteNetLibConnection.MarkAuthenticated(playerId)` 同时提交认证状态与身份。

## 验证

安装精确 LiteNetLib 版本后运行 Networking EditMode 与 Performance suite。验证 client、Unity dedicated server、player-hosted loopback 和 headless server 四种启动路径。构建目标 Player，并测试 packet loss、reconnect、suspend、payload protection、handler exception 和 shutdown 顺序。

## 文档

- [Networking 包](../../../README.SCH.md)
- [Runtime 契约](../../../Documentation~/RuntimeContracts.SCH.md)
- [Transport 与 serializer 集成](../../../Documentation~/TransportAndSerialization.SCH.md)
