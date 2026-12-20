# 托管运行时契约

[English](RuntimeContracts.md)

本文说明 `CycloneGames.BehaviorTree.Core` 的引擎无关运行时和 `CycloneGames.BehaviorTree.Runtime` 的 Unity 宿主层。入口 README 不足以确定生命周期、同步或调度行为时，再读本文。

## 程序集边界

| 程序集 | 上下文 | 内容 |
| --- | --- | --- |
| `CycloneGames.BehaviorTree.Core` | Runtime、无头 .NET | 树执行、黑板、Schema、托管节点、调度、序列化契约、`BTFloat3` |
| `CycloneGames.BehaviorTree.Runtime` | Unity Runtime | ScriptableObject 创作、编译器、Runner 组件、Manager 组件、LOD、`UnityBTContext` |
| `CycloneGames.BehaviorTree.Editor` | 仅 Editor | 图编辑、Inspector、资产校验 |

Core 引用 `CycloneGames.Hash.Core` 与 `CycloneGames.Logging.Core`，Runtime 引用 Core。Runtime 与 Editor 的 shim 使用 `CycloneGames.UnityObjectIdentity`，不暴露兼容命名空间。

## 树生命周期

`RuntimeBehaviorTree` 持有一份无环 `RuntimeNode` 图；由 Builder 创建时也持有对应 `RuntimeBlackboard`。

- `Tick()` 按需启动根激活，返回 `Running`、`Success` 或 `Failure`。
- `Success` 与 `Failure` 是当前激活的终态，`Terminated` 只发布一次。
- `Play()` 在已停止的树上开始新激活。
- `Stop()` 中止活动节点栈，并发布 `Terminated(NotEntered)`。
- `Dispose()` 中止工作，释放节点拥有的资源和自有黑板，移除订阅。
- 重入生命周期调用会抛出异常；释放后的公开操作抛出 `ObjectDisposedException`。

树、节点、托管调度器和 Runner 组件都具有 owner 线程亲和。

## 最小 Runtime 示例

```csharp
using CycloneGames.BehaviorTree.Core;

public static class RuntimeTreeExample
{
    public static void Run()
    {
        RuntimeBehaviorTree tree = new RuntimeBehaviorTreeBuilder()
            .Action(_ => RuntimeState.Success, "Complete")
            .Build();

        tree.Terminated += state => UnityEngine.Debug.Log($"Terminated: {state}");
        RuntimeState state = tree.Tick();
        tree.Dispose();
    }
}
```

Builder 只能使用一次。组合节点或装饰器打开作用域，`End()` 关闭，`Build()` 拒绝没有单个根子节点的树。

## 黑板与键

`RuntimeBlackboard` 包含 `int`、`float`、`bool`、`BTFloat3`、`long`、`RuntimeBlackboardLong2`、`RuntimeBlackboardLong3` 与 `object` 强类型存储。

```csharp
using CycloneGames.BehaviorTree.Core;

public static class BlackboardExample
{
    private static readonly int HealthKey =
        RuntimeBlackboard.DefaultStringHashFunc("Health");

    public static void Run()
    {
        using RuntimeBlackboard blackboard = new RuntimeBlackboard();
        blackboard.SetInt(HealthKey, 100);
        int health = blackboard.GetInt(HealthKey);

        ulong firstStamp = blackboard.GetStamp(HealthKey);
        blackboard.SetInt(HealthKey, 100);
        ulong unchangedStamp = blackboard.GetStamp(HealthKey);
    }
}
```

读取沿 `Parent` 回退，写入只改变本地黑板。高频字符串键应预先 hash。Observer 订阅变化会分配回调数组，因此应在 setup 阶段注册，在 owner shutdown 时移除。

## 严格 Schema

`RuntimeBlackboardSchema` 声明键是否存在、类型、默认值与网络范围。绑定 Schema 后，未知键写入抛出 `KeyNotFoundException`，类型不符抛出 `InvalidOperationException`。

```csharp
using CycloneGames.BehaviorTree.Core;

public static class SchemaExample
{
    public static RuntimeBlackboard Create()
    {
        RuntimeBlackboardSchema schema = new RuntimeBlackboardSchemaBuilder()
            .AddInt("Health", 100, RuntimeBlackboardSyncFlags.SnapshotAndDelta)
            .AddBool("HasTarget", false, RuntimeBlackboardSyncFlags.Delta)
            .AddFloat3("MoveTarget", BTFloat3.Zero, RuntimeBlackboardSyncFlags.LocalOnly)
            .Build();

        return new RuntimeBlackboard(schema: schema);
    }
}
```

`Object` 键始终为 local-only，不进入 Snapshot 或 Delta payload。

## 重评估

`RuntimeBTEvaluationController` 把生产者信号合并为一个单调 epoch。

| 模式 | Guard 扫描 |
| --- | --- |
| `PollEveryTick` | 每个 tick |
| `OnChange` | 收到重评估请求后 |
| `Hybrid` | 收到请求时，以及每隔 `ReevaluationPollInterval` |

需要有限次立即 tick 时调用 `WakeUp()`；需要重新扫描 guard 时调用 `RequestReevaluation()`。`AbortMode` 不为 `None` 的 `RuntimeBBComparisonNode` 会观察键值变化并请求重评估。

## 调度

| 模式 | 驱动者 |
| --- | --- |
| `Self` | `BTRunnerComponent.Update` |
| `Manual` | 调用方通过 `ManualTick()` |
| `Managed` | `BTTickManagerComponent` |
| `PriorityManaged` | `BTPriorityTickManagerComponent` |

`BTTickManager` 每次 pass 扫描有界数量的树。`BTPriorityTickManager` 增加优先级桶与可选距离 LOD。节点回调中请求的注册和优先级变化在 pass 结束后应用。

```csharp
using CycloneGames.BehaviorTree.Core;

public static void RegisterWithManager(RuntimeBehaviorTree tree)
{
    var manager = new BTTickManager(initialCapacity: 64);
    manager.TickBudget = 32;
    manager.TryRegister(tree);
    manager.Tick();
    manager.Unregister(tree);
}
```

## 序列化契约

`RuntimeBlackboard.WriteTo`、`ReadFrom` 与 `ComputeHash` 是基础原语。

- `RuntimeBlackboardNetworkScope.Snapshot` 包含标记为 Snapshot 的键。
- `RuntimeBlackboardNetworkScope.Networked` 包含全部非本地 primitive 键。
- `BTNetworkSync` 捕获、应用 Snapshot，并计算树状态 hash。
- `BTBlackboardDelta` 跟踪 `Delta` 键，生成或应用有界帧。

这些类型只处理字节。Transport、认证、Authority、排序、重试与重同步仍由应用负责。

## 所有权与释放

| 对象 | Owner | 释放规则 |
| --- | --- | --- |
| `RuntimeBehaviorTree` | Composition root 或 Runner 组件 | 注销并停止 tick 后释放 |
| 自有 `RuntimeBlackboard` | 树 | 由树释放，除非由调用方提供 |
| 外部 `RuntimeBlackboard` | 调用方 | 所有使用它的树释放后再释放 |
| `BTTickManager` / `BTPriorityTickManager` | Composition root | 先注销树，再释放 Manager |
| `BTBlackboardDelta` | 黑板复制 owner | 在黑板前 Detach 并释放 |

## 限制

`BTCapacityLimits` 暴露图、agent、优先级与 Manager 的共享安全上限。它们是边界，不是容量目标。预算与 TickInterval 应根据目标发布后端的实测工作负载确定。

安装与第一个资产工作流见[包入口](../README.SCH.md)。
