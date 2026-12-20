# BehaviorTree 测试指南

[English](README.md) | 简体中文

本文说明 `CycloneGames.BehaviorTree` 的功能验证与有界 Benchmark 运行流程。

## 特性

- 功能与证据测试程序集清单。
- EditMode 与 PlayMode 快速验证流程。
- 有界 Benchmark 冒烟工作流。
- 可复现的 Batchmode 命令与证据字段。

## 安装与依赖

测试程序集位于包目录中并使用 Unity Test Framework，不属于运行时依赖。可从工程的 Test Runner 或 Batchmode 运行。

## 核心概念：测试程序集

| 平台 | 程序集 | 覆盖范围 |
| --- | --- | --- |
| EditMode | `CycloneGames.BehaviorTree.Tests.Editor` | 纯代码树、编译器与创作校验、黑板、调度、Editor 安全、源码完整性 |
| EditMode，条件激活 | `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` | 平面树所有权、Job、句柄、Native 状态、确定性 Hash |
| EditMode | `CycloneGames.BehaviorTree.Tests.Performance.Editor` | 分配守卫与 Benchmark Session 工具 |
| PlayMode | `CycloneGames.BehaviorTree.Tests.PlayMode` | Runner 生命周期、场景注册、PlayMode Benchmark 路径 |

测试程序集均为 `autoReferenced: false`。只有 Burst、Collections 与 Mathematics capability symbol 激活时，DOD 测试程序集才会出现。

集成包各自持有测试程序集：

- `CycloneGames.BehaviorTree.Integrations.EnvQuery.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.Perception.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.Spatial.Tests.Editor`
- `CycloneGames.BehaviorTree.Networking.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.DeterministicMath.Tests.Editor`

修改跨包边界时，运行对应包测试。

## 快速开始与工作流

1. 打开 `<repo-root>/UnityStarter`。
2. 打开 `Window > General > Test Runner`。
3. 运行基础 EditMode 程序集。
4. 运行条件激活的 DOD 与 Performance EditMode 程序集。
5. 运行 PlayMode 程序集。
6. 运行受修改影响的集成与 Networking 程序集。

分配敏感修改应在 warmup 后运行聚焦分配测试。编译器或运行时修改应运行完整基础 EditMode 套件。

## Benchmark 冒烟测试

打开 `Tools > CycloneGames > Behavior Tree > Behavior Tree Benchmark`。

先用 `64` 个 agent、`2` 个 leaf、一次 read、一次 write、无 decorator layer、四个 tracked key、八帧 warmup、六十帧 measurement、每帧一次 tick。确认结果有效且 CSV/JSON 可导出后，再运行矩阵或 soak。

Benchmark 使用 synthetic workload，不包含正式游戏中的渲染、玩法系统、Transport、资源流或平台服务。

## 验证命令

把 executable 与输出路径替换为当前机器上的有效路径：

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform EditMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.Editor' `
  -testResults '<output>/behavior-tree-editmode.xml' `
  -logFile '<output>/behavior-tree-editmode.log'
```

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform PlayMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.PlayMode' `
  -testResults '<output>/behavior-tree-playmode.xml' `
  -logFile '<output>/behavior-tree-playmode.log'
```

可选程序集使用各自声明的 Assembly Name 运行。记录退出码、测试计数、XML、日志、项目设置变化、Unity 版本与未运行的条件程序集。

## 解释结果

| 字段 | 含义 |
| --- | --- |
| `PotentialTicks` | 所有 synthetic agent 都可执行时的理论 tick 数 |
| `ExecutedTicks` | Scheduling profile 过滤后的实际 tick 数 |
| `AverageFrameMilliseconds` | Benchmark loop 的测得时间，不是完整渲染帧时间 |
| `ManagedMemoryDeltaBytes` | 采样的 managed heap 差值 |
| `PeakManagedMemoryBytes` | 采样的 managed heap 峰值，不含 native 与 GPU 内存 |
| `ProductionBudgetPassed` | 结果相对配置阈值，不是平台认证 |

只有 revision、Unity 版本、Backend、硬件、电源状态、工作负载与后台活动均记录且足够等价时，结果才可比较。生产预算需要目标设备上的 release Player 测量。

## 新增测试

- 纯运行时、编译器、黑板与调度契约放入最接近的 EditMode fixture。
- 场景、组件生命周期与逐帧推进放入 PlayMode。
- Native 句柄、Job 所有权与过期请求放入 DOD 程序集。
- 事务路径同时断言拒绝结果与没有部分写入。
- 在 `finally` 或 teardown 中释放树、黑板、Scheduler、Native owner 与订阅。
- 正确性断言与噪声较大的 wall-clock budget 分开。

## 验证

只有受影响的 base、条件、PlayMode 与集成程序集均记录退出码和测试计数后，才能接受修改。无法运行的程序集必须单独记录。
