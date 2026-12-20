# Runtime 契约

[English](RuntimeContracts.md) | 简体中文 | [包入口](../README.SCH.md)

本文记录 Runtime、Editor、adapter、测试和协议发布必须共同遵守的稳定规则。

## Protocol 身份

一个 `NetworkProtocolManifest` 拥有一个 message range，并包含完整的 `NetworkMessageDescriptor`。注册时先校验整个 candidate，再修改 catalog。range 或 descriptor 冲突会返回 `false`，不会部分发布；重复注册相同定义仍是幂等操作。

Manifest fingerprint 基于 message ID、contract ID、owner、schema hash、channel、payload budget 和 protocol identity 计算。Free-form metadata 单独报告，不参与兼容性判断。Fingerprint 相同只证明 schema agreement，认证仍是独立边界。

## Frame 与校验顺序

稳定帧以 `CN` 开始，随后依次是 header length、flags、message ID、channel、零值 reserved byte、sequence、payload length 和 checksum。Header 为 21 字节，使用 little-endian。

按以下顺序校验：

1. 解析固定 header，拒绝非法 length、flags、channel、reserved byte 和 checksum。
2. 按 catalog descriptor 校验 message ID 与 payload size。
3. 应用逐消息 direction 与 security policy。
4. 应用 rate limit 和 replay protection。
5. 只反序列化已经通过校验的 payload。

`MessageSecurityPolicyRegistry` 可以要求已认证连接、加密 transport 或签名 payload。无法满足要求的帧会被拒绝。只有安装 protector 时 `RequireSignature` 才成立，只有 transport 报告 `IsEncrypted` 时 `RequireEncryptedTransport` 才成立。

## 安全边界

`NetworkSecurityPipeline` 组合 rate limit、replay protection 和 signing。`HmacSha256NetworkMessageSigner` 认证稳定 wire header 与 payload，要求至少 32 字节 key material，并排除 transport-local connection 与 player identity。

Session 或 peer key 必须在本包之外派生、显式轮换并最终释放。Frame checksum 不能替代 MAC。密钥保存、交换与吊销交给经过目标平台验证的安全边界。日志和 diagnostics 必须脱敏 key、token、payload、account ID 和 remote error body。

## Buffer、Pool 与所有权

`NetworkBufferPoolInstance` 持有 retained storage。`NetworkBuffer` 是 generation-checked lease，所有副本共享同一 identity。释放任一副本会使全部副本失效。每个 buffer 只能在 owner 的生命周期路径上归还一次。

`NetworkBufferPoolInstance.GetMemorySnapshot()` 报告 pool count、capacity、admission 和 reuse counter。`TrimIdleStep(targetIdleCount, maxWork)` 以有界工作量释放 idle buffer。敏感字节清理必须显式执行，并会产生 CPU 成本。

`NetworkMessageCatalog` 属于 cold-start state。流量开始前注册 manifest，session teardown 时清理。`RateLimiter` 持有 per-connection token state，断线时移除 peer 并清理 idle entry。`NetworkReplayGuard` 持有有界 per-connection stream window，shutdown 时清理。

## Runtime profile

`NetworkRuntimeProfile` 组合三条独立轴：

| 轴 | 取值 |
| --- | --- |
| `NetworkPerformanceTier` | `Low`、`Medium`、`High`、`Server` |
| `NetworkSessionScale` | `Coop`(8)、`Room`(32)、`Battle`(128)、`Massive`(1024) |
| `NetworkEndpointRole` | `Client`、`ListenHost`、`DedicatedServer` |

容量取 tier 与 session 要求中较大的一项。速率只来自 tier。Server 派生 `NetworkSessionTuning`，client 使用 `min(local, server)` 作为上限。`Massive` 与 `ListenHost` 的组合会被拒绝，因为玩家主机无法安全承接这一连接规模。

`NetworkConstants` 只包含协议不变量和基准值。`NetworkDeploymentDefaults` 保存每个 composition 的 connection count、tick rate、send rate、MTU、buffer 和 pool 预算。不要修改进程级常量来适配单个游戏。

`NetworkCapabilityProbe.Measure(NetworkProbeParameters)` 对 MTU 大小和 64 KiB 两类 payload 执行固定 workload。返回的 `NetworkCapabilityScore` 携带产生该分数的参数 identity。只有参数 identity 与阈值表匹配且 scripting backend 相同时，分数才可比较。应按安装缓存分数，并在目标设备档位上校准阈值。

## 确定性模拟

`IDeterministicSimulation<TInput, TState>` 使用固定步长。`TInput` 和 `TState` 必须是 unmanaged。模拟结果只能是 state 与 input 的纯函数，state equality 用于 reconciliation。固定 delta 必须编码进 `TInput`，不能传 variable frame time。

`LockstepManager<TInput>` 与 `DesyncDetector<THasher>` 都是 single-owner object，callback 在 owner thread 同步执行。Editor 与 Development build 会拒绝错误线程调用。

`DesyncDetector.EvaluateRemoteHash` 返回 `HashMatch`、`HashMismatch`、`FrameUnavailable` 或 `Expired`。只有确认的 mismatch 才触发 `OnDesyncDetected`。Unavailable 与 expired 是 blind spot，不代表同步成立。

## 长期运行契约

Replication tick 是 32 位 modular counter。所有 elapsed 比较使用 `NetworkTickMath`。`NetworkReplicatedObject.NEVER_SENT` 为 `-1`，写入 wrapped tick 前必须调用 `NetworkTickMath.AvoidSentinel`。

Rollback frame index 是另一套契约。它用于 ring buffer 索引，到 `int.MaxValue` 时 fail fast，必须重新同步后才能继续推进。

周期回收必须显式执行。每个 network tick 轮询一次未完成 fragment group。断线与 shutdown 时，移除该 connection 或 session 持有的 rate-limit、replication、acknowledgement、catalog 和 handler state。`NetworkMaintenanceCoordinator` 提供周期性清理与连接级清理的有界编排入口。

## 持久化

Core、Unity Runtime、pool、catalog、profiler 和 simulation helper 不会自动写文件或 Unity preference store。Runtime cache 属于可重建状态，owner 必须清理。

`NetworkBootstrapPreset` 是用户创建、由项目选择存放路径的 `ScriptableObject`。经过明确批准的 Windows LAN host 请求可以修改项目外的操作系统防火墙规则。可选 backend 调用可能在服务端创建 session、match、ticket 或 account。Retention 与删除策略仍由产品和 backend 负责。
