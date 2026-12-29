# CycloneGames.SceneManagement

[English](README.md) | 简体中文

面向 Unity 的 provider 中立场景流底座。`SceneFlow` 在常驻场景始终存活的前提下逐个切换 StreamingScene；资源提供方、
切换 UI 与场景策略由宿主项目通过端口注入。

## 特性

- 同一时刻只允许一个切换：可取消的提交前阶段 + 不可外部打断的提交阶段；提交步骤失败时按获取逆序释放本次切换已获取的资源，并落在常驻
  场景上且遮罩恢复。
- 常驻场景保证：任何时刻至少一个常驻场景已加载，StreamingScene 永不卸载它。
- 显式场景租约：`ISceneLeaseProvider` 以 Additive 加载并返回已完成激活的租约；释放走 provider 的卸载路径。
- Active Scene 策略：卸载前重新应用常驻场景，加载后应用目标场景。
- 端口全部非泛型，热更程序集实现它们时不会触发 AOT 泛型实例化；状态变更守卫到创建线程。
- AssetManagement、Logging、VContainer 可选集成位于独立程序集，由 define constraint 与 version define 门控。
- Editor 场景设置校验，对每一条被违反的不变量失败闭合。
- 核心运行时只依赖 `com.cysharp.unitask` 与 Unity 核心模块；不携带光照资产，也不改写 `RenderSettings`。

## 安装与依赖

安装 `com.cyclone-games.scene-management` 与 UniTask。嵌入安装时把包目录放在项目的 `Packages/` 下；外部安装时在宿主
清单中配置包来源。依赖版本以 package.json 为准。

### 核心程序集

- `CycloneGames.SceneManagement.Runtime`（`autoReferenced: false`）：端口、流程、诊断与 Unity API shim。
- `CycloneGames.SceneManagement.Editor`（`includePlatforms: ["Editor"]`、`autoReferenced: true`）：场景设置校验。
- `CycloneGames.SceneManagement.Integrations.AssetManagement`、`.Integrations.Logging`、`.Integrations.VContainer`
  （`autoReferenced: false`）：可选集成，各自由 `CYCLONEGAMES_HAS_<X>` 门控。

消费程序集必须在 asmdef 的 `references` 中列出 `CycloneGames.SceneManagement.Runtime`。

## 快速开始

1. 在 `ISceneLifecycleRegistry` 中为每个 sceneID 注册一个 `ISceneLifecycle`。
2. 在组合根创建流程，并确保常驻场景存在一次。
3. 用 `SwitchToAsync` 切换，并读取 `LastResult`。

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

var options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
var rootHost = new SceneRootHost();
var persistent = new PersistentSceneProvider(options, leaseProvider, rootHost, diagnostics);
var flow = new SceneFlow(
    leaseProvider,
    persistent,
    lifecycleRegistry,
    presenter,
    memoryReclaim,
    diagnostics,
    options);

await persistent.EnsureAsync(cancellationToken);
SceneTransitionResult result = await flow.SwitchToAsync("title", cancellationToken);
```

## 概念

- `PersistentScene`：会话期永不卸载的兜底场景，保持光照中立。
- `StreamingScene`：可切换的大场景，同一时刻最多一个激活。
- `SubScene`：归属于某个 StreamingScene 的分层内容；不改变 Active Scene，且先于所属场景卸载。
- 租约：对一个 provider 场景句柄的显式所有权。

## 生命周期与线程

提交前阶段显示遮罩并校验；提交阶段释放当前场景、回收内存、加载目标并进入目标。切换进行中再次调用返回
`ConcurrentTransition`。状态只在创建线程上改写；只读属性不加守卫且永不抛异常。

## 诊断与限制

`ISceneFlowDiagnostics` 观察切换与端口异常，不改写流程状态。本包不做内存快照、不做阈值判断、不缓存资源；内存回收端口
默认无操作。性能结论必须绑定目标硬件上的 Player 构建。

## 验证

- `CycloneGames.SceneManagement.Tests.Editor`
- `CycloneGames.SceneManagement.Editor.Tests.Editor`
- `CycloneGames.SceneManagement.Tests.PlayMode`

可选集成与性能测试程序集仅在对应依赖包已安装时编译。
`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` 校验当前打开的场景设置。

## 文档

- [概览](Documentation~/Overview.SCH.md)
- [架构](Documentation~/Architecture.SCH.md)
- [生命周期与提交点](Documentation~/LifecycleAndCommit.SCH.md)
- [常驻场景与 Active Scene](Documentation~/PersistentSceneAndActiveScene.SCH.md)
- [端口](Documentation~/Ports.SCH.md)
- [集成](Documentation~/Integrations.SCH.md)
- [迁移](Documentation~/Migration.SCH.md)
- [Overview](Documentation~/Overview.md)
