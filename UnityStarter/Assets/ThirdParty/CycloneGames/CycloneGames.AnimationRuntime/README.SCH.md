# CycloneGames.AnimationRuntime

[English](README.md) | 简体中文

| | |
| --- | --- |
| 包 | `com.cyclone-games.animation-runtime` |
| Unity | 2022.3 或更高 |
| 依赖 | `com.cyclone-games.logging`、`com.unity.burst`、`com.unity.collections` |
| 程序集 | `CycloneGames.AnimationRuntime.Core`、`.Runtime`、`.Editor` |

## 特性与边界

本包通过一个 `PlayableGraph` 把动画 clip 请求映射为骨骼姿势，提供：

- 固定的层与 playback 拓扑；
- external 或 tick-driven clip 时钟；
- clip、fade、exit time 与归一化 clip 区间；
- linear 与 directional blend node；
- AvatarMask 与逐骨骼软 mask；
- clip 事件、root-motion 过滤与 playback 快照。

本包拥有 `PlayableGraph`、层 mixer 与 clip Playable。它不拥有动画 clip，不加载资源，不负责玩法状态机或相机更新
模型。这些决定由宿主负责。

`CycloneGames.Choreography` 是独立的调度与表现层。AssetManagement、Networking 与 Timeline 都是可选集成，
不会成为本包的依赖。

## 安装与依赖

通过 Unity Package Manager 安装 `com.cyclone-games.animation-runtime`。包声明：

| 依赖 | 用途 |
| --- | --- |
| `com.cyclone-games.logging` | 可选的诊断桥接 |
| `com.unity.burst` | 逐骨骼软 mask job |
| `com.unity.collections` | Native mask 存储 |

`CycloneGames.AnimationRuntime.Core` 设置了 `noEngineReferences: true`。Runtime 与 Editor API 位于不同程序集。
除特别说明外，本文示例使用 Runtime 程序集。

## 快速开始

下面的 Runtime 组件在自己的生命周期内持有一个 graph：

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

public sealed class PoseDriver : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private AnimationClip _clip;

    private AnimationRuntimeGraph _graph;
    private long _step;

    private void Awake()
    {
        _graph = new AnimationRuntimeGraph(
            _animator,
            new[] { AnimationLayerDescriptor.Default });
        _graph.BeginPlayback(
            new AnimationClipRequest(1, 0, 0, _clip, 0d, 1f));
    }

    private void Update()
    {
        double localTime = Time.timeAsDouble % _clip.length;
        _graph.UpdatePlayback(
            new AnimationClipRequest(1, 0, 0, _clip, localTime, 1f));

        _step = _step == long.MaxValue ? 0L : _step + 1L;
        _graph.Commit(new AnimationTick(
            Time.timeAsDouble,
            _step,
            AnimationTimeSource.Update));
    }

    private void OnDestroy()
    {
        if (_graph == null)
        {
            return;
        }

        _graph.ClearCachedPlayables();
        _graph.Dispose();
        _graph = null;
    }
}
```

同一个 Animator 只能绑定一个 `AnimationRuntimeGraph`。第二个绑定会被 `AnimationRuntimeRegistry` 拒绝。

## 核心概念

### Graph 所有权

`AnimationRuntimeGraph` 创建一张 manual `PlayableGraph`、一个 `AnimationPlayableOutput` 与固定层树。调用
`Dispose()` 前 graph 一直有效。

`AnimationRuntimeTree` 把相同的 runtime 拓扑嵌入宿主拥有的 graph。宿主创建并求值根 graph 和 output；tree
只拥有自己的子树。

### 层与 playback

`AnimationLayerDescriptor` 定义一个层。每一层的 playback 容量在构造时固定。`AnimationClipRequest` 用四个稳定
部分标识 playback：

| 字段 | 作用 |
| --- | --- |
| `InstanceId` | 所有者身份 |
| `PlaybackChannel` | 竞争组 |
| `Layer` | Runtime 层 |
| `ClipChannel` | 重叠的 clip 变体 |

相同 key 的重复请求会原位替换当前 playback。槽位复用会递增 generation，因此旧
`AnimationPlaybackHandle` 无法控制新 playback。

### 时间

`AnimationTick` 携带 clip 时钟、transition 时钟、step index 与来源。重复提交已经成功的 step index 是空操作。
`AnimationPlaybackTimeMode` 为每个 playback 选择 `External` 或 `TickDriven`，也可以继承 graph 策略。

完整时间模型见 [RuntimeContracts.SCH.md](Documentation~/RuntimeContracts.SCH.md)。

### 结果

正常 playback 错误通过 `AnimationPlaybackResult` 与 `AnimationOperationStatus` 返回，不抛异常。拒绝后继续
执行时检查 `Succeeded` 或状态值。

## 第一个工作流

启动 clip、调整权重并停止：

```csharp
AnimationPlaybackKey key = new AnimationPlaybackKey(7, 0, 0);
AnimationPlaybackResult result = _graph.BeginPlayback(
    new AnimationClipRequest(key.InstanceId, key.PlaybackChannel, key.Layer, _clip, 0d, 1f),
    new AnimationFade(
        0.2f,
        1f,
        Time.timeAsDouble,
        AnimationFadeEasing.SmoothStep));

if (!result.Succeeded)
{
    Debug.LogWarning(result.Status);
}

_graph.FadePlayback(key, new AnimationFade(
    0.15f,
    0f,
    Time.timeAsDouble));
_graph.EndPlayback(key);
```

请求只修改 runtime 状态。Native Playable 写入发生在 `Commit`。

## 渐进教程

### 使用 Authoring 组件

`AnimationRuntimeBehaviour` 用 `MonoBehaviour` 提供相同的 owned graph 流程。在 Inspector 配置 commit 相位、
layer profile 与 root-motion ownership，然后从玩法代码调用 `BeginPlayback` 与 `CommitNow`。

### 在层内 Blend

通过 `PlayableGraph` 创建 blend node，再接入层：

```csharp
LinearBlendNode gait = LinearBlendNode.Create(
    _graph.PlayableGraph,
    new[] { idle, walk, run },
    new[] { 0f, 0.5f, 1f },
    BlendTimeMode.Normalized);

gait.SetParameter(speed01);
gait.SetTime(phase01);
_graph.SetLayerSource(0, gait.Playable);
_graph.SetLayerSourceWeight(0, 0.9f);
```

宿主拥有 blend node，必须在清除 layer source 前释放它。

### 嵌入宿主 Graph

当外部系统创建 graph 与 output 时使用 `AnimationRuntimeTree`：

```csharp
PlayableGraph hostGraph = PlayableGraph.Create("GameplayGraph");
hostGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

var tree = new AnimationRuntimeTree(
    hostGraph,
    new[] { AnimationLayerDescriptor.Default },
    animator: _animator);

AnimationPlayableOutput output =
    AnimationPlayableOutput.Create(hostGraph, "Animation", _animator);
output.SetSourcePlayable(tree.RootPlayable);

tree.BeginPlayback(request);
tree.Commit(tick);
hostGraph.Evaluate(0f);

tree.Dispose();
hostGraph.Destroy();
```

Tree 不创建 output，也不求值宿主 graph。

## 生命周期与线程

- 在 Unity 主线程构造与释放 graph。
- 在 `Commit` 前调用 playback 变更 API；这些 API 只标记 runtime 状态。
- 从选定的 Unity 相位调用 `Commit`。`FixedUpdate` commit 要求 `Animator.updateMode` 与相位匹配。
- `StopAll()` 保留非活跃 clip Playable 供后续复用。`ClearCachedPlayables()` 销毁该缓存。
- 释放 `AnimationClip` 资源或 AssetManagement lease 前先停止 playback。
- `Dispose()` 释放 graph 拥有的 Playable 与 native 软 mask 存储。

Runtime 不写角色 `Transform`。Root motion 通过 filter 与 `RootMotionApplied` 事件公开，详见
[RuntimeContracts.SCH.md](Documentation~/RuntimeContracts.SCH.md)。

## 深层运行时契约

- [Runtime、时间、事件、Mask 与 root motion](Documentation~/RuntimeContracts.SCH.md)

修改 Playable 所有权、tick 语义、native buffer、事件扫描上限、root-motion 仲裁或 Unity 回调顺序时，应同时更新
该深层契约。

## 性能与容量

Package 将层数限制为 8，每层限制为 8 个 playback 槽位。`AnimationRuntimeLimits` 固定层、事件扫描与事件队列上限。
`Commit` 只遍历占用槽位，没有脏数据时跳过 graph 求值。

Evidence 程序集覆盖以下边界：

- `Playback` 保持在一个 64-byte cache line 内。
- 固定 hot/cold 槽位占用保持 188 bytes。
- 诊断和回调不分配时，warm commit 不产生托管分配。
- 事件队列增长到配置上限，并在 `TrimEventBuffers()` 前保留容量。
- 完整区间 graph 不分配 range 表；exact 软 mask graph 只分配 compact binding 数组。

这些结构约束不能替代帧时间预算。应在目标场景与硬件上运行 Evidence suite。

## 诊断与限制

`GetStats()` 与 `CopyPlaybackSnapshots()` 以无分配方式读取 runtime 状态：

```csharp
AnimationRuntimeStats stats = _graph.GetStats();
var snapshots = new AnimationPlaybackSnapshot[8];
int count = _graph.CopyPlaybackSnapshots(0, snapshots);
```

`IAnimationDiagnostics` 控制消息格式化，`LoggingAnimationDiagnostics` 把消息转给 `CycloneGames.Logging`。

Play Mode 的 Runtime 面板可查看 playback、Playable 复用、拒绝请求、pose hash 与回调相位。关闭 Console 诊断后，
面板仍可读取 graph。

## 可选集成

| Package | 职责 |
| --- | --- |
| `CycloneGames.AnimationRuntime.AssetManagement` | 通过 AssetManagement scope 与 lease 解析 clip |
| `CycloneGames.AnimationRuntime.Networking` | 把权威 animation intent 投影到本地 graph |
| `CycloneGames.AnimationRuntime.Timeline` | 由 Unity Timeline track 驱动 runtime tree |

解析 clip 的释放顺序为：

1. 停止 playback。
2. 调用 `ClearCachedPlayables()`。
3. 释放 clip lease 或关闭 asset scope。
4. Dispose graph 或归还 caller-owned tree。

## 验证

Package 测试程序集：

```text
CycloneGames.AnimationRuntime.Tests.Editor
CycloneGames.AnimationRuntime.Tests.Evidence
CycloneGames.AnimationRuntime.Tests.PlayMode
```

通过 Unity Test Framework 运行。Wave 8 验证记录包含完整的 batchmode 命令、退出码、测试计数与产物。
