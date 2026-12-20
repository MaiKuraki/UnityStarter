# RPGFoundation 模块契约

[English](./ModuleContracts.md) | 简体中文

这份参考说明包级程序集、所有权、线程、持久化、集成与诊断契约。安装和首个工作流见仓库入口 [README](../README.SCH.md)。

## 程序集职责

| 程序集系列 | 职责 | 执行边界 |
| --- | --- | --- |
| `CycloneGames.RPGFoundation.Interaction.Core` | Interaction 值、校验、限流、重放窗口与 authority service | 无引擎 C# |
| `CycloneGames.RPGFoundation.Interaction.Runtime` | Detector、Interactable、场景组合与主线程 adapter | Unity Runtime |
| `CycloneGames.RPGFoundation.Interaction.Editor` | Inspector、validator window、场景工具与 Undo 操作 | Unity Editor |
| `CycloneGames.RPGFoundation.Movement.Core` | Movement 值、快照、层、配置契约与确定性步契约 | 无引擎 C# |
| `CycloneGames.RPGFoundation.Movement.Runtime` | 2D/3D 组件、物理集成、动画 presenter 与 root motion 采集 | Unity Runtime |
| `CycloneGames.RPGFoundation.Movement.Editor` | Inspector 与配置 preset | Unity Editor |
| `CycloneGames.RPGFoundation.Projectile.Core` | Projectile world、definition、state、collision contract、event 与 snapshot | 无引擎 C# |
| `CycloneGames.RPGFoundation.Projectile.Runtime` | Unity physics adapter、system component、view 与 Factory-backed pooling | Unity Runtime |
| `CycloneGames.RPGFoundation.Projectile.Editor` | Projectile definition 与 system authoring | Unity Editor |
| `CycloneGames.RPGFoundation.Trajectory.Core` | Query、solver、path record、buffer 与 collision contract | 无引擎 C# |
| `CycloneGames.RPGFoundation.Trajectory.Curves` | 写入调用方数组的曲线采样 | 无引擎 C# |
| `CycloneGames.RPGFoundation.Trajectory.Runtime` | 2D/3D Unity physics adapter | Unity Runtime |
| `CycloneGames.RPGFoundation.Trajectory.Editor` | Preset、Scene View probe、gizmo 与 workbench | Unity Editor |

Integration 与测试程序集使用 `autoReferenced: false`。调用方必须在 asmdef 中显式引用所需程序集。

## 所有权与生命周期

- 场景或 composition root 持有 Unity 组件、ScriptableObject 配置与场景引用。
- `MovementComponent` 或 `MovementComponent2D` 是其模拟状态的唯一写入方。
- 动画 sink 接收不可变帧与动作通知，不写回模拟状态。
- `ProjectileWorld` 持有固定数组、handle、hit-event buffer 与 snapshot storage。
- `TrajectoryTraceBuffer` 由调用方持有。每个 worker、actor 或 ability execution 复用一份 buffer。
- `InteractionAuthorityService` 可变且受 owner thread 约束。传入 action 数组会被值对象观察，发布后不得修改。
- 释放与 reset 由 composition root 显式执行。模块不得销毁产品持有的场景对象或 transport。

## 线程契约

| 契约 | 规则 |
| --- | --- |
| Interaction authority | 单一 owner thread，无内部锁 |
| Detector 与场景组件 | Unity 主线程 |
| Movement runtime | Unity 主线程；确定性 step 由单一 simulation owner 提供 |
| Projectile Core | simulation thread 由调用方选择；world 单写者 |
| Projectile Unity adapter | Unity 支持的 physics context |
| Trajectory Core | solver 无共享可变状态；每个线程持有自己的 buffer |
| Trajectory Unity adapter | Unity 支持的 physics context |

所有者线程正在销毁对象、修改 active state 或遍历同一批 buffer 时，不要调用模块。

## 序列化与持久化

本包不定义运行时存档、Editor preference、PlayerPrefs、EditorPrefs、registry value 或隐藏 cache。ScriptableObject 配置与场景序列化值由接入项目持有。

Movement snapshot、projectile snapshot、trajectory query 与 deterministic payload 是便于传输的值，不是持久化 schema。Networking、replay 与 save owner 负责 envelope 版本、边界、完整性校验和存储生命周期。

`TrajectoryGizmoSettings` 是 Editor-only 例外，使用 `ProjectSettings/` 下显式 JSON 文件，不写 EditorPrefs、PlayerPrefs 或 SessionState。

## 可选集成

DeterministicMath 与 GameplayFramework adapter 通过由 package 派生的 `versionDefines` 与 `defineConstraints` 编译。不要在 PlayerSettings 中添加这些能力符号。

| Symbol | 范围 |
| --- | --- |
| `CYCLONE_RPGFOUNDATION_HAS_DETERMINISTIC_MATH` | Interaction、Movement、Projectile 与 Trajectory 的确定性 adapter |
| `CYCLONE_RPGFOUNDATION_HAS_GAMEPLAY_FRAMEWORK` | Interaction GameplayFramework adapter |
| `CYCLONE_RPGFOUNDATION_HAS_GAMEPLAY_ABILITIES` | Movement GameplayAbilities adapter |
| `CYCLONE_RPGFOUNDATION_HAS_UNITY_AI_NAVIGATION` | Movement Unity AI Navigation adapter |
| `CYCLONE_RPGFOUNDATION_HAS_ASTAR_PATHFINDING` | Movement A* Pathfinding adapter |
| `CYCLONE_RPGFOUNDATION_HAS_AGENTS_NAVIGATION` | Movement Agents Navigation adapter |
| `CYCLONE_RPGFOUNDATION_HAS_AGENTS_NAVIGATION_CROWDS` | 可选 Agents Navigation crowd capability |

网络集成位于独立包：

| Package | 范围 |
| --- | --- |
| `CycloneGames.RPGFoundation.Interaction.Networking` | Interaction request、result、cancel 与 authority bridge |
| `CycloneGames.RPGFoundation.Movement.Networking` | Movement input、snapshot、correction、authority transfer、history 与 reconciliation |
| `CycloneGames.RPGFoundation.Projectile.Networking` | Projectile spawn、snapshot、correction、hit、despawn 与 full-state contract |

## 诊断

模块通过 `CycloneGames.RPGFoundation.*` 下的稳定 `LogChannel` category 输出消息，并依赖 `com.cyclone-games.logging`。模块不会初始化、替换、flush 或关闭进程 writer。

未安装 backend 时，`NullLogWriter` 丢弃消息。产品 composition 可以安装 `com.cyclone-games.logging.pipeline`，加入 `com.cyclone-games.logging.unity`，或提供其他 `ILogWriter`。

## 验证

修改程序集、移动文件、更新 integration reference 或调整序列化契约后，运行受影响模块的测试：

```text
CycloneGames.RPGFoundation.Interaction.Tests.Editor
CycloneGames.RPGFoundation.Movement.Tests.Editor
CycloneGames.RPGFoundation.Projectile.Tests.Editor
CycloneGames.RPGFoundation.Trajectory.Tests.Editor
```

启用 deterministic、GameplayFramework 或 networking integration 时，同时运行对应测试程序集。执行根 README 中的 CLI build 命令前，先让 Unity 刷新生成的工程文件。
