# CycloneGames.Networking.Adapter.LiteNetLib

[English](README.md) | 简体中文

基于 [LiteNetLib](https://github.com/revenantx/litenetlib) 的 transport 与 canonical message endpoint。assembly 在 `CYCLONE_NETWORKING_HAS_LITENETLIB` 上设置 `defineConstraints`，该符号由 `versionDefines` 从 `com.revenantx.litenetlib` 推导；未安装该包的项目不会解析此引用。

## 通道绑定

每个 Cyclone channel 独占一条 LiteNetLib channel，一条有序流上的重传不会阻塞另一条。

| Cyclone channel | LiteNetLib channel | 投递语义 |
| --- | --- | --- |
| `Reliable` | 0 | `ReliableOrdered` |
| `ReliableUnordered` | 1 | `ReliableUnordered` |
| `Unreliable` | 2 | `Unreliable` |
| `UnreliableSequenced` | 3 | `Sequenced` |

NetManager 构造时预留四条 channel。`GetMaxPacketSize` 返回 MTU 探测前的下限，让调用方把消息控制在一个包内，避免触发传输层分片。

## 分层

| 类型 | 引擎依赖 | 职责 |
| --- | --- | --- |
| `LiteNetLibTransport` | 无 | socket、peer、channel 路由。实现 `IPollableTransport`，由所有者调用 `PollEvents`。 |
| `LiteNetLibNetEndpoint` | 无 | 信封构建、校验、重放保护、handler 分发。 |
| `LiteNetLibTransportPump` | `MonoBehaviour` | 读取 Inspector 配置、构造 transport、在 `Update` 里调用 `PollEvents`。 |

只有 pump 引用 `UnityEngine`。专用服务器跳过它，在纯 .NET 进程里运行同一套 transport 与 endpoint。

## 配置

`LiteNetLibTransportOptions`

| 字段 | 默认值 | 用途 |
| --- | --- | --- |
| `Port` | `9050` | 服务端监听端口，客户端连接端口 |
| `RemoteHost` | `127.0.0.1` | `StartClient` 未传地址时的回落目标 |
| `ConnectionKey` | 空 | `AcceptIfKey` 比较的密钥；为空时接受同样未发密钥的客户端 |
| `MaxConnections` | `64` | `OnConnectionRequest` 中执行的连接数上限 |
| `UpdateIntervalMs` | `15` | LiteNetLib 逻辑 tick 间隔 |
| `DisconnectTimeoutMs` | `5000` | 对端逐出窗口 |

`LiteNetLibEndpointOptions`

| 字段 | 默认值 | 用途 |
| --- | --- | --- |
| `MaxPayloadSize` | `1200` | 组帧前的上限，还会被 transport 的通道上限进一步收紧 |
| `EnableMessageValidation` | `true` | 入站帧走 `MessageValidator` |
| `RejectReplays` | `true` | 入站帧走 `NetworkReplayGuard` |
| `RateLimiter` | `null` | 可选 `INetworkInboundRateLimiter`；默认 `RateLimiter` 按 connection 与 plaintext bytes 消费 token，超限帧被丢弃 |
| `MaxReplayConnections` | `256` | 全部连接保留的重放窗口数 |
| `MaxReplayStreamsPerConnection` | `64` | 每条连接跟踪的 message id 数 |
| `ReplayIdleTimeoutSeconds` | `30` | 窗口空闲多久后被清理 |
| `Protector` | `null` | 可选的 `INetworkPayloadProtector` |
| `RequirePayloadProtection` | `false` | 为 `true` 时没有 protector 会拒绝构造 endpoint，并拒绝未标记 `Encrypted` 的入站帧 |
| `Policies` | `null` | 逐消息要求；为 null 时不做约束 |

## 装配

pump 读取 Inspector 配置、构造 transport，并在 `Update` 中调用 `PollEvents`。启动调用决定会话角色。

| 部署形态 | 启动调用 | 是否需要 pump |
| --- | --- | --- |
| 客户端 | `StartClient(address)` | 需要 |
| Unity 内的专用服务器 | `StartServer()` | 需要 |
| 玩家自建房 | `StartServer()`，再 `StartClient("127.0.0.1")` | 需要 |
| 无引擎 .NET 服务器 | `StartServer()` | 不需要 |

### 客户端

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartClient("play.example.com");
```

### 玩家自建房

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);

pump.Transport.StartServer();
pump.Transport.StartClient("127.0.0.1");
```

已有监听时，`StartClient` 会另起一个 manager 连接本机回环。主机玩家是一条普通连接：出现在 `OnClientConnected` 里、收到广播、正常上报延迟。

连接 id 在客户端侧置位第 30 位，因为两个 manager 各自从独立计数器分配 peer id。

### Unity 内的专用服务器

```csharp
var pump = gameObject.AddComponent<LiteNetLibTransportPump>();
var endpoint = new LiteNetLibNetEndpoint(pump.Transport);
pump.Transport.StartServer();
```

### 无引擎 .NET 服务器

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

### 初始化顺序

`AddComponent` 会立即执行 `Awake`，所以下一条语句里 `pump.Transport` 一定非 null。关闭 `Initialize On Awake` 后必须先调 `pump.Initialize()`，把 null 传给 endpoint 构造会抛异常。

pump 不会自我提升到 `DontDestroyOnLoad`。需要跨场景的会话由上层提升自己的根对象：

```csharp
DontDestroyOnLoad(sessionRoot);
```

endpoint 不持有 transport 的所有权。销毁时先 `Dispose` endpoint 再 `Dispose` transport，或者销毁 pump 所在的 GameObject，由 pump 一并处理。

transport 与 endpoint 都由创建线程持有，跨线程调用会抛异常。Endpoint 在构造时分配固定 `MaxMTU` 的 frame 和 plaintext 工作缓冲，并就地写帧。这些缓冲让 adapter send path 不需要中间 payload buffer。Serializer、transport、runtime 与产品 callback 的实际分配仍需在发布 Player 中测量。

### 强类型发送

`LiteNetLibNetEndpoint` 实现 Core 的可选 `INetworkSerializedMessageEndpoint` capability。具体类型只公开 byte-oriented endpoint；业务层通过 capability interface 组合 serializer：

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

未挂载 protector 时，serializer 直接写入 endpoint 的最终 frame body；挂载 protector 时，plaintext 先进入 endpoint 的工作缓冲，再由 protector 输出到 frame。一个广播值只序列化一次。

入站 handler 可以用 `payload.Bytes` 处理自定义 binary wire format。typed canonical decode 使用 `payload.DeserializeFrame<T>(serializer)`；底层 `ReadOnlyMemory` 保持在 payload 内部，不会逃出 callback。

## 入站校验

帧进入 handler 前经过五层：

| 层 | 归属 | 拦截 |
| --- | --- | --- |
| 帧解析 | `NetworkFrameCodec.TryReadPayload` | checksum 错误、截断或超长帧 |
| 范围检查 | `MessageValidator` | message id 超出上限、payload 超出大小窗口 |
| 策略 | `MessageSecurityPolicyRegistry` | 声明的要求未满足的消息 |
| 速率限制 | `INetworkInboundRateLimiter` | 超出每连接 message/byte budget 的入站流量 |
| 重放保护 | `NetworkReplayGuard` | 该连接该 message id 上已接受过的 sequence |

重放保护为每条连接、每条 message id 维护滑动窗口。缺少它时，抓包得到的帧可以原样重放，因为 checksum 依然有效。`RejectReplays` 可在底层已保证去重时关闭。窗口计时使用单调时钟，系统时间调整不会重新打开窗口。

策略层在设置了 `LiteNetLibEndpointOptions.Policies` 后生效。每条 message id 可以要求已认证连接、加密传输或签名载荷；无法满足的要求会直接拒绝该帧，而不是放行。`RequireSignature` 只在挂载了 protector 时视为满足，`RequireEncryptedTransport` 只在 transport 报告 `IsEncrypted` 时视为满足。

用 `LiteNetLibConnection.MarkAuthenticated(playerId)` 标记连接已认证，它把身份和标志位一次性绑定。

相关上限来自 `LiteNetLibEndpointOptions`：`MaxPayloadSize`、`MaxReplayConnections`、`MaxReplayStreamsPerConnection`、`ReplayIdleTimeoutSeconds`。

## 运行时行为

`Start()` 会启动一个接收线程和一个逻辑线程。重传、心跳、超时检查都在逻辑线程上按 `UpdateIntervalMs` 运行，与调用线程无关。`PollEvents` 只负责把排队的事件搬到调用线程。

| 情况 | 影响 |
| --- | --- |
| `Time.timeScale = 0` | 无影响。两个线程都不读取 Unity 时间。 |
| 主线程停摆，或跳过 `PollEvents` | 连接保持。事件积压，在下一次 `PollEvents` 时送达，handler 只是延后执行。 |
| 组件禁用或 GameObject 失活 | `PollEvents` 停止，事件无法到达 handler。连接本身仍然存活。 |
| 移动端切后台 | 平台可能挂起进程，两个线程都会停止。挂起时间超过 `DisconnectTimeout` 即断线。 |
| 未调用 `Initialize()` | `Update` 直接返回、不做轮询。启动会话前检查 `IsInitialized`。 |

`DisconnectTimeout` 控制的是「沉默对端保留多久」。链路质量差、对端可能长时间不发包时调高；专用服务器可以调低。

主线程停摆只会延后业务逻辑，不影响传输层。已经交给 transport 的帧会继续在逻辑线程上发送和重传。

## 载荷保护

`LiteNetLibEndpointOptions.Protector` 接受一个 `INetworkPayloadProtector`，在组帧前后调用。本包提供接口，不提供实现。

| 步骤 | 挂载 protector | 未挂载 |
| --- | --- | --- |
| 发送 | `TryProtect` 明文，对密文组帧，置 `Encrypted` | 直接组帧 |
| 接收 | 读头，`TryUnprotect` 还原 | 直接使用 |
| 预算 | `GetMaxPayloadSize` 减去 `Overhead` | 不变 |

帧头保持明文，接收端在没有会话密钥时也能路由。实现如果需要保护帧头完整性，把 `messageId`、`channel`、`sequence` 作为关联数据传入。

`RequirePayloadProtection = true` 会把 protector 从可选项提升为会话契约。它只证明已挂载 protector 并处理 `Encrypted` 标志，算法强度仍由 protector 实现决定。

算法选择、密钥协商与轮换不在范围内。实现需要使用带认证的加密，并保证每条消息的 nonce 唯一，`sequence` 是天然的 nonce 输入。只用公开标识派生密钥属于编码，不构成加密。
