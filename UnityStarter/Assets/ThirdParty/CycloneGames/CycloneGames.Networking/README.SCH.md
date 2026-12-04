# CycloneGames.Networking

[English](README.md) | 简体中文

CycloneGames.Networking 提供 transport-neutral Core 契约，覆盖 message protocol、transport integration、有界内存所有权、replication planning、确定性模拟、session recovery、security policy 和 diagnostics。纯 C# 契约位于 Core；Unity 行为、Editor 工具、serializer 和第三方 SDK bridge 位于独立 assembly。Topology、authority、authentication、key management、matchmaking、backend deployment、schema rollout 和 content compatibility 由产品负责。

## 目录

- [概述](#概述)
- [架构](#架构)
- [快速上手](#快速上手)
- [核心概念](#核心概念)
- [性能分级与会话规模](#性能分级与会话规模)
- [使用指南](#使用指南)
- [进阶主题](#进阶主题)
- [常见场景](#常见场景)
- [性能与内存](#性能与内存)
- [故障排查](#故障排查)
- [验证](#验证)
- [相关包](#相关包)
- [内存诊断与有界维护](#内存诊断与有界维护)

初次接触本模块时，按概述、快速上手、性能分级与会话规模的第一步到第六步顺序阅读：每一步只引入一个概念，并以可运行的代码示例收尾。已熟悉 transport 层的开发者可从核心概念开始，再读进阶主题中的协议、安全与长期运行契约。

## 概述

本模块把 transport-neutral Core contract 与 Unity runtime bridge、SDK adapter、serializer adapter 分开。Protocol 注册仅通过 manifest 完成，并显式记录 ID range、contract identity、payload budget、channel 与 fingerprint。有界 buffer、queue、rate-limit state、sequence window、reconnection reservation 和 simulation history 由产品 composition root 或相应 subsystem 显式持有。Replication、interest、prediction、lockstep、rollback、session 和 host-handoff primitive 是供产品显式组合的基础能力。

RPC framework、通用 Service Locator 与自动 state-variable replication 不在本模块范围内。Request、response、command 和 notification 语义由产品自有的契约化 message 表达。Composition 必须显式且由 instance 持有。

### 主要特性

- Transport、connection、runtime-context、serializer 和 canonical message-endpoint 契约。
- 仅通过 manifest 的 protocol 注册，显式记录 ID range、contract identity、payload budget、channel 与 fingerprint。
- 有界 buffer、queue、rate-limit state、sequence window、reconnection reservation 和 simulation history。
- Replication、interest、prediction、lockstep、rollback、session 和 host-handoff primitive。
- Unity runtime bridge、LAN host permission 指引、Editor diagnostics 和可选 backend/serializer integration。

## 架构

本包位于 `Assets/ThirdParty/CycloneGames`，属于 asset-style package；其中的 `package.json` 不会安装依赖。`Packages/manifest.json`、`packages-lock.json`、asmdef reference/condition、platform setting 和 Unity 实际编译结果共同决定激活状态。

| Assembly | 职责 | 激活条件 |
| --- | --- | --- |
| `CycloneGames.Networking.Core` | 纯 C# 契约、实现与模块本地 diagnostics；`noEngineReferences: true`。 | 自动引用；只依赖 `CycloneGames.DeterministicMath.Core` 和 `CycloneGames.Hash.Core`。 |
| `CycloneGames.Networking.Integrations.Logging` | 从 `INetworkingDiagnostics` 到共享 writer 的可选 bridge；`noEngineReferences: true`。 | `autoReferenced: false`；依赖 Core 和 Logging。 |
| `CycloneGames.Networking.Unity.Runtime` | Unity bridge、基础 JSON serializer、prediction、interest、compression 和 diagnostics。 | 自动引用；依赖 Core 和 Logging。 |
| `CycloneGames.Networking.Platform.Permissions` | Unity-facing LAN host permission 契约和平台实现。 | 自动引用；依赖 UniTask 和 Logging。 |
| `CycloneGames.Networking.Editor` | Bootstrap preset/diagnostics 和 LAN host permission window。 | 仅 Editor；依赖 Core 和 Logging。 |
| `CycloneGames.Networking.DOD.Runtime` | 基于 NativeContainer 的 interest manager；不调度 Job，也不使用 Burst。 | 显式 asmdef reference；依赖 `Unity.Collections` 和 `Unity.Mathematics`。 |
| `CycloneGames.Networking.Tests.Editor` | EditMode 测试。 | 仅 Test Runner；显式 asmdef reference。 |
| `CycloneGames.Networking.Serializer.NewtonsoftJson` | Newtonsoft JSON adapter。 | 显式 asmdef reference；依赖 `com.unity.nuget.newtonsoft-json`。 |
| `CycloneGames.Networking.Serializer.MessagePack` | 使用包内 `MessagePackNetworkProfile` 的 MessagePack adapter。 | 显式 asmdef reference；依赖 `[4.0.0,5.0.0)` 范围内的 `com.messagepack-csharp.unity` 与匹配的 `MessagePack` NuGet package。 |
| `CycloneGames.Networking.Adapter.Mirror` | Mirror transport bridge。 | 显式 asmdef reference；依赖 `com.mirror-networking.mirror`。 |
| `CycloneGames.Networking.Adapter.Mirage` | Mirage transport bridge。 | 显式 asmdef reference；依赖 `com.miragenet.mirage`。 |
| `CycloneGames.Networking.Adapter.Nakama` | Nakama client/backend bridge。 | 显式 asmdef reference；依赖 `com.heroiclabs.nakama-unity` 与 UniTask。 |

可选 assembly 只有在目标平台匹配、全部 assembly reference 可解析、`versionDefines` 已生成 capability symbol 且 `defineConstraints` 成立时，才具备编译条件。`autoReferenced: false` 不会关闭 assembly 编译；它表示 consumer 必须显式添加 asmdef reference 才能使用该 assembly 的 API。不要在 PlayerSettings 中重复定义自动生成的 capability symbol。

Core、Unity Runtime、Permissions、Editor、Tests、DOD、NewtonsoftJson 与各领域 Networking package 使用直接 assembly reference。Mirror、Mirage、Nakama 与 MessagePack adapter 只在 Unity Package Manager 能解析其声明的 package 时参与编译。MessagePack adapter 使用 `[4.0.0,5.0.0)` 与 `CYCLONEGAMES_HAS_MESSAGEPACK`；其余可选 adapter 的 `versionDefines` 不校验版本区间。产品必须在集成时锁定并验证对应 SDK 的精确 version。未安装可选依赖的 consumer 不应引用或使用对应 adapter assembly。

### 所有权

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

- Core 不依赖 Unity、backend SDK、可选 serializer library 或 domain Networking package。
- Adapter 只转换 lifecycle、identity、channel 和 byte delivery；产品 authority 与 gameplay policy 由产品负责。
- 每个 adapter instance 持有自身 runtime context、connection wrapper、callback binding、有界可变状态和 shutdown；composition 不使用 static adapter accessor。
- `NetworkRuntimeContext` 通过显式构造创建，在 `Build()` 前接收 service，之后被冻结。它是 instance-scoped composition object。
- Domain package 在 Module range 中拥有互不重叠的范围。游戏专用 contract 使用产品自有的 User-range manifest。

## 快速上手

1. 根据产品需求选择 topology 和 backend，只安装并锁定实际使用的 SDK。
2. 为 Core、Unity Runtime 和所选可选 assembly 添加显式 asmdef reference。
3. 在产品 composition root 中将所选 adapter 构造为产品的 `INetworkMessageEndpoint`。
4. 使用协议所属模块的 codec 将领域消息编码为 canonical bytes，注册非泛型 `NetworkMessageHandler`，并持有其 `NetworkMessageHandlerLease` 直到 shutdown。回调 span 仅在 handler 执行期间有效。
5. 在接收流量前构建全部 protocol manifest，并通过 `INetworkMessageCatalog.TryRegisterProtocolManifest` 注册。
6. 配置 message policy、可选 rate limiting、sequence protection、signing、payload/wire-byte budget、日志脱敏和 shutdown ownership。
7. 对每个发布平台运行 bootstrap diagnostics、聚焦测试、目标 Player build 和 backend interoperability test。

`INetworkMessageEndpoint` 不选择 serializer，也不发现 message type。`GetMaxPayloadSize` 综合 protocol descriptor、adapter 配置预算、channel 支持和 backend packet limit。重复注册 handler 会立即失败；默认 handler registry 最多持有 1,024 个 live registration；释放过期或复制的 lease 不会移除更新一代注册。

### 统一日志

Networking Core 自己持有 `INetworkingDiagnostics`、`NetworkingDiagnosticLevel`、`NullNetworkingDiagnostics` 和规范 category `NetworkingDiagnosticCategories.Root`，不依赖 `ILogWriter`、`LogChannel`、Unity 或具体 backend。`RollbackNetcode` 不带 diagnostics 的 overload 使用 no-op sink；显式 diagnostics overload 支持纯 C# host 实现。

`NetworkingDiagnosticLevel` 与 `LogSeverity` 使用相同的稳定数值布局：`Trace = 0`、`Debug = 1`、`Info = 2`、`Warning = 3`、`Error = 4`、`Fatal = 5`、`None = 6`。`NetworkingLogWriterAdapter` 精确映射六个可输出级别；`None` 与未知值一律禁用并丢弃。Core diagnostics 是 best-effort side channel：自定义 sink 或共享 writer 抛出的普通异常会被隔离，不能改变 rollback admission 或 simulation 控制流。`OutOfMemoryException` 会继续传播，以便 host 执行进程级资源耗尽策略。sink 仍必须非阻塞、有界，并满足调用方 simulation thread 的安全要求。

Core 是 assembly 边界。组合式 `com.cyclone-games.networking` package root 还包含非 Core assembly，并声明 `com.cyclone-games.logging` 依赖。

`CycloneGames.Networking.Integrations.Logging` 中的 `NetworkingLogWriterAdapter` 可以把 Core 本地契约映射到显式 `ILogWriter` 或当前 `LogRuntime.Writer`。非 Core 的日志生产 assembly 继续使用 `NetworkingUnityRuntimeLog`、`NetworkingEditorLog`、`NetworkingMirrorAdapterLog`、`NetworkingMirageAdapterLog` 与 `NetworkingPermissionsLog` 等 internal facade 集中持有 category；稳定专用 category 保持不变。

具体 backend 只由应用 composition root 安装和持有；Core diagnostics 与 adapter 把它的生命周期留给 host。

### 定义产品 Protocol

`ContractId` 是稳定的 printable-ASCII wire identity。`SchemaHash` 是该精确字符串的、签入源码的 FNV-1a64 值。两者都不能来自 CLR type name、reflection、`GetHashCode`、初始化顺序或 Unity object identity。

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

必须在 protocol test 中冻结 canonical string 及其 literal hash。字段、encoding、unit、quantization、authority 或语义发生不兼容变化时，必须使用新的 contract identity，并协调全部 endpoint rollout。

## 核心概念

### Manifest-only Catalog

全局 message space 分为三个 range：

| Range | ID | Owner |
| --- | ---: | --- |
| System | `0-999` | Framework-level transport 与 control contract。 |
| Module | `1000-29999` | 显式 CycloneGames/domain package manifest。 |
| User | `30000-65535` | 产品自有 manifest。 |

`NetworkMessageDescriptor` 只包含稳定 wire fact：`MessageId`、`ContractId`、`Owner`、`SchemaHash`、`DefaultChannel` 和 `MaxPayloadSize`，不保存 runtime type name。

`NetworkMessageCatalog` 只接收完整的 `NetworkProtocolManifest`。注册会在修改前验证 manifest，拒绝 range overlap 或 ID conflict，并在同一个 lock 内提交 range 和全部 descriptor。重复注册相同 protocol definition 是幂等操作。`MessageCount`、`ManifestCount`、`TryGet`、`TryGetRegisteredRange` 和 `ProtocolFingerprint` 用于读取最终 catalog state。

Manifest 与 catalog fingerprint 只基于稳定 contract fact 计算。Free-form metadata 单独报告；兼容性由 fingerprint 精确相等决定。Fingerprint 一致只能证明 schema agreement，不能证明 peer identity。

### 固定 Frame

`NetworkFrameCodec` 定义 21-byte little-endian header，后接 payload byte。Parser 会拒绝非法 segment、错误 magic、异常 header length、非法 flag/channel、非零 reserved byte、负数/truncated/trailing payload，以及在请求校验时出现的 checksum mismatch。

FNV-1a checksum 只检测偶发损坏和 parser 分歧，不是 MAC。必须先校验 frame 与 descriptor payload budget，再执行 deserialize。Serializer setting、compression rule、quantization range 和 baseline 都是契约钉住的 protocol state。

## 性能分级与会话规模

一份 runtime profile 不可能同时适合所有设备和所有会话。旗舰 PC 开 4 人合作房、中端手机加入 128 人战场、dedicated server 承接 1024 个连接，三者需要的预算完全不同，但必须讲完全相同的协议，并且节奏由整局会话统一决定。Profile 系统用两条相互独立的轴加端点角色来解决这个问题，最终合成为一份 `NetworkRuntimeProfile`。

```mermaid
flowchart LR
    subgraph Inputs
        HW[硬件能力<br/>NetworkPerformanceTier]
        SC[会话规模<br/>NetworkSessionScale]
        RO[端点角色<br/>NetworkEndpointRole]
    end
    subgraph Classification
        SYS[静态启发式<br/>核心数 / 内存 / 显存]
        PRB[NetworkCapabilityProbe<br/>实测热路径分数]
        SYS --> HW
        PRB --> HW
    end
    HW --> CMP[NetworkProfileComposer]
    SC --> CMP
    RO --> CMP
    CMP --> PROF[NetworkRuntimeProfile]
    PROF -->|server 派生| TUN[NetworkSessionTuning<br/>速率上限]
    TUN -->|client 钳制<br/>min local server| PROF2[Client profile]
```

系统分别回答三个问题：

| 轴 | 问题 | 取值 |
| --- | --- | --- |
| `NetworkPerformanceTier` | 这台机器有多强？ | `Low`、`Medium`、`High`、`Server` |
| `NetworkSessionScale` | 这局会话有多大？ | `Coop`(8)、`Room`(32)、`Battle`(128)、`Massive`(1024) |
| `NetworkEndpointRole` | 这个端点做什么？ | `Client`、`ListenHost`、`DedicatedServer` |

### 第一步：直接取一份 tier profile

```csharp
using CycloneGames.Networking;

NetworkRuntimeProfile profile = NetworkDeviceProfiles.ForTier(NetworkPerformanceTier.Medium);
```

Tier spec 只调节容量（pool、buffer、连接数）和速率。协议值（MTU、payload 上限、消息格式）在所有 tier 上完全一致，所以 Low 档手机和 High 档 PC 可以在同一局里互通。

### 第二步：对本地设备分类

```csharp
// Static heuristics: core count and memory. No measurement is required.
NetworkPerformanceTier tier = NetworkDeviceProfiles.Classify(
    SystemInfo.processorCount, SystemInfo.systemMemorySize, isDedicatedServer: false);

// Richer input: unreported dimensions (0) do not participate in the decision.
var hardware = new NetworkHardwareInfo(
    logicalProcessorCount: SystemInfo.processorCount,
    systemMemoryMB: SystemInfo.systemMemorySize,
    graphicsMemoryMB: SystemInfo.graphicsMemorySize);
NetworkPerformanceTier tier2 = NetworkDeviceProfiles.Classify(hardware);
```

阈值表是数据，不是代码。`NetworkTierThresholds.CreateStandard()` 适合内存和散热宽裕的设备；`CreateConstrained()` 适合内存/热受限的设备。选哪张表由平台层决定；Core 不编码任何设备类别假设。可以按调用显式传入 `NetworkTierThresholds`，或让每个 `NetworkTierRegistry` 实例持有自己的阈值表。

### 第三步：用 tier + 会话规模 + 角色合成 profile

```csharp
// A low-end device joins a large battle as a pure client.
NetworkRuntimeProfile profile = NetworkProfileComposer.Compose(
    NetworkPerformanceTier.Low, NetworkSessionScale.Battle, NetworkEndpointRole.Client);
```

合成规则及其理由：

- 容量按旋钮取 `max(tier, scale)`。弱设备进大会话也能拿到会话需要的缓冲；强设备进小会话不会被套小预算。
- 速率只来自 tier 轴。数据新鲜度取决于机器能持续输出多少，与人数无关。
- Client 忽略连接数。`MaxConnections` 只对接受连接的端点有意义；纯 Client 保留 builder 默认值，因为该值对单连接端点没有语义。
- `Massive` 拒绝 `ListenHost`，在 composition 期直接失败。玩家主机扛不住千级连接压力，显式失败好过运行时崩溃。
- 超过 `Massive` 的规模是架构问题，不是 profile 问题：世界分区、兴趣管理和分片属于这个系统之上的层。

### 第四步：用实测代替猜测

核心数是网络吞吐的很差的代理指标：big.LITTLE 异构核心、不同架构 2 到 3 倍的单核差距，会让静态表误判真实设备。`NetworkCapabilityProbe` 在有限时间预算内测量真实热路径（checksum + copy + pool 周转）：

```csharp
double scoreMBps = NetworkCapabilityProbe.MeasureThroughputMBps();
var hardware = new NetworkHardwareInfo(
    SystemInfo.processorCount, SystemInfo.systemMemorySize,
    SystemInfo.graphicsMemorySize, benchmarkScoreMBps: scoreMBps);
NetworkPerformanceTier tier = NetworkDeviceProfiles.Classify(hardware);
```

探针运行多轮预热过的测量，每轮覆盖 MTU 大小和 64 KB 两种载荷、按较差者计分，最终取中位数。一次 GC 停顿、调度抖动或 VM 时间片空洞只影响一轮，不影响结果。分数应按安装缓存，不要每次启动都重测。

分数只在同一 scripting backend 内可比。请在目标 backend 与设备档位上校准 `NetworkTierThresholds` 的 benchmark 阈值，并按安装缓存分数。

- 不要用 Editor 实测分数套用按 player 校准的阈值；Editor 下使用静态启发式。
- 出厂阈值（800/2500、500/1500 MB/s）是起点，需按 backend 重新校准。
- scripting backend 变化时重新校准阈值数据。

### 第五步：让 server 决定节奏

速率是 session 级契约。如果每个端点各自按 tier 推导节奏，两个 peer 可能在输入/快照时序上不一致，从而产生模拟时序差异。Server 从自己的 profile 派生 tuning，在 session 建立时交给 client（线上传输属于 handshake/adapter 层）：

```csharp
// Server side:
NetworkSessionTuning tuning = NetworkSessionTuning.FromProfile(serverProfile);
// Send the tuning to clients through the session handshake.

// Client side:
NetworkRuntimeProfile tuned = tuning.ApplyTo(localProfile);
```

`ApplyTo` 采用上限（ceiling）语义：每个旋钮的有效速率为 `min(local, server)`。上行弱的 client 可以比上限更慢，但任何端点都不能比上限更快，因此会话节奏保持单源。本地容量预算（pool、buffer）永不被覆盖。

### 协议不变量与部署默认值

`NetworkConstants` 只包含协议不变量与基准值：message-id range、MTU 上限、tick rate 边界、基准默认值。它们是编译期常量，因为改动它们等于改动 wire contract。部署预算（连接数、tick/send rate、MTU、buffer/pool 大小、超时）属于 `NetworkDeploymentDefaults` 实例，传给 `NetworkRuntimeProfileBuilder`；每个 composition root 可以使用不同预算，无需修改进程级常量。

### 第六步：不改核心代码完成定制

系统里每张表都是可替换的数据。游戏在 composition/bootstrap 阶段、任何 profile 被消费之前完成覆盖：

```csharp
// Retune one tier for this product:
NetworkTierRegistry tiers = NetworkTierRegistry.CreateStandard();
tiers.RegisterTierOverride(NetworkPerformanceTier.Low,
    new NetworkTierSpec("tier-low", "Studio Low", maxConnections: 8, sendRate: 10));

// Retune one session scale. This composition root owns its overrides.
var scales = new NetworkSessionScaleRegistry();
scales.RegisterScaleOverride(
    NetworkSessionScale.Coop, new NetworkScaleSpec(4, maxConnections: 4));

// Or bypass the tables entirely:
NetworkRuntimeProfile custom = NetworkDeviceProfiles.ForSpec(
    new NetworkTierSpec("tournament", "Tournament Rules", sendRate: 60));
```

### 公平性与一致性保证

当不同 profile 的设备同局游戏时，设计保证三条不变量：

1. 协议锁死。MTU、payload 上限和消息格式跨 tier 一致，不存在可错位的东西。
2. 节奏单源。速率来自 server 上限；没有设备能比会话更快，权威敏感的判定（伤害校验、模拟）都在 server 侧。
3. 容量只影响自己。更小的本地缓冲只会降低拥有者自己的体验；确定性溢出策略（`RejectNew` / `DropOldest`）丢的是这台设备自己排队的数据，永远不会丢对端的。

集成层必须遵守一条约定：插值延迟是 session 常量（例如统一的 100 ms，经 session tuning 协商），不得从本地缓冲容量推导。`SnapshotBufferSize` 的作用是吸收抖动，而不是拉长延迟；否则弱设备看到的世界会比强设备晚。

## 使用指南

### Runtime 基础能力

- Replication planner、spatial index、state cache、send budget 和 packet builder 都是 primitive；产品仍是 relevance 与 overload policy 的唯一 authority。
- Unity interest manager 提供 grid、group、team visibility 和 composite 选择。DOD assembly 提供两个必须显式 dispose 的 NativeContainer-backed alternative：`NativeGridInterestManager` 和 `NativeTeamVisibilityInterestManager`。它是 NativeContainer-backed 集合，不是 ECS；不使用 Job 或 Burst。
- Prediction、interpolation、lag compensation、lockstep、rollback、reconnection、session directory、matchmaking coordination 和 host handoff 是彼此独立的能力。
- `QuantizedVector3`、`QuantizedQuaternion` 与 `DeltaCompressor` 使用显式 little-endian encoding 和固定 quantization configuration。Quantization 与 delta baseline 属于 protocol manifest 和 endpoint rollout。
- `ActorRouteTable` 是进程内 helper，不是 distributed router。它应拥有唯一 owner 和外部 capacity policy。
- `LocalLoopTransport` 用于可重复的进程内开发；latency、loss、NAT、encryption、多 client load 与 release transport behavior 不在其范围内。

### 可选 Transport 与 Backend Adapter

| Adapter | 边界 | 契约限制 |
| --- | --- | --- |
| Mirror | Client/server/host Unity bridge。 | 所有 Mirror SDK 访问、lifecycle、send、broadcast、disconnect 和 callback 都留在 Unity main owner thread；不存在跨线程发送队列。报告的 payload ceiling 取配置上限与 `NetworkMessages.MaxContentSize` 扣除最坏情况 `ArraySegment<byte>` 前缀及 Cyclone header 后容量的较小值；transport 缺失或无法查询时报告零。 |
| Mirage | Client/server Unity bridge。 | 所有 Mirage SDK 访问都留在 Unity main owner thread。Server send、broadcast 和 disconnect 只接受已认证 remote-client route；host-local 与 client-to-authority route 使用不同的内部角色。报告的 payload ceiling 取配置上限与已分配 `SocketFactory` 容量扣除 Mirage message ID、packed length 和 Cyclone header 后容量的较小值；缺失 factory 时报告零。 |
| Nakama | Client-side auth、socket、realtime match、presence 和 matchmaking bridge。 | 只支持 reliable match-state channel。注入的 `ISocket` callback 与 task continuation 必须留在 Unity main owner thread；违反契约时立即失败且不排队。每个 connect epoch 使用一个新 socket：adapter 自有 socket 自动轮换，注入 socket 必须是新创建、未连接、从未使用且未被其他 adapter 持有的实例。Pending send、live connection route 和 socket-close operation 均有界。`SendToServer` 只支持 authoritative match；不支持 server-to-client 与 server-broadcast endpoint route；presence 来源的 state 按 peer-to-peer 分发。 |

Mirror 与 Mirage 为每条 live directional route 分配一个 managed connection wrapper，并在 packet dispatch、error reporting、statistics 和 lifecycle callback 中复用。Disconnect、backend object 替换、server/client stop 或 adapter 销毁时，owner 会使 wrapper 失效、从 cache 移除并释放其 backend reference。Mirage host mode 使用独立的 authority 与 host-local wrapper，因为两条 route 的发送权限不同。该设计消除了 adapter dispatch 中每包一次的 struct 到 `INetConnection` 装箱。Nakama 同样为每条 authority 或 peer route 缓存一个有界 wrapper；match 替换、presence 离开、stop 或销毁时，会先移除 route 再通知，并清除 adapter、presence 与 target reference。失效 wrapper 只保留稳定的纯值诊断信息，并拒绝 routing 或 mutation。这些结论仅描述 adapter 内部的 allocation 与 lifetime 属性，不代表端到端零分配，因为 SDK serialization、transport、delegate 和产品 handler 仍可能产生分配。产品必须使用实际采用的 SDK 版本编译并测试对应 adapter，再依赖其运行时行为。

Adapter 使用显式 instance reference，并通过 `INetworkMessageEndpoint` 接收 canonical bytes；adapter 不选择 serializer。不支持的 channel、capability、未注册的非 system message ID 或 operation 会显式失败。产品代码必须按具体 API 处理 `NetworkSendStatus`/boolean failure 和 backend exception。

`NakamaNetAdapter.TrySendMatchState` 是 backend service primitive，不是 `INetworkMessageEndpoint` authority route。直接使用时遵循 Nakama target-presence 语义，authorization 与 recipient policy 由产品负责。Nakama integration 暴露的 SDK reference 仍受同一个 Unity main-owner-thread 契约约束。

Adapter 保留同步 queue/control API 与 socket-event 签名，但将异步 SDK 工作委托给受观察的 `UniTask` worker。`.Forget()` 是这些 detached worker 的终态异常观察器；它不拥有 cancellation，也不会自动添加 cancellation。预期 provider fault 通过 `OnError` 报告；逃出该边界的异常进入 UniTask unobserved-exception pipeline，不再从 `async void` callback 逃逸。所有产品 observer（连接、断开、route、presence、match state、data、matchmaker 和 error 通知）都与 transport 状态机隔离。任何可能重入 lifecycle 的 observer 返回后，adapter 都会重新校验 socket epoch、match 和 connection，再继续分发。Observer 异常只会发布一次到同一个 UniTask pipeline。

Connect 工作有界为一个 active provider operation 加一个合并后的 latest request。同一 `StartingClient` generation 内的重复 `StartClient` 保持幂等。在 `Stop`、client/socket 替换或 failure observer 重入之后请求 restart 时，只覆盖唯一 latest 槽位；active worker 进入终态后，latest 会在下一次 Unity `Update` 启动。这一帧的交接可防止同步 provider failure 形成递归 retry loop。`Stop`、`Initialize` 与销毁会使 queued work 失效。实现中不存在 predecessor-task chain。若 active provider task 永不结束，latest 会保持阻塞，但容量恒定而不会增长。Adapter 不会重连同一个 socket。Adapter 自有 socket 因此会为每个 epoch 创建新的 `UnitySocket` dispatcher，并在已退役 dispatcher 对应的受跟踪 close 进入终态后销毁它。进程级弱引用 registry 会在绑定 event 前声明每个 adapter 自有或注入 socket 的所有权，因此一个 adapter 暴露的 `ISocket` 不能再注入另一个 adapter，两个 adapter 也不能共同绑定同一个 fresh socket。替换或销毁 adapter 时会释放尚未使用的注入 socket claim；connection epoch 一旦开始，或 adapter 自有 socket 被放弃，只要该 socket 仍被引用就保持 retired。注入 socket restart 前必须用新的、未连接的 `ISocket` 调用 `Initialize`。替换 socket 时，也会在发布 replacement 前请求关闭旧的 connected 或 connecting 实例。销毁后 mutating API 会拒绝继续使用；`Stop` 在销毁后仍是幂等的 teardown no-op。

Device authentication 另有 adapter-wide single-flight gate，注入 client 被替换时也适用。Stop 或 timeout 只取消当前 connect 对结果的等待。`ClearSession` 与 `Initialize` 会推进 session/authentication epoch；旧 provider result 仍会被观察到终态，但会被丢弃，不能恢复已清除或已替换的 session。`ClearSession` 还会使 active、coalesced 或已安排到下一帧的 connect request 失效，因此 logout 不会在 handoff 窗口自动重新认证。后续显式认证必须等待该旧真实请求进入终态，才能创建新请求。Adapter 会观察 provider task 直到终态，并按配置的等待 timeout 失败。Request cancellation 由 SDK adapter 负责。

Leave-match、matchmaker-add、matchmaker-remove 与 matched-join SDK 操作分别具有 single-flight gate。Stop 会使其状态 generation 失效并解绑 socket event，但这些 Nakama SDK 方法不接受 adapter cancellation token：每个 gate 会一直保持到对应 SDK task 真正进入终态。Socket delegate 会捕获其绑定 socket identity 与 event generation，而物理替换 socket 会阻止已退役 Unity event queue 命中新 epoch。只有 binding 仍 active 时才接纳 send；过期 send fault 会被抑制，pooled payload memory 只会在 provider task 进入终态后归还，而成功 byte/packet counter 保持 adapter-lifetime statistics。永不完成的 provider task 因此会 fail closed，阻止同类新操作，而不是允许 task 无界增长；composition/lifecycle policy 负责替换该 adapter instance。

Socket close operation 按 socket 对象引用去重，而不是共享一个 adapter-wide task。在调用 SDK 前就会发布 in-flight 槽位，因此同步完成、失败或 event 重入都不能重复启动 close。`Initialize` replacement 会先预留容量，再解绑旧 socket event 并提交 replacement state，最后才启动旧 provider close；因此内联 `Closed` callback 不能重入一个只发布了一半的替换事务。普通路径最多允许四个不同 socket 同时处于关闭中；另有一个槽位专门保留给 adapter 销毁，避免 teardown 被 reconnect churn 饿死。第五个普通 close 在容量恢复前最多报告一次 `TransportError.Congestion`；无法预留 close 槽位时，socket replacement 会在发布任何部分状态前失败。完成的槽位会在下一次 close 或 connect 请求时回收。Adapter 自有 Unity dispatcher 只会在对应受跟踪 provider close 进入终态后销毁。连接某个 socket 只等待该 socket 自身已跟踪的 close，不等待无关 socket 的 shutdown。已退役 socket 的迟到 close fault 不会针对替换 socket 的生命周期分发 `OnError`。

Nakama 可能返回 authoritative `MatchId`、relayed-match `Token`，或同时返回两者。只有两个 join credential 都为空时，adapter 才拒绝结果，并清除 ticket 以允许重试 matchmaking。Token-only 结果仍会传给 `ISocket.JoinMatchAsync(IMatchmakerMatched)`；由于 backend-neutral 契约没有 token 字段，join 前的 `OnMatched` callback 会收到无效的 `NetworkMatchId`，SDK join 成功后才能从 adapter match state 获取实际 joined match ID。Join 失败会在报告错误前清除 ticket，因此后续 matchmaker 请求不会被锁死。

发布前必须验证已安装 SDK version、native/browser transport、callback thread、suspend/resume、shutdown、reconnect、encryption、packet limit、stripping/code generation 和 backend outage behavior。Adapter capability flag 只是契约声明，不是平台证据。

### Serializer 选择

| Serializer | Assembly 与激活条件 | 性能与安全 |
| --- | --- | --- |
| `UnityJsonSerializerAdapter` | 包含在 Unity Runtime 中，作为显式 codec building block。 | 会产生 managed string/UTF-8 工作，不是 zero-GC 热路径格式，并受 `JsonUtility` 限制。 |
| `NewtonsoftJsonSerializerAdapter` | 显式 opt-in assembly；依赖 `com.unity.nuget.newtonsoft-json`。 | 会产生 managed string；默认关闭 type-name handling。Polymorphism 必须使用显式 allow-list binder。 |
| `MessagePackSerializerAdapter` | 显式 opt-in assembly；默认使用带 Unity formatter 的 AOT-safe `MessagePackNetworkProfile`。 | 直接写入 caller-owned payload storage；`INetWriter` 路径保留有界 thread-local scratch；security、depth 与 payload limit 由 profile 控制。 |

#### MessagePack adapter

`MessagePackNetworkProfile` 属于 Networking package。安装 Networking 不要求 DataTable 或 Persistence MessagePack adapter。

MessagePack 与 LiteNetLib adapter 不互相引用。通用组合接口位于 Networking Core：`INetSerializer`、`INetFrameSerializer`、`INetworkSerializedMessageEndpoint`、`INetCodecContractProvider`、`NetworkCodecContract` 和 `NetworkSessionProtocol`。

##### Codec 与 session 身份

`MessagePackSerializerAdapter.CodecContract` 标识 MessagePack 版本、formatter chain、framing 和 compression 配置。`NetworkSessionProtocol` 把该 contract 与完整 module set 绑定：

```csharp
var serializer = new MessagePackSerializerAdapter();
var sessionProtocol = new NetworkSessionProtocol(
    serializer.CodecContract,
    manifestA,
    manifestB);
```

默认 AOT profile 下，每个网络 DTO 都需要显式 key 和 generated formatter entry：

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

Manifest 顺序不影响 session fingerprint。握手比较 schema 与 codec identity，不能替代 authentication 或 payload integrity。

##### 自定义 MessageProcessor

只有所有 peer 使用相同 framing 或 compression profile 时，才应启用 `MessagePackMessageProcessor`。Custom formatter factory 或 processor 必须使用独立的 `NetworkCodecContract`：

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

`AllowMessageProcessor` 必须为 `true`。`CreateValidated` 还要求传入非内置 codec contract。

##### 发送与接收

LiteNetLib 通过 Core capability interface 发送 typed value：

```csharp
INetworkSerializedMessageEndpoint typedEndpoint = endpoint;
typedEndpoint.SendToServer(
    messageId,
    in message,
    serializer,
    NetworkChannel.UnreliableSequenced);
```

未启用 protector 时，serializer 直接写入 frame body。启用 protector 时，plaintext 先写入 endpoint 工作缓冲，再构建 frame。Inbound handler 可以读取非 own 的 `Bytes` span；typed canonical decode 使用：

```csharp
Message actual = payload.DeserializeFrame<Message>(serializer);
```

底层 memory 不会从 payload 暴露。未启用 `MessageProcessor` 时，adapter 要求 formatter 同步消费完整 payload，并拒绝 trailing bytes。启用 processor 后，processor 负责完整的 encoded message boundary，必须自行校验 framing 和 trailing data。

`LiteNetLibTransportOptions.ConnectionKey` 不提供 confidentiality。需要加密和真实性时，配置 authenticated `INetworkPayloadProtector`，并设置 `RequirePayloadProtection = true`。

##### HybridCLR 与 stripping

Networking MessagePack serializer assembly 必须留在 AOT Player。热更新 assembly 可以包含 message DTO、custom factory、profile settings 与 protocol composition，但不能重复打包 adapter assembly。加载或执行热更新 assembly 前，先读取构建输出的 `AOT.bytes` manifest，再用目标配置要求的 mode 通过 `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly` 加载其中列出的每个 metadata DLL。

adapter assembly 带有 `[assembly: Preserve]`，且只在 `CYCLONEGAMES_HAS_MESSAGEPACK` 成立时编译。该 attribute 只控制 managed-code stripping，不注册 formatter，也不执行 runtime discovery。未安装 MessagePack package 时，adapter 和该 attribute 都不存在。需要保留更多外部类型时，在宿主项目的 `Assets` 下添加项目级 `link.xml`。Unity 2022.3 不读取 UPM package 内部的 `link.xml`。

Serializer 选择由产品 composition 决定，没有 ambient registration，也不会根据已安装 package 自动选择。Codec 配置由 `NetworkCodecContract` 表达，message schema 由 `NetworkProtocolManifest` 表达。

### Editor 工作流

通过 `Assets/Create/CycloneGames/Networking/Bootstrap Preset` 创建配置。其自定义 Inspector 会分组 validation setting，使用 `SerializedObject`/`SerializedProperty`，支持 multi-object 字段编辑，并在不能保证安全的 multi-object 结果时限制 action button。

- `Tools/CycloneGames/Networking/Bootstrap Diagnostics` 按配置检查当前已打开 scene 的 bootstrap rule。
- `Tools/CycloneGames/Networking/Run Bootstrap Check` 将当前检查结果写入 Console。
- `Tools/CycloneGames/Networking/LAN Host Permission` 显示 host 指引、本机 IPv4 candidate 和 Windows firewall 状态/操作。
- 可选 adapter Inspector 只在对应 SDK integration assembly 激活后出现。

Diagnostics 只在用户请求时运行，并且只在此时扫描 scene。未打开的 build scene、Player execution、backend connectivity 与平台认证不在其范围内。依赖 authoring workflow 前，应在当前 Unity version 验证 Undo/Redo、Prefab Override、multi-object editing、domain reload、layout 和 asset safety。

## 进阶主题

### 安全边界

所有 frame、payload、sequence、token、backend response 和 address 都是不可信输入。

- 在分配或 deserialize 前解析固定 framing，并校验精确长度。
- 注册 per-message payload 与 direction policy；authority 要求时必须启用 authentication、encryption 或 signature。
- `NetworkSecurityPipelineOptions.RateLimiter` 可为 null：配置实例时启用有界 wire-byte 计费；`null` 表示 pipeline 不执行 rate limit。每次 validation call 必须显式提供实际 charge。
- `NetworkSecurityPipelineOptions.ReplayGuard` 是直接的有界 sequence-state owner。断开 peer 时移除其 state，shutdown 时清理。
- `HmacSha256NetworkMessageSigner` 精确认证稳定的 22-byte wire header 与 payload。Key material 至少 32 bytes；同一个 HMAC instance 的访问会串行化；连续 scratch storage 从 pool 租借并在归还时清理；transport-local connection/player identity 不参与签名。
- 必须为 session/peer 派生独立 key，在本包之外安全保存，显式 rotation，并 dispose signer。Frame checksum 永远不能代替 signature。
- 默认 message policy 是 permissive，默认 signer 关闭。发布 composition 必须为敏感 message 替换默认设置。
- 日志和 diagnostics 必须脱敏 key、token、payload、account identifier 与 remote error body。
- Process result enum 将 0 保留给 `Invalid` 或 `Unknown`；compatible、accepted、valid、launched 和 authenticated outcome 都是显式非零值。因此，默认初始化的 result struct 会 fail closed。

transport encryption、certificate validation、identity proof、key storage 与 key exchange 不在本包范围内。应使用经过目标平台验证的 TLS/DTLS/WSS 或 platform/backend security boundary，并测试真实 failure mode。

### 长期运行契约

- 复制 tick 是 32 位 modular 计数器。`serverTick`、`LastSentTick` 与 ack tick 在 `int.MaxValue` 回绕后可以是负值。所有"距上次经过多少 tick"的比较必须使用 `NetworkTickMath`；裸 `int` 减法在回绕后是错的。同一对象两次比较之间的真实间隔必须小于 2^31 tick（60 tick/s 下约 414 天）。`RollbackNetcode` 的模拟帧号是另一套契约：它用于环形缓冲索引，在 `int.MaxValue` 处 fail-fast 并要求重新同步。
- 周期性回收是宿主侧的显式责任。每个网络 tick 调用一次 `IPollableTransport.PollEvents()`（或 `FragmentationTransport.PollEvents`）以清理未完成的重组组。在断线、对象销毁与会话结束时调用 `RateLimiter.PruneExpired` / `RemoveConnection`、`NetworkReplicationStateCache.RemoveConnection` / `RemoveObject`、`NetworkSnapshotAckStore.Remove` 以及消息/handler catalog 的 `Clear`。只有 `RateLimiter`（容量上限触发）与 `PollEvents` 会自动回收，其余长生命周期容器不会。
- 哨兵值：`NetworkReplicatedObject.NEVER_SENT` 为 `-1`。写入复制状态的路径必须让存储的 tick 避开该值（`NetworkTickMath.AvoidSentinel`），避免回绕后的 tick 被误判为"从未发送"。
- 可选统一编排。`NetworkMaintenanceCoordinator`（Core、实例作用域、零分配）把周期性回收入口收敛为 `Poll(serverTick)`、把断线回收入口收敛为 `ReleaseConnection(connectionId)`。调度使用 `NetworkTickMath`，tick 回绕后仍正确。`Evaluate(...)` 返回确定性的覆盖率 issue 与 FNV-1a64 fingerprint（复用 `CycloneGames.Hash.Core`）便于 CI 比对。`NetworkMaintenanceRequirements` 列出遗漏即会泄漏的 id；Editor bootstrap 诊断会提示场景中缺失的 target。框架不把适配器强绑到具体组件（各组件时间语义不同），由产品注册薄适配器：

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
coordinator.Poll(serverTick);                  // Once per network tick.
coordinator.ReleaseConnection(connectionId);  // On disconnect.
```

### Contract 与发布规则

- Protocol compatibility 由显式 manifest、contract identity、fingerprint 和 protocol fingerprint 决定，不依赖 CLR type name。
- 全部通信 endpoint 必须使用互相支持的 manifest window。Fingerprint 不匹配时应拒绝连接，不能为了继续通信而压制错误。
- Serializer setting、numeric unit、quantization、compression、channel semantic、authority 和 maximum payload 都属于 protocol fact。
- Core 必须保持 genre-neutral。类型专用行为位于可选 domain package，不能反向改变依赖方向。
- Client、server 和 service 的回滚必须协调，使其回到同一套兼容 protocol。Source rollback 不会撤销 firewall rule 或 remote backend state。

## 常见场景

### 确定性 lockstep 模拟

Lockstep simulation 传输定点输入，按 protocol manifest 校验，并在每个 peer 以相同 tick 顺序应用：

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

#### Single-owner thread 与 desync 校验契约

每个 `INetTransport` instance 都有一个由 composition 选定的 owner thread。Control、send、
broadcast、poll、event subscription 和同步 callback 必须留在该线程；transport 契约不提供
lock 或隐式跨线程 queue。纯 Core transport 可以选择任意构造/composition 线程。Mirror、
Mirage、Nakama 和其他 Unity adapter 因持有 Unity 与 backend SDK object，使用 Unity main thread。

`LockstepManager<TInput>` 与 `DesyncDetector<THasher>` 将构造线程记录为 owner。全部状态访问和
callback 必须留在该线程。Editor 与 Development build 会对错误线程调用快速失败；release 热路径
不增加同步或 queue。接收 lockstep input 的 transport callback 必须已经运行在 lockstep owner
thread；否则产品必须在有界 adapter boundary 显式 marshal 后再调用 Core。

Core lockstep 与 transport callback 是同步调用，不携带 cancellation token。Shutdown 或 session
teardown 时，owner 必须先停止 transport、解绑 callback 并清空其有界 queue，再释放 Core object。
Unity adapter 通过 `OnDisable`/`OnDestroy` 清理 backend callback；销毁或 domain reload 前不得遗留
仍注册的 backend callback。

`DesyncDetector<THasher>` 会为 hash history 的每个 slot 保存精确 frame stamp。使用
`EvaluateRemoteHash` 获取无分配的 `DesyncValidationResult`：

| Verdict | 含义 | `ValidateRemoteHash` 兼容结果 | Desync event |
| --- | --- | --- | --- |
| `HashMatch` | 精确保留的 frame hash 相同。 | `true` | 无 |
| `HashMismatch` | 精确保留的 frame hash 不同。 | `false` | 内联触发 `OnDesyncDetected` |
| `FrameUnavailable` | Frame 尚在未来，或本地从未 finalize。 | `true` | 无 |
| `Expired` | Frame 已超出保留历史窗口。 | `true` | 无 |

发送历史 hash 前使用 `TryGetFrameHash`；它会报告该精确 frame 是否仍在保留窗口内。
`Reset` 会同时清除 hash 与 frame stamp。Unavailable 与 expired 是 protocol blind spot，不代表同步成立；产品负责决定 retry、请求 snapshot、
断开连接或记录 diagnostics。

`OnDesyncDetected` 只对已确认的 `HashMismatch` 触发。blind spot 条件（证据不可用或已过期）
通过 `OnValidationUnavailable` 与 `EvaluateRemoteHash` 呈现。Frame 排序使用 modular `int` arithmetic，支持从 `int.MaxValue` rollover
到 `int.MinValue`；相距 `2^31` tick 或更远的比较因顺序存在歧义而明确不支持。

### 主机移交与 Session 恢复

Session recovery flow 在 host migration 期间保持连接状态：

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

### 带 Rate Limit 的安全 Pipeline

安全敏感 endpoint 在处理前应用 rate limiting、replay protection 和 message signing：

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

## 性能与内存

| 能力 | Owner 与生命周期 | 并发规则 | 容量与失败行为 |
| --- | --- | --- | --- |
| `NetworkBufferPoolInstance` | 每个 composition root 独占的 pool；每次 `Get` 返回一个只能正确 dispose 一次的 lease。 | Pool bookkeeping 已同步；buffer content 仍为 single-owner。 | Retention 有界且可配置。Stale/default/double return 显式失败；清理敏感 byte 会增加 CPU 成本。 |
| `NetworkBuffer` | 带 generation check 的 `readonly struct` lease；复制值共享同一个 token。 | 禁止并发读写同一个 lease。 | Dispose 任意副本会使全部副本失效；borrowed span/segment 与 lease 同寿命。 |
| `NetworkMessageCatalog` | Composition root 在冷启动阶段注册 manifest。 | Catalog mutation/query 使用 lock；禁止每 tick 注册。 | Conflict 返回 `false`，且不会部分发布。 |
| `LocalLoopTransport` | 一组进程内开发 server/client；caller 负责 stop/dispose。 | 单一 caller-selected owner thread；Core 不要求 Unity main-thread polling。 | 单 peer、reliable channel、有界 queue 和有界 dispatch；release build 不可用。 |
| `RateLimiter` | 一个 session/security owner；断开连接时移除 peer，并清理 idle state。 | Concurrent connection table 加 per-bucket synchronization。 | Tracked connection 和 token budget 有界；非法时间或容量耗尽时 fail closed。 |
| `NetworkReplayGuard` | 一个 session/security owner；shutdown 时清理。 | Concurrent connection table，加锁的 per-message window。 | Peer/stream 有界且使用 64-sequence window；duplicate、stale、invalid 或 over-capacity 输入会被拒绝。 |
| `NetworkProfiler` | Diagnostics owner；session boundary 重置。 | Counter/statistics 已同步。 | Tracked message ID 有上限；稳定副本查询属于会分配的冷路径。 |
| `NativeGridInterestManager` / `NativeTeamVisibilityInterestManager` | 显式 single owner；caller 必须 `Dispose`。 | Mutation 与 query 在 caller 指定的 owner thread 执行；这些类型不调度 Job。 | 超出配置容量时 persistent native storage 会增长；必须用真实分布和 memory ceiling 做 benchmark。 |

`NetworkTickId` 使用 signed `long` 保存 tick，负值非法。`NetworkTickRate`、network time、server-time estimate、rate limiting、reconnection 和 security validation 使用 `double` 秒。它们必须接收同一个有限的 monotonic time source。这能避免过短 wrap horizon 并减轻长时间运行的精度损失，但不能单独保证 deterministic simulation。

通过 `INetReader`/`INetWriter` 的 interface call、JSON conversion、collection growth、diagnostics snapshot 和 backend SDK call 都可能分配。应预设有界 storage 容量，并对游戏实际使用的 serializer、payload、transport、platform、backend 和 entity distribution 做 profile。

### 持久化

- Core、Unity Runtime、pool、catalog、profiler 和 session/simulation helper 不会自动写文件或 Unity preference store。
- `NetworkBootstrapPreset` 是用户在显式 project path 创建的 `ScriptableObject`；是否纳入版本控制由项目决定。
- Runtime cache 与 queue 是可重建的内存状态，owner 必须在 session teardown 或 shutdown 时清理。
- 经过用户明确批准的 Windows LAN host 操作可以在项目外创建或替换 Windows Defender Firewall rule。回滚时需通过 Windows 设置或管理员工具移除 OS rule。
- 可选 backend call 可能创建远程 session、match、ticket、account 或其他 service state。Retention、audit、deletion 和 schema evolution 仍由 backend/产品负责。

### 平台兼容性

| 目标 | 运行时边界 | 发布所需验证 |
| --- | --- | --- |
| Windows | Core 与 OS 无关；Unity 和 firewall helper 隔离平台行为。 | Standalone/IL2CPP build、UAC/firewall flow、backend interoperability、load、恶意输入和 soak。 |
| Linux / Dedicated Server | Core 支持非 Unity composition；adapter 独立激活。 | Headless Player/process lifecycle、container/socket behavior、backend SDK、load 和 shutdown。 |
| macOS | Core 没有 OS-specific dependency。 | Editor/Player build、signing、firewall/network behavior、backend 和 soak。 |
| iOS | Core 可移植；LAN permission layer 会报告所需配置。 | Xcode/IL2CPP、entitlement/privacy prompt、backgrounding、memory pressure、backend 和 reconnect。 |
| Android | Core 可移植；permission helper 只提供指引。 | Gradle/IL2CPP、Wi-Fi/mobile transition、backgrounding、memory pressure、backend 和 reconnect。 |
| WebGL | 不支持 LAN hosting；必须使用 browser-compatible adapter。 | WebGL build、browser websocket behavior、single-thread fallback、memory growth、reconnect 和 backend。 |
| 未来主机平台 | Core 避免 OS-specific contract；vendor boundary 需要 adapter。 | Vendor toolchain、SDK/network policy、suspend/resume、memory、certification 和平台 security。 |

平台支持取决于所选 transport、backend、serializer、build backend 和目标 Player。每个发布配置都必须验证 Player/IL2CPP 行为、长期稳定性、allocation、determinism、security 和硬件档位预算。

## 故障排查

| 现象 | 可能原因 | 解决方法 |
| --- | --- | --- |
| Protocol manifest 注册失败 | ID range 重叠或 descriptor 冲突 | 验证 range 边界和 contract identity；每个 ID 与 contract pair 在全部 manifest 中必须唯一 |
| Handler 注册报告重复 | 同一 message ID 注册两次 | 注册同一 ID 的新 handler 前，先取消注册并释放旧的 handler 与 lease |
| `NetworkBuffer` span 在 dispose 后无效 | Lease 在 span 消费前被 dispose | 在 dispose 或移交 lease 所有权前先复制所需字节 |
| Frame parsing 拒绝看似合法的 payload | 错误的 magic、reserved byte 或 checksum | 验证两端 codec 配置一致；检查 byte-order 或 alignment 问题 |
| 主机迁移期间 backend 连接中断 | 迁移前未捕获 reconnection state | 在开始 handoff 前捕获所有 pending send、sequence window 和 replication state |
| 密钥 rotation 后 signing 验证失败 | Signer 未对新 session 更换 key | 派生新 session key、创建新的 signer instance，并确认 key exchange 在两端完成 |
| Rate limiter 拦截合法流量 | Token budget 耗尽或 peer 未正确注册 | 检查 per-connection token 补充速率和 connection 注册顺序；移除过期的 peer |
| `LocalLoopTransport` 在 release build 不可用 | 设计如此 | local loop 仅限开发使用；发布前必须使用真实 transport adapter 测试 |
| IL2CPP build 因 adapter assembly 失败 | 缺失 SDK package 或版本不匹配 | 安装精确支持的 SDK version；验证 `versionDefines` 和 `defineConstraints` 通过 |
| Editor diagnostic 显示误报 | Diagnostic 在不完整的 bootstrap 配置上运行 | 运行 diagnostics 前确保所有必需 bootstrap preset 已赋值且 scene 已加载 |

## 验证

每个发布配置都应执行以下验证：

1. 强制 Unity script refresh/reimport，并确认全部 active assembly 编译通过。
2. 运行 `CycloneGames.Networking.Tests.Editor` 和已激活 serializer 的测试 assembly。
3. 运行所有 manifest 或 adapter 引用 Core 的仓库内 domain Networking package 测试。
4. 只有安装精确支持的 dependency 后，才编译可选 Mirror、Mirage、Nakama 与 MessagePack assembly；同时验证依赖存在和缺失两种状态。对 Nakama，运行 `CycloneGames.Networking.Adapter.Nakama.Tests.Editor`，并验证每个 SDK fault 只通过 `OnError` 报告一次、subscriber 异常进入已配置的 UniTask unobserved-exception pipeline、shutdown/generation 改变后迟到 completion 不得修改状态、两个 adapter 不得声明同一个 socket、socket 不得跨 epoch 复用、内联 close callback 不得重入只发布一半的 replacement、`ClearSession` 会取消 queued handoff 工作，以及每种 send 终态路径都会归还 pooled buffer 并递减 pending-send 计数。
5. 对每个发布配置运行目标 Player/IL2CPP build、stripping check、backend interoperability、suspend/resume、shutdown、packet-loss/fuzz test 和长时间 load。
6. 使用代表性 workload 测量 allocation、throughput、latency、scale、memory ceiling 和 NativeContainer performance。
7. 手工验证 Inspector Undo/Redo、Prefab Override、multi-object editing、domain reload 和 asset safety。

## 相关包

- `CycloneGames.GameplayAbilities`：拥有 gameplay state、显式 authority/replica role 与权威 `TryExecuteAuthorityAbility` 边界，自身不携带 transport bridge。
- `CycloneGames.GameplayAbilities.Networking`：面向非预测、authority-owned `AuthorityOnly` activation 的 fixed-wire protocol、codec、structural validator 与 result mapper。它是 protocol integration，不是 transport endpoint；产品 endpoint 负责 authentication、ownership、replay/rate policy、有界 pending state、authority-ID mapping 与 owner-thread marshaling。
- `CycloneGames.GameplayFramework.Networking`
- `CycloneGames.BehaviorTree.Networking`
- `CycloneGames.AIPerception.Networking`
- `CycloneGames.RPGFoundation.Interaction.Networking`
- `CycloneGames.RPGFoundation.Movement.Networking`
- `CycloneGames.RPGFoundation.Projectile.Networking`

## 内存诊断与有界维护

`NetworkBufferPoolInstance.GetMemorySnapshot()` 公开固定 pool count、capacity、admission 与 reuse counter；`TrimIdleStep(targetIdleCount, maxWork)` 只释放 idle buffer，并保证工作量有界。`RateLimiter.GetMemorySnapshot()` 公开当前/容量 count、expiry 与 rejection 统计，但不枚举 client key。

Networking owner 暴露本地 snapshot，以及有界 idle-buffer 或 expired-rate-entry maintenance。Component-local maintenance 必须显式调用，不能充当通用 package responder。Replication 与 acknowledgement retention 仍由协议专用 integration 拥有，必须在提供 confirmed watermark 后才能执行 expiry；通用 diagnostics 不得推测这些数值。
