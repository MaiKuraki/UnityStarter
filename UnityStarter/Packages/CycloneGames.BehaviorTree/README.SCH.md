# CycloneGames.BehaviorTree

[English](README.md) | 简体中文

面向 Unity agent 的行为树运行时，提供托管节点图、有界调度、事件驱动重评估，以及用于同构人群的可选 Burst 路径。

## 特性

- `RuntimeBehaviorTree` 显式管理播放、停止、完成、中止、故障、重置与释放。
- `RuntimeBlackboard` 提供强类型存储与可选严格 Schema。
- 支持有界 round-robin、优先级调度与可选距离 LOD。
- 事件驱动的 Guard 重评估不需要生产者队列。
- 提供 Snapshot、Delta 与 Hash 原语，供网络集成包使用。
- 提供 Unity 图编辑、Inspector、资产编译与运行节点诊断。
- 为缩减后的同构工作负载提供 Burst/Jobs 平面树执行。

本包不提供 Transport、Authority 策略、预测或回滚、感知、技能或 GameplayTag。这些由独立包或应用负责。

## 安装与依赖

在 Unity `2022.3` 或更新版本中安装 `com.cyclone-games.behavior-tree`。

包声明以下依赖：

- `com.cyclone-games.hash`
- `com.cyclone-games.logging`

| 程序集 | 上下文 | `autoReferenced` | 用途 |
| --- | --- | --- | --- |
| `CycloneGames.BehaviorTree.Core` | Runtime、无头 .NET | `true` | 托管运行时、黑板、Schema、调度、序列化契约 |
| `CycloneGames.BehaviorTree.Runtime` | Unity Runtime | `true` | ScriptableObject 创作、编译器、Runner 与 Manager 组件、LOD |
| `CycloneGames.BehaviorTree.Editor` | 仅 Editor | `true` | 图编辑、Inspector、校验、Benchmark 窗口 |
| `CycloneGames.BehaviorTree.Runtime.DOD` | Runtime，条件激活 | `false` | Burst/Jobs 平面树运行时 |
| `CycloneGames.BehaviorTree.Benchmarks` | Editor 与 PlayMode 工具 | `false` | Synthetic workload runner 与导出 |

只有 `com.unity.burst`、`com.unity.collections` 与 `com.unity.mathematics` 满足 `defineConstraints` 和 `versionDefines` 时，DOD 程序集才会激活。

可选的示例资产不属于本包，位于独立的 [CycloneGames.BehaviorTree.Sample](../CycloneGames.BehaviorTree.Sample/README.SCH.md) 包中。

## 快速开始

创建并 tick 一棵最小托管树：

```csharp
using CycloneGames.BehaviorTree.Core;

public static class BehaviorTreeQuickStart
{
    public static void Run()
    {
        RuntimeBehaviorTree tree = new RuntimeBehaviorTreeBuilder()
            .Action(_ => RuntimeState.Success, "Complete")
            .Build();

        RuntimeState state = tree.Tick();
        tree.Dispose();
    }
}
```

示例运行在 Runtime 上下文，不要求 `MonoBehaviour`。场景内 actor 可以先创建 `BehaviorTree` 资产，再赋给 `BTRunnerComponent`。

## 核心概念

每个节点返回 `RuntimeState.NotEntered`、`Running`、`Success` 或 `Failure`。`Running` 保留两次 tick 之间的活动分支。

| 概念 | 职责 |
| --- | --- |
| `RuntimeBehaviorTree` | 持有节点执行、激活状态、evaluation epoch 与自有黑板 |
| `RuntimeBlackboard` | 保存强类型值与可选 Schema 契约 |
| Composite | 顺序、选择、并行或切换子节点 |
| Decorator | 增加计时、重复、重试、比较或 Abort 行为 |
| Runner 组件 | 决定 tick 来源 |
| Tick Manager | 限制每次 pass 扫描的树数量 |
| 序列化契约 | 生成有界 Snapshot、Delta 与 Hash，不持有 Transport |

## 第一个工作流

### 创建资产

1. 创建 `BehaviorTree` 资产。
2. 在图编辑器中添加唯一根子节点。
3. 添加 Action 或 Condition 叶子。
4. 需要严格键与类型校验时，指定 Blackboard Schema。
5. 给 actor 添加 `BTRunnerComponent` 并赋资产。
6. 在 Inspector 选择 `Self`、`Manual`、`Managed` 或 `PriorityManaged`。

### 用代码驱动

```csharp
using CycloneGames.BehaviorTree.Core;

public static RuntimeBehaviorTree BuildWaitingTree()
{
    return new RuntimeBehaviorTreeBuilder()
        .Sequence()
            .Condition(bb => bb.GetBool("Ready"), "Ready")
            .Action(_ => RuntimeState.Running, "Wait")
        .End()
        .Build();
}
```

字符串键重载每次调用都会计算 hash。生产代码应通过 `RuntimeBlackboard.DefaultStringHashFunc` 缓存整数键。

## 渐进教程

- [托管运行时契约](Documentation~/RuntimeContracts.SCH.md)：生命周期、黑板、Schema、重评估、调度与序列化。
- [数据导向运行时](Documentation~/DataOrientedRuntime.SCH.md)：平面树所有权、原生槽位、Action 与 Burst 执行。
- [编辑器创作与验证](Documentation~/EditorAndValidation.SCH.md)：图工作流、宿主模式、诊断、测试程序集与证据。

先读托管契约。确定工作负载适配缩减后的节点与值模型后，再进入 DOD。

## 生命周期与线程

托管树、节点、Runner 组件与托管 Scheduler 在 owner 线程执行。`WakeUp()` 与 `RequestReevaluation()` 是跨线程生产者入口。

`Dispose()` 中止活动工作并释放节点拥有的资源。外部提供的黑板应在所有使用者释放后再释放。使用托管调度时，先注销树，再释放 Manager 或树。

## 性能与容量

托管热路径复用密封子节点数组、强类型存储、Manager 存储与单一重评估 epoch。Setup 与结构变更可以分配；测试套件使用 Unity profiling counter 验证分配敏感的稳态路径。

`BTCapacityLimits` 提供图、agent、优先级与 Manager 安全上限。先使用有界工作负载，再在发布 Backend 上测量。Editor 结果不能证明 Player、IL2CPP、AOT、散热或目标设备性能。

## 诊断与限制

- 图编辑器显示实时节点状态、当前子节点索引与计时节点耗时。
- 编译与校验错误会在运行时执行前报告。
- Managed Runner 没有 Manager 时输出一次警告并在本地 tick。
- Object 黑板值始终 local-only，不能进入 Snapshot 或 Delta payload。
- DOD 路径不能使用托管节点、Observer、Schema 或 Object 值。

## 可选集成

- `CycloneGames.BehaviorTree.Networking` 增加协议注册、复制 Profile、Authority/Observer 辅助类型，并校验 Snapshot/Delta 应用。
- `CycloneGames.BehaviorTree.EnvQuery` 把环境查询结果发布到黑板槽位。
- `CycloneGames.BehaviorTree.Perception` 把 AIPerception 结果发布到黑板槽位。
- `CycloneGames.BehaviorTree.Spatial` 把最近邻结果发布到黑板槽位。
- 可选包存在时，`CycloneGames.BehaviorTree.Integrations.DeterministicMath` 增加定点黑板与随机适配器。

每个集成包负责自己的安装与运行时契约。

## 验证

运行以下 EditMode 程序集：

- `CycloneGames.BehaviorTree.Tests.Editor`
- `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor`
- `CycloneGames.BehaviorTree.Tests.Performance.Editor`

在 PlayMode 运行 `CycloneGames.BehaviorTree.Tests.PlayMode`。修改跨包边界时，再运行对应集成与 Networking 测试程序集。

测试与 Benchmark 流程见 [Tests/README.SCH.md](Tests/README.SCH.md)。

## API 入口

| 类型 | 用途 |
| --- | --- |
| `RuntimeBehaviorTreeBuilder` | 构建纯代码树 |
| `RuntimeBehaviorTree` | tick、播放、停止、重评估与释放 |
| `RuntimeBlackboard` | 强类型值、Observer、Schema、Hash 与序列化 |
| `RuntimeCompositeNode` | Composite 的 Abort 与重评估策略 |
| `BTRunnerComponent` | Unity 场景集成与 Tick Mode |
| `BTTickManager` / `BTPriorityTickManager` | 不依赖 Unity 组件的有界调度 |
| `FlatBehaviorTree` / `BTTickScheduler` | 可选 Burst/Jobs 运行时 |

完整契约位于 [Documentation~](Documentation~/RuntimeContracts.SCH.md)。
