# CycloneGames.BehaviorTree.Perception

[English](README.md) | 简体中文

- [特性](#features)
- [安装与依赖](#assemblies)
- [快速开始](#usage)
- [核心概念](#model)
- [第一个工作流](#first-workflow)
- [语义约定](#semantics)
- [性能与容量](#cost)
- [API](#api)
- [已知边界](#limits)
- [验证](#validation)

## <a id="features"></a>特性

- 把一个传感器的结果复制到有界、按距离升序的目标缓冲区。
- 把可见性、距离、位置、句柄、记忆状态与数量发布到黑板。
- 按句柄合并多路传感器，优先实时检测，再比较距离。
- 复用固定缓冲区，并拒绝跨线程访问。

桥接器只消费 AIPerception 的结果，不计算视野、记忆或阵营态度，也不选择玩法目标优先级。

## <a id="purpose"></a>设计目的

把单个传感器的结果发布到黑板槽位，使行为树通过普通键读取感知，而不必持有传感器引用。

适配器只搬运传感器已经算好的数据。它不判定视野、记忆或阵营态度，也不决定"哪个目标更要紧"，只取传感器给出的最近目标。

## <a id="assemblies"></a>安装与依赖

| Assembly | 作用 | 使用方引用方式 |
| --- | --- | --- |
| `CycloneGames.BehaviorTree.Integrations.Perception` | 读取传感器并写入黑板。 | 显式引用 |
| `CycloneGames.BehaviorTree.Integrations.Perception.Tests.Editor` | 契约、随机、分配与长稳测试。 | 仅 Test Runner |

程序集引用 `CycloneGames.BehaviorTree.Core` 与 `CycloneGames.AIPerception`，且 `autoReferenced: false`：不读感知的项目不会编译到它。

## <a id="model"></a>核心概念

传感器维护的结果按距离升序排列，最近的在首位。适配器把前 `capacity` 条复制进一段连续的 `PerceptionTarget` 数组，因此索引 0 始终是上一次更新时的最近目标。

| 字段 | 含义 |
| --- | --- |
| `Handle` | 目标的 `PerceptibleHandle`。 |
| `Position` | 最后已知的世界坐标。 |
| `Distance` | 最后一次检测到的距离，单位与传感器一致。 |
| `Visibility` | 最后一次检测时的可见度，0..1；目标只存在于记忆时该值会衰减。 |
| `IsFromMemory` | 该目标来自记忆而非本次实际检测时为 true。 |

发布写四种槽位：可见标志、距离、位置（`BTFloat3`）与目标数量。仍在记忆中的目标依然算可见，因为传感器仍在上报它；需要区分时读 `IsFromMemory`。

距离按传感器的单位发布，即线性距离。Spatial 适配器发布的是平方距离，因为那是空间索引的原始单位。两者混用等于混用单位，键名应当写明存的是哪一种。

## <a id="usage"></a>快速开始

在感知 owner 初始化后，为每个传感器创建一个桥接器，并在同一 owner 线程更新与发布。

## <a id="first-workflow"></a>第一个工作流

```csharp
// Runtime：使用提交 AIPerception 结果的线程。
var bridge = new PerceptionBlackboardBridge(perception.SightSensor, capacity: 4);
```

`capacity` 只约束每次更新复制多少条目标，不改变传感器本身的计算量。

### 每帧更新一次，位于感知之后

```csharp
bridge.Update();
bridge.PublishNearest(blackboard, visibleKey, distanceKey);
bridge.PublishNearestPosition(blackboard, positionKey);
bridge.PublishCount(blackboard, countKey);

// 可选：目标身份，以及当前是"看到"还是"记得"。
bridge.PublishNearestHandle(blackboard, handleKey);
bridge.PublishNearestFromMemory(blackboard, fromMemoryKey);
```

句柄写成三个 long（注册表、id、代数），因为一个 64 位字装不下注册表编号。读回用 `PerceptionBlackboardBridge.TryUnpackHandle`；全零三元组表示"没有目标"。

调用点必须在提交感知结果的同一线程上，且位于感知更新之后。适配器在构造时记录线程，其他线程调用会被拒绝。

### 在树里读这些槽位

```csharp
builder.Condition(bb => bb.GetBool(visibleKey));
builder.Action(bb => bb.GetFloat(distanceKey) < 12f
    ? RuntimeState.Success
    : RuntimeState.Failure);
```

槽位就是普通黑板键，任何条件、装饰器或比较节点都能用，无需知道感知的存在。

### 合并多路感知

一个桥服务一个传感器。当树需要按"几路感知中最近的那个"反应时，用聚合器把它们合成一份列表与一组键。

```csharp
var aggregator = new PerceptionAggregator(capacity: 8, bridgeCapacity: 4);
aggregator.Add(sightBridge);
aggregator.Add(hearingBridge);

aggregator.Update();
aggregator.PublishNearest(blackboard, visibleKey, distanceKey);
aggregator.PublishNearestHandle(blackboard, handleKey);
```

合并规则按顺序执行：

| 规则 | 行为 |
| --- | --- |
| 身份 | 以 `PerceptibleHandle` 为键，同一句柄只留一条。 |
| 优先 | 实时检测优先于记忆。 |
| 平局 | 同类型的两条之间取距离更小的。 |
| 顺序 | 输出按距离升序。 |
| 容量 | 超过容量时保留最近的若干条，并置 `IsTruncated`。 |

合并先收集全部目标再压缩重复项，因此结果不依赖各桥的上报顺序。`Add` 会按需扩展内部缓冲，是唯一的分配点；`Update` 与各发布方法不再分配。

### 容量吃紧时检查截断

```csharp
if (bridge.IsTruncated)
{
    // 上报数量超过缓冲区；提高容量，或接受"只取最近的 N 个"。
}

if (aggregator.IsTruncated)
{
    // 去重后存活的目标数超过聚合器保留的条数。
}
```

## <a id="semantics"></a>语义约定

- 传感器为空时写入 `false` 与零距离。使用距离前必须先读标志。
- 发布走 `SetBool`、`SetFloat`、`SetFloat3` 与 `SetInt`。黑板会丢弃未变化的写入，因此目标稳定时既不通知观察者，也不进入网络增量。
- `Update` 只读传感器，不推进传感器，也不访问注册表。
- 一个适配器服务一个传感器、一个线程。同一传感器上的两个适配器是允许的，读到的是同一份结果。
- `Dispose` 清空缓冲区，不释放其他资源；传感器生命周期仍由调用方持有。
- 句柄槽位存 `(注册表, id, 代数)`。全零表示没有目标；`TryUnpackHandle` 对全零三元组、以及任一分量超出 `int` 范围的情况返回 false。
- 未检测到目标时 `PublishNearestFromMemory` 写 false，因此不会报告已经不存在的记忆目标。
- `PerceptionAggregator.Update` 会对每个已注册的桥调用 `Update`。注册进聚合器的桥不应在同一帧再被调用方更新一次，否则传感器读取会重复。
- 聚合器有自己的 owner 线程检查；所有已注册的桥必须属于同一线程。

## <a id="cost"></a>性能与容量

| 操作 | 复杂度 |
| --- | --- |
| `Update` | 与 `min(传感器结果数, capacity)` 线性相关。 |
| `Publish*` | 各自常数时间，主要开销是黑板写入。 |
| `PerceptionAggregator.Update` | 收集阶段与暂存目标数线性相关；去重与排序对去重后的条数是平方级。 |
| 桥的内存 | 一个长度为 `capacity` 的 `PerceptionTarget` 数组，构造时一次性分配。 |
| 聚合器的内存 | 一个 `capacity` 长度的合并数组，加一个按各桥容量之和确定的暂存数组；两者都在 `Add` 时分配，`Update` 不再分配。 |

构造与 `Add` 之后不再分配。`PerceptionTarget` 由句柄、位置、两个浮点与一个布尔组成的 readonly struct，数组连续，在本适配器的容量下遍历基本留在缓存内。

默认容量下聚合器最多暂存 `4 × 8 = 32` 条、保留 8 条，因此平方级的两趟只作用在几十个元素上。

## <a id="api"></a>API

```csharp
PerceptionBlackboardBridge(ISensor sensor, int capacity = 8);

bool Update();

void PublishNearest(RuntimeBlackboard blackboard, int visibleKey, int distanceKey);
void PublishNearestPosition(RuntimeBlackboard blackboard, int positionKey);
void PublishNearestHandle(RuntimeBlackboard blackboard, int handleKey);
void PublishNearestFromMemory(RuntimeBlackboard blackboard, int fromMemoryKey);
void PublishCount(RuntimeBlackboard blackboard, int countKey);

static RuntimeBlackboardLong3 PackHandle(in PerceptibleHandle handle);
static bool TryUnpackHandle(in RuntimeBlackboardLong3 packed, out PerceptibleHandle handle);

int Count { get; }
int Capacity { get; }
bool IsTruncated { get; }
PerceptionTarget Nearest { get; }
ReadOnlySpan<PerceptionTarget> Targets { get; }
ISensor Sensor { get; }
```

```csharp
PerceptionAggregator(int capacity = 8, int bridgeCapacity = 4);
bool Add(PerceptionBlackboardBridge bridge);
bool Update();

int Count { get; }
int Capacity { get; }
bool IsTruncated { get; }
PerceptionTarget Nearest { get; }
ReadOnlySpan<PerceptionTarget> Targets { get; }
```

## <a id="limits"></a>已知边界

- 一个适配器对应一个传感器。需要同时读视觉与听觉时，用两个适配器与两组键。
- 只取最近目标。按阵营、威胁度或可见性挑选目标留给调用方，因为这些规则每个项目不同。
- 只有拉取。适配器在 `Update` 时读取结果；需要"变化时响应"的消费方应使用感知的事件层。
- 不做距离换算。发布的是传感器的原值，既不开方也不平方。
- 聚合器只按距离排序。按阵营、威胁度或可见性的优选由调用方在合并之后处理。
- 聚合器先暂存全部目标再合并，因此暂存缓冲按已注册桥的容量之和确定。注册更多桥或更大的桥会在 `Add` 时一次性抬高内存。
- 身份发布是可选行为。基础发布只写标志与距离，不需要句柄的树不为此付出成本。

## <a id="validation"></a>验证

运行 `CycloneGames.BehaviorTree.Integrations.Perception.Tests.Editor`。测试覆盖桥接发布、句柄打包、合并规则、截断、owner 线程约束、释放、稳态分配，以及显式 benchmark 与 soak 路径。
