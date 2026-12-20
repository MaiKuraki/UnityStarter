# CycloneGames.AIPerception

[English](README.md) | 简体中文

面向 Unity agent 的感知模块：目标注册一次，用 Burst job 为多个观察者求值，并复用预分配的结果存储。

- [特性](#what-it-provides)
- [安装与依赖](#installation)
- [为什么这样设计](#why-this-design)
- [核心概念](#how-it-works)
- [快速开始](#getting-started)
- [第一个工作流](#first-workflow)
- [教程](#tutorials)
- [参数与代价](#parameters)
- [性能与容量](#performance)
- [调试](#debugging)
- [API 速查](#api)
- [验证](#validation)

## <a id="what-it-is-for"></a>解决什么问题

三个问题，都不需要改动你的玩法代码：

| 问题 | 机制 |
| --- | --- |
| 这个 agent 现在能察觉那个目标吗？ | 视觉 / 听觉 / 接近，按传感器分别求值 |
| 它刚察觉到了什么、什么时候？ | 结果携带距离、位置、时间戳与记忆标记 |
| 它被什么打到了？ | 一次性刺激，每个关心的监听者各消费一次 |

模块不负责潜行修正、威胁评分、掩体判断与行为选择。这些系统消费感知结果，位于玩法代码。

## <a id="what-it-provides"></a>特性

- 视觉、听觉、接近与伤害传感器，全部对同一组已注册目标求值。
- 结果按距离排序，携带位置、时间戳与 `IsFromMemory` 标记。
- 每传感器独立的记忆，按你提供的时钟老化；目标离开后仍会在配置时长内保留。
- 团队态度来自资产，支持每传感器独立的阵营过滤。
- 调试用场景 gizmo、实时计数与团队矩阵窗口。
- 手动时钟，可让感知跟随服务器 tick，而不是 `Update`。

它不提供寻路、威胁评分、掩体选择或行为决策。这些读取感知结果，属于玩法代码。

## <a id="installation"></a>安装与依赖

在 Unity `2022.3` 工程中安装 `com.cyclone-games.ai-perception`。包依赖 `com.cyclone-games.logging`、`com.unity.burst`、`com.unity.collections` 与 `com.unity.mathematics`。

| 程序集 | 上下文 | 边界 |
| --- | --- | --- |
| `CycloneGames.AIPerception` | Runtime 与 Editor | Unity 运行时传感器、管理器组件、job 与诊断 |
| `CycloneGames.AIPerception.Editor` | 仅 Editor | Inspector、Scene gizmo 与团队矩阵窗口 |
| `CycloneGames.AIPerception.Tests.Editor` | Test Runner | 运行时契约与证据测试 |

## <a id="why-this-design"></a>为什么这样设计

感知系统有几种常见做法。agent 数量上来之后，选择才开始有区别。

| 做法 | 运行方式 | 问题 |
| --- | --- | --- |
| 每个 agent 调 `Physics.OverlapSphere` | 每帧查询物理场景 | 成本随 agent × collider 增长；结果受物理状态影响 |
| 每个 agent 对自己维护的目标列表做射线 | 各自测试自己的列表 | 多个 agent 看同一批目标时重复计算；单帧成本难以界定 |
| 一份注册表 + 批量 job | 目标注册一次，每帧取一份快照，传感器在 job 中求值，结果在主线程提交 | 需要帧边界与 owner 线程提交步骤 |

本包采用第三种。注册是显式的，job 运行期间快照只读，结果每帧提交一次。成本因此可预测，给定快照下的输出也可重复。

这样做的限制是：感知不能在任意线程查询，每个可感知对象都必须注册。每帧仍只需一次快照和每传感器一个 job，成本与读取结果的 agent 数量无关。

### 注册表为什么自带网格

注册表把可感知对象放在一个稠密数组里，每次更新由它重建内部 `SpatialGrid`。这里没有复用 `CycloneGames.Spatial`，原因在于工作形态，而非代码量。

| 原因 | 具体差异 |
| --- | --- |
| 数据形态 | 注册表本来就持有一份稠密 `PerceptibleData[]`，每次更新整体重建。`SpatialHashGrid` 维护的是句柄，走增量插入、更新与移除。 |
| 交付方式 | 传感器 job 从 `NativeList<int>` 读取候选。`CycloneGames.Spatial` 是纯托管实现，没有 native 路径。 |
| 排序语义 | 候选按格键与 tie-breaker 排序，同一份快照永远得到同一顺序。最近邻索引按距离排序。 |

复用共享索引，要么每帧把稠密数组拷进去，要么为每个可感知对象维护句柄并逐次更新。两种做法都比被替换掉的重建更贵，前者还要在每次 job 之前多做一次拷贝。

这个网格属于注册表内部：它不是公开 API，也不是游戏层的第二个宽相。项目自己的查询仍然用 `CycloneGames.Spatial`。

如果共享索引将来支持 job，这个决定应当用两种布局的实测数据重新评估，而不是按对称性改。

## <a id="how-it-works"></a>核心概念

```mermaid
flowchart LR
    A[注册目标] --> B[每帧一次快照]
    B --> C[每传感器宽相位]
    C --> D[Burst job<br/>锥体 / 球体判定]
    D --> E[提交结果与记忆]
    E --> F[游戏侧读取]
```

两条不变量让 Burst 路径成立：

1. 快照每帧在主线程写一次，之后在 job 读取期间不再变动。
2. 结果与记忆只在 job 完成后、由主线程更新。

## <a id="getting-started"></a>快速开始

第一个工作流使用管理器组件、`PerceptibleComponent` 与 `AIPerceptionComponent`。

## <a id="first-workflow"></a>第一个工作流

### 1. 添加管理器

新建空对象并添加 `PerceptionManagerComponent`。没有它什么都不会运行：`AIPerceptionComponent` 会记录错误并保持未初始化，而不是隐式创建一个驱动器。

| 字段 | 含义 |
| --- | --- |
| Maximum Perceptibles | 预先保留的容量；填过大会立刻占用内存 |
| Spatial Cell Size | 宽相位格子边长；按实测调整，不要凭直觉 |
| Use Deferred Job Completion | 在 `LateUpdate` 而不是 `Update` 完成 job |
| LOD Reference / LOD Levels | 可选的按距离降频 |

### 2. 标记可被察觉的对象

给每个能被察觉的对象添加 `PerceptibleComponent`。

```csharp
PerceptibleComponent target = GetComponent<PerceptibleComponent>();
target.SetTypeId(PerceptibleTypes.Enemy);   // 稳定的项目自定义编号
target.SetDetectionRadius(1.25f);           // 扩大有效距离；0 表示一个点
```

`Is Sound Source` 只影响听觉，且表达的是持续发声体而非事件。`LOS Point` 可覆盖用于遮挡射线的原点。

### 3. 配置感知

给观察者添加 `AIPerceptionComponent` 并按需启用。每种感知各自拥有距离、间隔、记忆与容量，因此廉价的接近感知可以 5 Hz 运行，而视觉保持 20 Hz。

开启 `Use Line of Sight` 后，锥体内的每个候选都要付出一次 `Physics.Raycast`。`Max LOS Checks` 限制每次更新的次数，传感器会跨帧轮转游标，因此预算不会让同一批目标永远检测不到。

### 4. 读取结果

```csharp
using CycloneGames.AIPerception.Runtime;
using UnityEngine;

public sealed class ChaseNearestSightTarget : MonoBehaviour
{
    private AIPerceptionComponent _perception;

    private void Awake() => _perception = GetComponent<AIPerceptionComponent>();

    private void Update()
    {
        if (!_perception.HasSightDetection)
        {
            return;
        }

        IPerceptible closest = _perception.GetClosestSightTarget();
        if (closest != null)
        {
            transform.position = Vector3.MoveTowards(transform.position, closest.Position, 2f * Time.deltaTime);
        }
    }
}
```

结果按距离排序，索引 `0` 永远是最近的。目标离开后仍会留在结果集中直到记忆过期，此时 `IsFromMemory == true`；当"记忆中的位置"不能被当作实时目击时，用它区分。

### 5. 确认接线正确

- 选中组件时，Scene 视图会绘制锥体与检测连线；
- 目标进入范围后，Inspector 的 Scene Diagnostics 区块显示数量；
- `SensorManager.GetMemoryStats()` 的感知体数与传感器数不为 0。

数量一直为 0 时，按顺序检查：有没有管理器、目标是否 `Is Detectable`、类型过滤、阵营掩码。

## <a id="tutorials"></a>教程

### 按类型过滤

给每类目标一个稳定编号，让感知忽略其余目标。

```csharp
config.FilterByType = true;
config.TargetTypeId = PerceptibleTypes.Player;
```

过滤在 job 内完成，被拒绝的目标除了宽相位之外没有其它开销。

### 把世界分成阵营

队伍身份是可选的：实现 `IPerceptionTeamProvider`（`PerceptibleComponent` 已实现）。

```csharp
// 一次性策略。
manager.SetSameTeamFriendly();
manager.SetTeamAttitude(Team.Blue, Team.Red, PerceptionTeamAttitude.Hostile);

// 每个感知单独设置。
sightConfig.ObserverTeamId = Team.Blue;
sightConfig.Affiliation = PerceptionAffiliation.Enemies;
```

`AIPerceptionComponent` 会把自己的 `Observer Team` 写入它创建的每个感知，因此组件上只需设置一次。

态度表是有向的：`A -> B` 与 `B -> A` 是两个独立格子，因此可以表达单向敌意。用 `Tools > CycloneGames > AI Perception > Team Matrix` 可视化编辑；同样的数据也可以存进 `PerceptionTeamAttitudeAsset`（关系列表 + 默认策略，两阵营只序列化一行）。

`Affiliation = All` 的传感器完全跳过查表。

### 上报伤害

伤害是事件而非快照查询。上报一次，每个伤害感知各消费一次。

```csharp
manager.ReportStimulus(attackerHandle, hitPoint, damageAmount);
```

管理器会打上时钟与单调序号，因此同一帧内多个感知看到的顺序一致。

序号语义：

- 从 1 开始（`0` 表示"无刺激"），每次上报加一，永不复用；
- 每个管理器的计数独立，不是全局唯一：两个管理器的序号都从 1 开始，不能互相比较；
- 环形缓冲保留 256 条，因此只有 `[最新 − 255, 最新]` 这一段是有效的，`TryGetStimulus` 在这之外返回 false；
- 落后的感知会漏掉最旧的事件，而不是让内存增长；传感器创建之前上报的刺激不会补播。

`long` 计数器在每秒 1000 次上报下需要约 2.92 亿年才会回绕，因此溢出不是实际风险。

### 目标出现或消失时做出反应

只有一个消费方时，轮询 `HasSightDetection` 就够了。当多个系统都需要同一个变化时，每帧各自扫一遍结果列表就是浪费。监听器只收到一次变化。

```csharp
public sealed class AlertOnSight : MonoBehaviour, IPerceptionEventListener
{
    [SerializeField] private AIPerceptionComponent _perception;

    private void Start() => _perception.AddListener(this);
    private void OnDisable() => _perception.RemoveListener(this);

    public void OnPerceptionEvent(in PerceptionEvent transition)
    {
        if (transition.SensorType != SensorType.Sight ||
            transition.Kind != PerceptionEventKind.Acquired)
        {
            return;
        }

        // 在这里响应新出现的目标。
    }
}
```

| 类型 | 触发时机 |
| --- | --- |
| `Acquired` | 该句柄第一次进入传感器的结果集。 |
| `Lost` | 该句柄离开结果集：记忆过期、可见度衰减到阈值、容量驱逐，或者这个感知不保留记忆而目标当帧就消失。 |

注册要放在管理器存在之后，例如 `Start` 或 composition root；`OnEnable` 可能早于组件解析出管理器。

几条保持零分配与可预测性的约束：

- 事件在 owner 线程上、`SensorManager.Update` 期间同步派发。
- 没有注册监听器时，传感器完全跳过差异计算。
- 监听器不允许在回调里增删监听器；管理器会抛异常，而不是静默跳过。
- 自定义传感器可以用 `SensorManager.PublishEvent` 直接推送，不必走内置记忆。

### 用你自己的时钟驱动

```csharp
var clock = new DelegatePerceptionClock(() => matchTime.Seconds);
var manager = new SensorManager(registry, 4096, clock);
```

`ManualPerceptionClock` 适合固定步长循环与测试。时钟是纯读者：感知不会推进它。运行期更换时钟会使老化基线失效，换完需要重建传感器。

### 不用 MonoBehaviour 构建

```csharp
var registry = new PerceptibleRegistry(initialCapacity: 1024, maximumCapacity: 8192, cellSize: 20f);
var manager = new SensorManager(registry, 256);
var sensor = new ProximitySensor(transform, ProximitySensorConfig.Default, manager);

PerceptibleHandle handle = registry.Register(perceptible);
registry.RebuildData();
sensor.UpdateSensor(0f);
```

按相反顺序释放：传感器 → 管理器 → 注册表。

## <a id="parameters"></a>参数与代价

| 设置 | 代价 |
| --- | --- |
| Half Angle、Max Distance | 视锥越大，宽相位返回的候选越多 |
| Use Line of Sight | 每个候选一次射线，受 Max LOS Checks 限制 |
| Update Interval | 降频节省 job 时间；记忆仍按时钟老化 |
| Memory Duration | 记忆越长，目标离开后结果驻留越久 |
| Maximum Results | 每传感器预分配；溢出会丢弃最远的结果 |
| Spatial Cell Size | 太小则格子数量暴涨，太大退化为线性扫描 |

## <a id="performance"></a>性能与容量

- 无论多少传感器，每帧只做一次快照，成本随注册的感知体数量增长。
- 每个传感器对候选跑一个 job。候选数低于 `InlineExecutionThreshold` 时改为内联执行，比调度更便宜。
- 结果、记忆与候选存储都是原生内存，按 `Capacity` 一次性分配。
- 第一次更新之后不再产生托管分配。会分配的实现会在配置阶段被拒绝，而不是每帧报错。

用 `SensorManager.GetMemoryStats()` 观测：候选峰值、结果容量、淘汰次数与每个传感器的单次工作量。

## <a id="debugging"></a>调试

| 工具 | 显示 |
| --- | --- |
| Scene gizmo | 锥体、半径、检测连线；可固定某个组件使其在未选中时仍可见 |
| Inspector Scene Diagnostics | 非运行状态下的实时计数 |
| Inspector Runtime Diagnostics | 运行状态下的各感知计数、状态与内存 |
| Team Matrix 窗口 | 整张态度表，带悬停读数与撤销 |

常见症状：

| 症状 | 可能原因 |
| --- | --- |
| 完全检测不到 | 没有管理器、目标不可检测、类型过滤、阵营掩码 |
| 有检测但位置不动 | 结果是记忆条目（`IsFromMemory`） |
| 所有目标都被检测 | `Affiliation = All` 且未设类型过滤 |
| 运行时编辑器卡顿 | 候选过多时的 LOS 射线，调低 Max LOS Checks |

## <a id="api"></a>API 速查

```csharp
// 注册表
PerceptibleHandle Registry.Register(IPerceptible perceptible);
bool Registry.Unregister(PerceptibleHandle handle);
void Registry.RebuildData();

// 管理器
long Manager.ReportStimulus(PerceptibleHandle instigator, float3 position, float strength,
                            PerceptionStimulusKind kind = PerceptionStimulusKind.Damage);
void Manager.SetTeamAttitude(int observerTeam, int targetTeam, PerceptionTeamAttitude attitude);
void Manager.SetSameTeamFriendly();
void Manager.CopyTeamAttitudes(NativeArray<byte> source);
AIPerceptionMemoryStats Manager.GetMemoryStats();

// 变化事件
void Manager.AddListener(IPerceptionEventListener listener);
void Manager.RemoveListener(IPerceptionEventListener listener);
void Manager.PublishEvent(in PerceptionEvent transition);

// 观察者
bool Perception.HasSightDetection;
int Perception.SightDetectedCount;
IPerceptible Perception.GetClosestSightTarget();
void Perception.GetAllSightDetections(ref NativeList<DetectionResult> results);
```

## <a id="validation"></a>验证

打开 `Window > General > Test Runner`，选择 EditMode，运行 `CycloneGames.AIPerception.Tests.Editor`。测试覆盖注册表、传感器规则、阵营、快照确定性、生命周期、分配证据与编辑器诊断。生产预算应在目标 Player 构建中实测帧成本与内存后确定。
