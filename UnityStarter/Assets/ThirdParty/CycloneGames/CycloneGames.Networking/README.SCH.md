# CycloneGames.Networking

[English](README.md) | 简体中文

CycloneGames.Networking 提供与传输层无关的消息目录、固定帧、有界内存、复制、确定性模拟、重连、安全策略和诊断契约。Unity 桥接与可选 SDK 适配器放在独立程序集。

## 功能与边界

本包提供：

- 显式消息 manifest，包含稳定 contract identity、schema hash、channel 和 payload budget。
- 21 字节 little-endian 固定帧，以及结构校验和 checksum 校验。
- 有界 buffer、queue、replay window、rate limit、reconnection reservation 和 simulation history。
- replication、interest、prediction、lockstep、rollback 与 session recovery 基础能力。
- Unity runtime bridge、Editor 诊断、LAN host 权限指引，以及可选 transport 和 serializer adapter。

拓扑、authority、认证、matchmaking、backend 部署、协议发布节奏和玩法策略由产品负责。本包不提供 RPC 框架、Service Locator、自动状态复制、TLS 终止或密钥管理。

Runtime 与 Editor 代码分开。Core 是纯 C# 程序集，不引用 Unity。Mirror、Mirage、Nakama、LiteNetLib、MessagePack 和 Newtonsoft.Json adapter 只有在依赖包和程序集引用都存在时才参与编译。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.networking` |
| Package version | `1.0.0` |
| Unity | `2022.3`，上限以项目实际配置为准 |
| 本仓库 Unity | `2022.3.62f3` |
| 必需 CycloneGames packages | `com.cyclone-games.hash` `1.0.0`、`com.cyclone-games.deterministic-math` `1.0.0`、`com.cyclone-games.logging` `1.0.0` |
| 必需第三方 package | `com.cysharp.unitask` `2.5.0` |

本仓库把包放在 `Assets/ThirdParty/CycloneGames/CycloneGames.Networking`。在消费方 asmdef 中显式引用：

- `CycloneGames.Networking.Core`：与传输层无关的契约。
- `CycloneGames.Networking.Unity.Runtime`：Unity runtime helper。
- `CycloneGames.Networking.Integrations.Logging`：将 `INetworkingDiagnostics` 写入 `CycloneGames.Logging` 时引用。
- [Transport 与 serializer 集成](Documentation~/TransportAndSerialization.SCH.md)列出的 adapter assembly：使用对应 backend 时引用。

声明为 `autoReferenced: false` 的可选 assembly 不会因为引用 Core 而自动启用，安装 Core 也不会安装任何 adapter SDK。

## 快速开始

第一步是定义稳定 wire contract，并在流量开始前注册。下面是 Runtime composition 示例：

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
    throw new InvalidOperationException("协议 manifest 与当前 catalog 冲突。");
}
```

契约字符串和 schema hash 应进入源码管理的 protocol test。字段、编码、单位、量化、authority 或语义发生不兼容变化时，必须使用新的 contract identity，并协调所有 endpoint 一起发布。

注册 catalog 后，选择一个实现 `INetworkMessageEndpoint` 的 adapter，用协议所属 codec 编码领域消息，注册 handler，并持有每个 `NetworkMessageHandlerLease` 直到 teardown。handler 收到的 byte span 只在当前 callback 内有效。

## 核心概念

全局 message ID 空间如下：

| Range | ID | Owner |
| --- | ---: | --- |
| System | `0-999` | Framework transport 与 control contract |
| Module | `1000-29999` | CycloneGames 与领域包 manifest |
| User | `30000-65535` | 产品自有 manifest |

`NetworkMessageDescriptor` 只保存稳定 wire fact：message ID、contract ID、owner、schema hash、default channel 和 maximum payload size，不保存 CLR type name。`NetworkMessageCatalog` 只接收完整 manifest，在修改状态前拒绝 range 与 descriptor 冲突，并通过 `ProtocolFingerprint` 暴露确定性指纹。

`NetworkWireProtocol.HeaderLength` 为 21 字节。`NetworkFrameCodec` 在反序列化前校验 magic、header length、flags、channel、reserved byte、sequence、payload length 和 checksum。FNV-1a checksum 只检测偶发损坏和 parser 分歧，不是 MAC。

每个 transport 和 endpoint 都有一个由 composition 选定的 owner thread。纯 Core transport 可以选择任意 owner thread。Unity adapter 持有 Unity 与 SDK 对象，因此使用 Unity main thread。调用、callback、polling 和 shutdown 都应留在 owner thread，除非 API 明确说明其他线程规则。

## 第一个工作流

典型 Runtime session 按以下顺序启动：

1. 创建 `NetworkMessageCatalog`，注册全部 protocol manifest。
2. 在组合根创建所选 adapter 和 endpoint。
3. 配置 channel 支持、payload budget、validation、replay policy、rate limit 和 payload protection。
4. 注册 message handler，并持有对应 lease。
5. 在 owner thread 上执行 update 与 polling。
6. 反向执行 teardown：注销 handler、停止 transport、归还 buffer、释放 endpoint 与 adapter。

完整的 adapter 示例见 [LiteNetLib 指南](Unity.Runtime/Adapters/LiteNetLib/README.SCH.md)，完整运行时规则见 [Runtime 契约](Documentation~/RuntimeContracts.SCH.md)。

## 生命周期与线程

`NetworkBufferPoolInstance` 持有 pooled storage。每次 `Get` 返回一个 generation-checked lease，只能正确 dispose 一次。复制值共享同一 lease identity，释放任意副本都会使其他副本失效。同一个 lease 不得并发读写。

`NetworkRuntimeContext` 必须显式创建，在 `Build()` 前接收 service，之后冻结。adapter instance 持有自己的 runtime context、connection wrapper、callback binding、有界可变状态和 shutdown。实现不提供 static adapter accessor。

Replication 与 simulation history 都由 instance 持有。`LockstepManager<TInput>` 和 `DesyncDetector<THasher>` 把构造线程记录为 owner。Editor 与 Development build 会拒绝错误线程调用。Release 热路径不增加 lock 或 queue。

## 诊断与限制

Core 通过 `INetworkingDiagnostics` 暴露诊断接口，不引用 Unity 或具体 logging backend。`NetworkingLogWriterAdapter` 将该契约映射到共享 `ILogWriter`。普通 sink 异常会被隔离，不能改变模拟或注册表状态。`OutOfMemoryException` 会继续传播给 host。

`NetworkCapabilityProbe` 在固定 workload 上测量 checksum、copy 和 pool 操作。分数是硬件分类的诊断输入，不代表端到端网络吞吐。生产预算必须基于实际 transport、serializer、backend、payload 分布和目标 Player 的测量结果。

## 验证

在仓库根目录运行：

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.Networking.Tests.Editor' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/networking-editmode-sch'
```

可选 serializer 与 provider 测试只在依赖包和 define constraint 激活后运行。Player、IL2CPP、backend interoperability、packet loss、shutdown 和 long-running soak 仍属于发布验证。

## 文档

- [Runtime 契约](Documentation~/RuntimeContracts.SCH.md)
- [Transport 与 serializer 集成](Documentation~/TransportAndSerialization.SCH.md)
- [LiteNetLib adapter](Unity.Runtime/Adapters/LiteNetLib/README.SCH.md)
- [LAN host permissions](Unity.Runtime/Platform/Permissions/README.SCH.md)
