# CycloneGames.GameplayAbilities.Choreography

[English](README.md) | 简体中文

## 功能与边界

本包提供面向 `ChoreographyScheduler` 的 prediction-aware GameplayAbilities task。
`AbilityTask_PlayChoreography` 持有一个 scheduler instance id，并可将 timeline event 转发到所属
`AbilitySystemComponent`。

本包与 GameplayAbilities AnimationRuntime 分开安装，只使用直接 clip presentation 的项目不会引入
Choreography 依赖。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.gameplay-abilities-choreography`。当前工程
使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.gameplay-abilities-choreography` |
| Runtime 程序集 | `CycloneGames.GameplayAbilities.Choreography` |
| 直接依赖 | `com.cyclone-games.choreography`、`com.cyclone-games.gameplay-abilities`、`com.cyclone-games.gameplay-tags`、`com.cyclone-games.logging` |
| Runtime 命名空间 | `CycloneGames.GameplayAbilities.Choreography` |

Runtime 程序集引用 Choreography Core、GameplayAbilities Core 与 Runtime、GameplayTags Core 与 Logging
Core。

## 快速开始

从 ability 启动一个 scheduler instance，按需设置 callback 并激活 task。以下代码运行在 Runtime
ability 上下文：

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.GameplayAbilities.Choreography;

AbilityTask_PlayChoreography task = AbilityTask_PlayChoreography.PlayChoreography(
    this,
    choreographyScheduler,
    choreographyAsset,
    new ChoreographyPlayRequest(channel: 1));

task.OnCompleted = HandleChoreographyCompleted;
task.OnInterrupted = HandleChoreographyInterrupted;
task.OnChoreographyEvent = HandleChoreographyEvent;
task.Activate();
```

`PlayChoreography` 创建 task。`Activate` 订阅 scheduler event 并调用 `ChoreographyScheduler.Play`。

## 核心概念

Task 只保存自己的 scheduler instance id。通过同一 scheduler 启动其他 instance 不影响当前 task。
Cancellation 只停止捕获的 instance。

Prediction commit 不会重启 Choreography。Rollback 与重复 cancellation 最多停止捕获的 instance 一次。

可选 `Func<string, GameplayTag>` resolver 把 timeline event id 映射到所属 `AbilitySystemComponent` 的
GameplayEvent。Resolver 返回 `None` 时跳过转发。

`AbilityTask_PlayChoreography` 沿用仓库既有的 `AbilityTask_*` 族命名。

## 首个工作流

1. 创建宿主持有的 `ChoreographyScheduler` 并注册 provider。
2. 在 ability 中用 asset 与 request 调用 `PlayChoreography`。
3. 按需设置 completion、interruption 与 event callback。
4. 调用 `Activate` 获取一个 scheduler instance。
5. 从宿主 Runtime loop tick scheduler。
6. 自然完成时 `OnCompleted` 执行并结束 task。
7. Cancellation 或 prediction rollback 停止捕获的 instance。

Headless 与 Dedicated Server 可使用 null presentation provider，因为 Choreography Core 不依赖 engine。

Callback 与所有权矩阵见 [Prediction 与 event 契约](Documentation~/PredictionContracts.SCH.md)。

## 生命周期与线程

Task activation、scheduler mutation、callback 与 cancellation 在驱动 scheduler 的宿主 flow 上执行。
Task 不创建 worker thread，也没有逐帧 tick。

Callback 异常会记录日志。Completion 与 interruption cleanup 仍会执行。

## 性能与容量

Task activation 与 cancellation 不采样 playback，也不推进 scheduler。调用方持有的 scheduler 与 pooled
player 拥有 sample buffer 与 playback 状态。

## 诊断与限制

Scheduler、asset 或所属 AbilitySystemComponent 缺失时，task 记录一次 warning。Scheduler-local instance
id 不会写入 AbilitySystemComponent 状态或 wire data。

## 验证

`CycloneGames.GameplayAbilities.Choreography.Tests.Editor` 覆盖 prediction commit、重复 cancellation 与
callback failure cleanup。
