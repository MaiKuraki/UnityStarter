# 架构

[English](Architecture.md) | 简体中文 | [SceneManagement](../README.SCH.md)

## 场景分层

- `PersistentScene`：会话期永不卸载的兜底场景，保持光照中立。
- `StreamingScene`：可切换的大场景，同一时刻最多一个激活。
- `SubScene`：归属于某个 StreamingScene 的分层内容；不改变 Active Scene，且先于所属场景卸载。

## 组件

```mermaid
flowchart TD
    App["组合根（AOT）"] --> Flow["SceneFlow<br/>同一时刻一个切换 / 两阶段取消 / 提交点"]
    Flow --> Persistent["IPersistentSceneProvider"]
    Flow --> Lease["ISceneLeaseProvider"]
    Flow --> Life["ISceneLifecycleRegistry"]
    Flow --> Pres["ISceneTransitionPresenter"]
    Flow --> Mem["ISceneMemoryReclaim"]
    Flow --> Diag["ISceneFlowDiagnostics"]
    Lease --> AM["Integrations.AssetManagement"]
    Persistent --> Host["SceneRootHost"]
    Life --> Hot["项目策略实现（可热更）"]
    Pres --> Hot
    Mem --> Hot
```

`SceneFlow` 是唯一会改写切换状态的入口；其余类型要么回答当前状态，要么替流程执行切换中的某一步。

## 引擎访问

- 流程逻辑只经 `Runtime/Internal/UnitySceneApiCompat.cs` 触达引擎。
- shim 用 `Scene` 相等性比较场景，负责场景创建与卸载、Active Scene 切换，并用 UniTask player loop 等待一次完整渲染帧。
- `Runtime/Flow` 允许一个 internal 引擎接缝（`ISceneFlowEngine`），其默认实现只调用 shim 与 Active Scene 策略。

## 所有权与线程

- 租约持有一个场景的 provider 句柄；释放走 provider 的卸载路径。
- `SceneRootHost`、`SceneLifecycleRegistry` 与 `SceneFlow` 由组合根显式持有与释放。
- 状态变更限定在创建线程并显式守卫。
- 包内不持有可变静态状态。

## 程序集边界

- 运行时程序集承载端口、流程、诊断与 shim，且不自动引用。
- Editor 程序集承载场景设置校验，仅限 Editor。
- 每个可选集成是独立程序集，由 define constraint 与 version define 成对门控。
- 每个测试范围是独立程序集；对本包之外的引用按同一规则门控。
