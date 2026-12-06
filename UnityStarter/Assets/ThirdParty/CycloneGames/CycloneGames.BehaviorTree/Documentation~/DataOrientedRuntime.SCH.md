# 数据导向运行时

[English](DataOrientedRuntime.md)

`CycloneGames.BehaviorTree.Runtime.DOD` 使用 Burst 与原生容器执行同构平面树。它与托管 `RuntimeBehaviorTree` 是两套独立运行时。

## 依赖条件

只有包提供 `com.unity.burst`、`com.unity.collections` 与 `com.unity.mathematics` 时，DOD 程序集才会激活。asmdef 要求三个 capability symbol，并引用 `Unity.Jobs`。

当所有 agent 共享一份平面定义，且适配缩减后的节点与值类型时，使用此路径。需要 `object` 值、Observer、Schema、Abort 扫描或自定义 `RuntimeNode` 时，使用托管运行时。

## 所有权

| 存储 | Owner | 释放顺序 |
| --- | --- | --- |
| 共享不可变 `FlatBehaviorTree` | Composition root | 所有 Scheduler 之后 |
| 每 agent 的 `BTTickScheduler` 状态 | 单个 Scheduler | 共享平面树之前 |
| 已调度 `BTTickJob` | Scheduler | 公开读取和释放之前完成 |
| Action Request | Scheduler 与游戏层 | 移除 agent 前处理或丢弃 |

Scheduler 具有创建者/owner 线程亲和。所有公开状态访问都会先完成当前调度 job，再读写 native array。

## Runtime 示例

```csharp
using CycloneGames.BehaviorTree.Core;
using CycloneGames.BehaviorTree.Runtime.DOD;

public static class FlatRuntimeExample
{
    public static RuntimeState Run()
    {
        var nodes = new[]
        {
            new FlatNodeDef
            {
                Type = FlatNodeType.Root,
                ChildCount = 1,
                ChildStartIndex = 0
            },
            new FlatNodeDef
            {
                Type = FlatNodeType.BlackboardCondition,
                BBKey = 0,
                Compare = CompareOp.Greater,
                CompareValue = 0
            }
        };

        using var flatTree = new FlatBehaviorTree(nodes, new[] { 1 });
        using var scheduler = new BTTickScheduler(
            flatTree,
            bbSlotCount: 1,
            actionSlotCount: 0,
            initialCapacity: 256);

        BTAgentHandle agent = scheduler.AddAgent(tickInterval: 1);
        scheduler.SetBBInt(agent, 0, 10);
        scheduler.ScheduleTick(deltaTime: 0.016f, batchSize: 64);
        scheduler.CompleteTick();
        RuntimeState state = scheduler.GetRootState(agent);
        scheduler.RemoveAgent(agent);
        return state;
    }
}
```

节点 `0` 是唯一根节点；组合节点的子节点存放在扁平 `ChildIndices` 数组中。`BTAgentHandle` 包含 generation，槽位复用后会拒绝旧句柄。

## 黑板槽位

| 方面 | 契约 |
| --- | --- |
| 值类型 | 每 agent 的 `int`、`float` 与按字节存储的 `bool` 数组 |
| 寻址 | `0..bbSlotCount - 1` 的槽位下标；没有名称或 Schema |
| 条件节点 | `FlatNodeType.BlackboardCondition` 比较 int 槽位 |
| 越界 | 抛出 `ArgumentOutOfRangeException` |
| 过期 agent | 抛出 `InvalidOperationException` |
| 持久性 | agent 的槽位值跨 tick 保留，直到 `ResetAgent(clearBlackboard: true)` |
| Observer | 不提供 |

## Action 与 Hash

Action 通过 `BTActionRequestHandle` 跨越 native 边界。调用 `TryGetActionRequest`，在宿主侧完成工作，再调用 `TrySetActionStatus`。Agent reset 或槽位复用后，旧请求必须被拒绝。

`ComputeAgentStateHash` 提供确定性状态比较。网络 Authority、Payload framing 与重发策略不属于 Scheduler。

## 验证

`CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` 覆盖 native 所有权、job 完成、句柄、过期请求、时间参数域、响应式失效与状态 hash。发布该路径前必须运行聚焦 EditMode 套件。

返回[包入口](../README.SCH.md)。
