# CycloneGames.Choreography.AssetManagement

[English](README.md) | 简体中文

## 功能与边界

本包把 Choreography 资源加载连接到 `CycloneGames.AssetManagement`。
`AssetManagementResourceProvider` 同时实现 `IResourceProvider` 与 `IUnityChoreographyResourceResolver`，
所以同一个 provider 既能拥有 preload lease，也能把已加载 Unity 对象提供给动画、音频或其他表现 adapter。

本包不负责调度，也不拥有 Playable graph。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.choreography.asset-management`。当前工程使用
Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.choreography.asset-management` |
| Runtime 程序集 | `CycloneGames.Choreography.AssetManagement` |
| 直接依赖 | `com.cyclone-games.choreography`、`com.cyclone-games.asset-management` |
| Runtime 命名空间 | `CycloneGames.Choreography.AssetManagement` |

AnimationRuntime 采样已加载 clip 时，再安装 `com.cyclone-games.choreography.animation-runtime`。

## 快速开始

用显式 owner 与有界 retained request 数创建 resource provider，再注册到 Choreography：

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.AssetManagement;

var resources = new AssetManagementResourceProvider(
    assetPackage,
    owner: "Choreography.World.12",
    maximumRetainedRequestCount: 4_096);

var registry = new ChoreographyProviderRegistry();
registry.RegisterResources(resources);
```

Choreography preload 调用 `Load` 并保留返回的 `IChoreographyResourceHandle`。Presentation adapter 只在
lease 活跃期间调用 `TryGetAsset`。

## 核心概念

`ChoreographyResourceReference.Address` 映射为 AssetManagement location。
`ChoreographyResourceReference.Tag` 映射为 AssetManagement bucket。`Provider` 与 `Group` 仍是
Choreography 路由元数据。

同一 reference 的重复 load 共享一个 backend handle 和一个 retained entry。最后一个 lease 释放后，
backend handle 才会 dispose。

默认构造函数上限为 `4_096`，绝对上限为 `65_536`。显式数量必须大于 0 且不超过绝对上限。

## 首个工作流

1. 创建或取得已初始化的 `IAssetPackage`。
2. 用 owner identity 构造 `AssetManagementResourceProvider`。
3. 注册为 Choreography resource provider。
4. 让 Choreography preload 保留 resource handle。
5. 通过 `TryGetAsset` 提供已解析 clip 或其他 Unity asset。
6. 停止 playback 并清理 presentation backend。
7. 释放 Choreography resource handle。
8. Dispose provider，或调用 `ReleaseAll`。

无锁 lease 模型与释放顺序见 [资源所有权](Documentation~/ResourceOwnership.SCH.md)。

## 生命周期与线程

加载、完成观察、解析与释放都绑定主线程。`TryGetAsset` 不发起加载，只执行 dictionary lookup，并检查
backend 完成状态与类型。

本包不创建 worker thread，也不持有后台 continuation。

## 性能与容量

已有 reference 的 `Load` 执行一次 dictionary lookup。新 reference 会分配 retained entry 与 backend load
handle。`TryGetAsset` 不增加 string formatting 或集合扫描。

Retained-request ceiling 限制 bridge dictionary 增长，不替代 AssetManagement provider 自己的 cache 与
memory budget。

## 诊断与限制

`GetMemoryStats()` 报告 retained request、active lease、pending load、峰值、backend request/reuse、
failure、rejection 与 release 计数。

Ceiling rejection 或 backend null handle 会返回终态 failed handle。对它调用 `Release` 安全且无副作用。

## 验证

| 程序集 | 覆盖范围 |
| --- | --- |
| `CycloneGames.Choreography.AssetManagement.Tests.Editor` | Pending completion、共享 lease、failed handle 与容量拒绝 |
| `CycloneGames.Choreography.Integration.Tests.PlayMode` | AnimationRuntime cache 清理先于 backend release |

在 EditMode 运行包级套件，在 PlayMode 运行集成套件。
