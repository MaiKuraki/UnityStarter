# CycloneGames.AnimationRuntime.Networking

[English](README.md) | 简体中文

| | |
| --- | --- |
| 包 | `com.cyclone-games.animation-runtime-networking` |
| Unity | 2022.3 或更高 |
| Core 程序集 | `CycloneGames.AnimationRuntime.Networking.Core` |
| Unity 程序集 | `CycloneGames.AnimationRuntime.Networking.Runtime` |
| 依赖 | AnimationRuntime、Networking、Hash |

## 特性与边界

本包同步稳定的 animation intent 与权威整数时间，提供：

- 以稳定 animation definition ID 为键的内容 catalog；
- 使用显式 wire 值的 handshake 与 intent protocol；
- authority、predicted owner、remote replica 与 dedicated server 的 role projection；
- 基于 `INetworkMessageEndpoint` 的 endpoint adapter；
- 把 projection intent 应用到已有 `AnimationRuntimeGraph` 的 presenter。

本包不复制姿势、Playable、骨骼 Transform、`AnimationPlaybackHandle`、graph slot 或 Unity object identity。它不加载
clip，也不拥有 asset lease。

## 安装与依赖

安装 `com.cyclone-games.animation-runtime-networking`。Package Manager 会解析：

- `com.cyclone-games.animation-runtime`；
- `com.cyclone-games.networking`；
- `com.cyclone-games.hash`。

Core assembly 不引用 Unity engine。Runtime 与 EditorRuntime assembly 包含 Unity catalog asset 与 presenter 集成。

可选宿主适配包：

- `com.cyclone-games.gameplay-framework-animation-runtime-networking`；
- `com.cyclone-games.gameplay-abilities-animation-runtime-networking`。

## 快速开始

用稳定 authoring key 构建本地内容 catalog：

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Networking;
using UnityEngine;

// Editor 或 Runtime authoring。创建的 asset 仍需正常持久化。
var asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
asset.Configure(new[]
{
    new AnimationNetworkClipAuthoringEntry
    {
        StableKey = "Character.Attack",
        Revision = "3",
        ClipReference = AnimationClipReference.FromLocation("Characters/Attack"),
        Layer = 1,
        Loop = AnimationLoopMode.Clamp,
        Speed = 1f,
        RootMotionPolicy = new AnimationRootMotionPolicy(
            AnimationRootMotionMode.Provide,
            RootMotionAxis.Horizontal,
            0.8f,
            0f)
    }
});

AnimationNetworkRuntimeContentCatalog catalog = asset.BuildCatalog();
```

两端使用相同 stable key 与 catalog 内容。内容不匹配时 handshake 会拒绝连接。

## 核心概念

### 内容身份

`AnimationNetworkContentCatalogBuilder` 从 definition kind 与序数 stable key 派生非零 `AnimationDefinitionId`。
Revision 与语义变化更新 `ManifestHash`，不改变 definition identity。

Catalog 覆盖 gameplay binding、layer、section、loop、Q16 speed 与 root-motion 语义。构建完成后不可变，并按
definition identity 排序。

Unity clip reference 保存在 `AnimationNetworkContentCatalogAsset`。它只属于本地进程，不进入 wire contract。

### Intent

`AnimationNetworkIntent` 携带：

- stream epoch 与 intent generation；
- entity 与稳定 definition identity；
- 权威 start tick 与 Q16 tick fraction；
- Q16 speed 与 Q8 weight；
- loop 与 section；
- source command correlation；
- operation 与 role flags。

Intent payload 为 48 bytes。Codec 使用显式 little-endian 字段，并拒绝错误长度、未知 enum 值、非零 reserved byte
与不一致 operation。

### Role projection

| Role | 表现 | Root motion | Clip gameplay event |
| --- | --- | --- | --- |
| `Authority` | 是 | 是 | 是 |
| `OwnerPredicted` | 是 | 是 | 否 |
| `RemoteReplica` | 是 | 否 | 否 |
| `DedicatedServer` | 否 | 否 | 否 |

`AnimationNetworkRoleProjection` 每个 generation 只接受一次。重复投递幂等；同一 generation 的冲突 payload、旧
generation 或旧 epoch 均 fail closed。

## 第一个工作流

1. 构建并持久化 `AnimationNetworkContentCatalogAsset`。
2. Handshake 时交换 protocol、schema 与 catalog fingerprint。
3. 在本地 catalog 中解析收到的 definition ID。
4. 通过宿主 asset 层解析对应 `AnimationClipReference`。
5. 用 `AnimationRuntimeNetworkPresenter` 应用 projection intent。
6. 关闭 graph 或释放 clip lease 前停止表现。

Presenter 只对已有 graph 解析本地 clip。它不加载 asset，也不 retain clip。

Remote presentation 会 suppress root motion，并关闭 graph clip-event dispatch。Role projection 允许时，
Authority 保留两者。

## 渐进教程

### 增加第二个 intent operation

同一 stream epoch 使用更新 generation 发送 update。Role projection 接受新 payload，旧 payload 后到时会拒绝。

### 替换 epoch

新 epoch 开始时，presenter 先调用 `StopAll()`，再接受新 epoch 的表现。旧 intent 不会修改新 stream。

### 绑定 Transport

`AnimationNetworkEndpoint` 在调用 `IAnimationNetworkEndpointSink` 前校验 role、direction、channel、authenticated
peer 与 handshake 状态。Endpoint 具有 owner-thread affinity。Transport callback 必须回到该线程；本包不创建
worker、queue 或 transport 生命周期。

## 生命周期与线程

- 在冷路径的 authoring 或 scene load 阶段构建 catalog。
- Handshake 时保持 catalog 与 protocol fingerprint 可用。
- 在 owner thread 上 tick endpoint 与 presenter。
- Dispose AnimationRuntime graph 前清理 presenter 状态。
- 清理 runtime cache 后才能释放 clip lease。

Role projection 与 wire codec 不含 Unity serialization contract。

## 性能与容量

- Catalog 构建位于冷路径。
- Catalog lookup 在 identity-sorted 连续数组上执行二分查找。
- Intent encode、decode 与 duplicate projection 在构造后不分配。
- Evidence suite 使用 `ProfilerRecorder` 测量 warm catalog lookup、48-byte decode 与 duplicate projection。
- Protocol 使用固定大小的显式值，不携带 Unity object reference。

这些检查只覆盖分配行为。Transport latency 应在所选网络栈上单独测量。

## 诊断与限制

Role、direction、channel、authentication 或 handshake 状态无效时，endpoint 在进入 sink 前拒绝消息。Projection
报告 duplicate、conflict、stale epoch 与 unknown definition 状态。

Presenter 报告 intent 是否已应用。宿主应结合该结果、catalog 与 graph 状态处理失败，不要解析日志文本。

修改协议时，必须协调字段与消息值变更，并同时迁移两端。

## 可选集成

Networking 可以通过独立可选包为 GameplayFramework 与 GameplayAbilities 表现层提供数据。由这些适配层决定玩法
authority 如何映射 entity identity。基础包只处理稳定 animation definition 与 projected role。

## 验证

运行：

```text
CycloneGames.AnimationRuntime.Networking.Tests.Editor
CycloneGames.AnimationRuntime.Networking.Tests.EditorRuntime
CycloneGames.AnimationRuntime.Networking.Tests.Evidence
CycloneGames.AnimationRuntime.Networking.Tests.PlayMode
```

PlayMode suite 使用真实 `AnimationRuntimeGraph` 验证 epoch 替换与表现层关闭。
