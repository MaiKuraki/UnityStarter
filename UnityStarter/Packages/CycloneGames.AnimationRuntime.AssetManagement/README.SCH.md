# CycloneGames.AnimationRuntime.AssetManagement

[English](README.md) | 简体中文

| | |
| --- | --- |
| 包 | `com.cyclone-games.animation-runtime-asset-management` |
| Unity | 2022.3 或更高 |
| Runtime 程序集 | `CycloneGames.AnimationRuntime.Integrations.AssetManagement` |
| 依赖 | AnimationRuntime、AssetManagement、UniTask |

## 特性与边界

本包把 `AnimationClipReference` 的 location 连接到 `CycloneGames.AssetManagement` 中由调用方持有的 clip lease。

本包提供：

- 每个不同 `AssetRef<AnimationClip>` 共享一个 backend handle；
- 多个动画消费者之间的本地 retain count；
- 基于已完成 lease 的同步 `IAnimationClipResolver`；
- 用于 resident 与失败诊断的 scope snapshot；
- native Playable 缓存与 backend handle 的明确释放顺序。

应用拥有 `IAssetPackage`。AnimationRuntime 只借用已解析的 `AnimationClip`。两个包都不接管 AssetManagement
package 本身的所有权。

## 安装与依赖

安装 `com.cyclone-games.animation-runtime-asset-management`。Package Manager 会解析：

- `com.cyclone-games.animation-runtime`；
- `com.cyclone-games.asset-management`；
- `com.cysharp.unitask`。

Package 嵌入 `Assets` 时，所有依赖应位于同一 Unity 工程。Runtime assembly 使用显式 assembly reference，并设置
`autoReferenced: false`。

## 快速开始

按真实 owner 生命周期创建一个 scope，retain 所需 clip，再创建 resolver：

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Integrations.AssetManagement;
using CycloneGames.AssetManagement.Runtime;
using UnityEngine;

// Runtime composition. package 与 graph 由宿主拥有。
var scope = new AnimationClipAssetScope(
    package,
    AnimationClipAssetScopeKind.Actor,
    owner: "AnimationRuntime.Actor.42",
    bucket: "Animation.Actor.42",
    tag: "Animation.Locomotion");

var clipRef = new AssetRef<AnimationClip>("Characters/Hero/Run.anim");
AnimationClipLeaseStatus status =
    scope.TryRetain(in clipRef, out AnimationClipLease lease);

if (status == AnimationClipLeaseStatus.Acquired
    || status == AnimationClipLeaseStatus.Reused)
{
    var resolver = new AssetManagementAnimationClipResolver(scope);
    if (resolver.TryResolve(
        new AnimationClipReference(clipRef.Location),
        out AnimationClip clip))
    {
        graph.BeginPlayback(
            new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
    }
}
```

`owner`、`bucket` 与 `tag` 是显式 scope 元数据。不要把它们当作共享 singleton 名称。

## 核心概念

### Scope

`AnimationClipAssetScope` 拥有本地 lease 及对应 AssetManagement handle。scope 开始关闭后进入终态，不再接受新的
retain。

Scope kind 表示所有权层级：

| Kind | 常见 owner |
| --- | --- |
| `Profile` | 账号或玩家 profile |
| `WorldSession` | Scene、match 或 world session |
| `Actor` | Character 或 spawn actor |

### Lease

`AssetRef<AnimationClip>` 按 `Location` 判等。同一 location 的重复 retain 共享 backend handle，并增加本地
retain count。

Editor GUID 不是 runtime lease key。嵌入式 animation clip 绕过 AssetManagement，其生命周期仍由调用方负责。

### Resolver

`AssetManagementAnimationClipResolver.TryResolve()` 读取当前 scope 状态，是同步查询，不启动加载。缺失、pending、
faulted、canceled、null、released 与 disposed clip 均 fail closed。

## 第一个工作流

1. 在 playback 前获取 animation clip lease。
2. 把 clip 解析进 `AnimationClipRequest`。
3. 在 `AnimationRuntimeGraph` 中启动并更新 playback。
4. 停止 playback 并调用 `ClearCachedPlayables()`。
5. 释放 lease 或关闭 scope。

Cache clear 必须先于 lease release。`StopAll()` 会有意保留休眠 native Playable；先释放 AssetManagement handle
可能留下仍引用 clip 的 Playable。

```csharp
graph.StopAll();
graph.ClearCachedPlayables();
scope.Dispose();
```

使用 caller-owned graph 时，先调用 `AnimationRuntimeTree.ClearCachedPlayables()` 并 dispose tree，再释放 lease。

## 渐进教程

### 增加第二个 owner

每个 owner 可以 retain 同一个 `AssetRef<AnimationClip>`。Scope 保持一个 backend handle，并为第二个 lease 增加本地
retain count。

### 查看 resident 状态

`scope.GetSnapshot()` 提供本地与 distinct lease 数、pending 与 ready clip 数、峰值 resident、backend request 与
reuse、rejected request 与 release failure。

可用快照发现未释放 lease 的 owner。不要把它作为逐帧 profiling 数据源。

### 处理关闭失败

Backend `Dispose()` 失败时，所有权边保持有效。Backend 恢复可用状态后，重试同一 lease release 或 scope closure。

## 生命周期与线程

- 在 Unity 主线程获取、解析与释放 lease。
- 不要从 job 或 worker thread 并发修改同一个 scope。
- Lease 属于签发它的 scope。
- Scope closure 拒绝新 retain，并在 backend 允许时释放剩余本地所有权。
- 销毁 owner GameObject 或 session 前关闭或 dispose scope。

AnimationRuntime 的稳态 `Commit` 不查询 lease map，也不调用 AssetManagement。

## 性能与容量

Lease lookup、retain 与 release 属于冷路径。引用活跃期间才存在 lease dictionary。Native cache clear 的工作量受
AnimationRuntime 固定层数与 playback 拓扑限制。

本包没有帧时间基准。若 AssetManagement backend 的 I/O 或 resident object 成本属于性能预算，应单独测量该 backend。

## 诊断与限制

Scope snapshot 提供：

- 本地与 distinct lease 数；
- pending、ready 与 failed clip 数；
- 本地与 distinct 峰值；
- backend request 与 reuse 数；
- rejected request 与 release failure 数。

无法安全提供 live clip 的状态全部 fail closed。Backend 特有日志应写入 AssetManagement 实现，不要根据 resolver
miss 推断具体 I/O 故障。

## 可选集成

本包不依赖 `CycloneGames.AnimationRuntime.Networking` 或 `CycloneGames.AnimationRuntime.Timeline`。Networking
presenter 通过本 scope 解析 clip 时，lease 仍由宿主拥有；Timeline 用户必须在关闭 scope 前清理 runtime tree
cache。

## 验证

运行：

```text
CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests.Editor
CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests.PlayMode
```

Provider 相关的 Player 测试应验证停止 playback、清理 native cache 与关闭 scope 后的 backend handle 数量。
