# CycloneGames.GameplayFramework

[English](README.md) | 简体中文

`CycloneGames.GameplayFramework` 为 Unity 游戏提供 World 所有权、Actor 生命周期、玩家准入、Possession、Match State、Camera 组合和可选集成的运行时基础。

## 特性

- `GameInstance` 持有一个活动 `World`，并管理 LocalPlayer slot 与 World 启停事务。
- `World` 持有或注册 Actor，提供 authority-aware 查询，并分发 Actor 的 primary Tick phase。
- `GameMode`、`GameSession`、`PlayerController`、`Pawn`、`PlayerState` 和 `GameState` 覆盖常见参与者与比赛流程。
- `CameraManager` 为本地玩家组合 CameraMode、post-processor、混合和 camera-output 所有权。
- Editor 工具提供 World 检查、Camera 诊断、authoring 校验和 Play Mode 生命周期控制。
- AssetManagement、Factory、GameplayAbilities、GameplayTags、Networking、Navigathena 与 Cinemachine 通过可选包接入，不会把依赖加入基础运行时。

本包不提供输入绑定、角色移动、物理、网络传输或存档格式。这些系统应通过接口和 adapter package 组合。

## 安装

使用 Unity Package Manager 安装 `com.cyclone-games.gameplay-framework`。本包支持 Unity `2022.3`，并声明以下依赖：

| Package | Version |
| --- | --- |
| `com.unity.mathematics` | `1.3.3` |
| `com.cysharp.unitask` | `2.5.0` |
| `com.cyclone-games.logging` | `1.0.0` |

若使用 embedded package，请将 `CycloneGames.GameplayFramework` 和全部声明的依赖包放在项目 `Assets` 目录下。

使用其中类型的项目 assembly 必须引用对应 assembly：

| Assembly | 用途 |
| --- | --- |
| `CycloneGames.GameplayFramework.Runtime` | Actor、World、Controller、Camera 和 Unity gameplay 类型 |
| `CycloneGames.GameplayFramework.Core` | 不依赖引擎的 roster、match、login、limits 与 snapshot 值 |
| `CycloneGames.GameplayFramework.Editor` | Editor-only Inspector 与窗口 |

Integration assembly 保持 opt-in。需要 Core 类型或可选 adapter 时，请遵循[程序集与生命周期契约](Documentation~/ArchitectureAndRuntimeLifecycle.SCH.md)。

## 快速开始

运行上下文：以下步骤在 Unity scene 中准备一个 Standalone World。

1. 创建 Prefab，根节点分别包含且仅包含一个 `GameMode`、`PlayerController`、`Pawn` 与 `PlayerState` 子类。`CameraManager` 和 `SpectatorPawn` 可选。
2. 使用 `Create > CycloneGames > GameplayFramework > WorldSettings` 创建 WorldSettings asset，并指定必需的 Prefab class。
3. 创建常驻 cleanup root，添加 `GameplayWorldTerminalCleanupOwner`。容量应覆盖可能等待 terminal retry 的 GameInstance 数量。
4. 在另一个根节点添加 `GameplayWorldHost`，指定 cleanup owner 与 WorldSettings asset，然后选择 net mode 和 local-player count。
5. 进入 Play Mode。Host 会创建一个 GameInstance，并启动对应 World。

示例场景位于独立的 [CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.SCH.md) 包：

```text
Samples/Sample.PureUnity/Scene/UnitySampleScene.unity
```

启动完成后，`GameInstance.CurrentWorld` 非空，World 为 `Playing`，GameMode 正在运行，每个已配置的 local slot 都关联到 PlayerController。非 Spectator 的本地参与者也具有 PlayerState 和被 Possess 的 Pawn。

## 核心概念

`GameInstance` 是应用生命周期 owner。它记录创建线程，同一时间只接受一个活动 World。启动另一个 World 前，应先停止或 Dispose 当前 World。

`World` 是 gameplay scope。它持有通过 `SpawnActor` 或 `SpawnActorDeferred` 创建的 Actor，也可以注册外部持有的 Actor，但不接管其 GameObject 生命周期。它同时提供 authority-aware 查询。

`Actor` 通过 `BeginPlay` 与 `EndPlay` 参与 World 生命周期。Primary Actor Tick 可选，使用 `Update`、`FixedUpdate` 或 `LateUpdate` 之一；它不会替代物理、动画或自定义模拟循环。

参与者流程按职责拆分。`GameMode` 执行权威登录策略，`GameSession` 管理 roster，`PlayerController` 管理 Possession，`PlayerState` 标识参与者，`GameState` 持有已提交的 match state。

本地 Camera 流程独立于 Possession。Local PlayerController 可以持有 CameraManager，而 camera target 与 CameraMode stack 分别解析。

所有 GameInstance、World、Actor、session 和 camera 的 live state 修改都必须在各自捕获的 owner thread 执行。Unity 组合应在主线程创建和使用这些对象。其他线程必须先 marshal，再修改状态。

## 第一个工作流

以下 Runtime `Actor` 参与 World 的 Update Tick，并且只在 World playing 时旋转。

```csharp
using CycloneGames.GameplayFramework.Runtime;
using UnityEngine;

public sealed class RotatingActor : Actor
{
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    [SerializeField, Min(0f)] private float degreesPerSecond = 45f;

    protected override void Awake()
    {
        base.Awake();
        ConfigureActorTick(
            ActorTickPhase.Update,
            startWithTickEnabled: true);
    }

    protected override void Tick(float deltaSeconds)
    {
        if (rotationAxis.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        transform.Rotate(
            rotationAxis.normalized,
            degreesPerSecond * deltaSeconds,
            Space.Self);
    }
}
```

将该组件添加到 scene GameObject。World 会在 Tick dispatch 启用前发布 `BeginPlay`。禁用组件或调用 `SetActorTickEnabled(false)` 会暂停该 Actor，但不会把它移出 World。

独立的 [CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.SCH.md) 包中的可编译版本位于 `Samples/Sample.PureUnity/UnitySampleRotatingActor.cs`。

## 渐进教程

先阅读架构与所有权模型：

- [架构与 Runtime 生命周期](Documentation~/ArchitectureAndRuntimeLifecycle.SCH.md)
- [游戏状态、Possession 与 Camera](Documentation~/GameplayStateAndCamera.SCH.md)
- [集成、诊断与验证](Documentation~/IntegrationsDiagnosticsAndValidation.SCH.md)

[CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.SCH.md) 包中的 Camera 示例包含第一人称、Orbital、第三人称跟随和碰撞后处理：

```text
Samples/Sample.CameraModes/
```

VContainer 组合示例位于 [CycloneGames.GameplayFramework.Sample.VContainer](../CycloneGames.GameplayFramework.Sample.VContainer/README.SCH.md)。

若直接组合 `GameInstance` 而不使用 `GameplayWorldHost`，应用需要创建 GameInstance、通过 `GameInstance.Tick` 转发所需 Unity phase，并让 composition root 存活到 terminal cleanup 完成。完整契约见架构文档。

## 生命周期与线程

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Initializing: StartWorldAsync
    Initializing --> Playing: startup commits
    Initializing --> Stopping: cancellation or failure
    Playing --> Stopping: stop, travel, or dispose
    Stopping --> Stopped: Actor and gameplay cleanup completes
    Stopped --> Disposed: owned resources release
    Disposed --> [*]
```

Stopping 可重试。失败的 stage 会继续保持所有权，直到同一 owner thread 重试完成。销毁 `GameplayWorldHost` 时，未完成清理的 GameInstance 会交给 `GameplayWorldTerminalCleanupOwner`。

## 诊断

Editor 工具位于 `Tools > CycloneGames > GameplayFramework`：

- `World Debugger` 显示 World 状态、participant 状态、Actor admission counters、Tick counts 和分页 Actor registration。
- `Camera Debug Window` 在 Play Mode 按配置频率采样 Camera 状态，并报告 blend 与 motion alert。
- `Project Validation` 检查 WorldSettings asset 和 loaded-scene Host 配置。

诊断工具只负责观测。发布前应使用目标设备上的 Profiler 采集证据。

## 验证

修改 runtime 或 Editor 行为后，运行以下 EditMode assembly：

```text
CycloneGames.GameplayFramework.Core.Tests.Editor
CycloneGames.GameplayFramework.Tests.Editor
```

生命周期测试在 PlayMode 运行：

```text
CycloneGames.GameplayFramework.Tests.PlayMode
```

安装对应依赖后，还应运行可选 integration assembly。缺少可选依赖时，Core、Runtime 与 Editor assembly 仍应正常编译。
