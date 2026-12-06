# 编辑器创作与验证

[English](EditorAndValidation.md)

本文说明 `CycloneGames.BehaviorTree` 的 Unity 编辑器工作流、运行时宿主模式、诊断与最小验证记录。

## Editor 程序集

`CycloneGames.BehaviorTree.Editor` 仅用于 Editor。它提供图视图、节点 Inspector、黑板 Schema 编辑、资产校验与 Benchmark 窗口。Runtime 程序集不引用它。

## 创作资产

1. 在工程中创建 `BehaviorTree` 资产。
2. 在图编辑器添加节点并连接父子端口。
3. 需要约束键存在性、类型、默认值或网络范围时，指定 Blackboard Schema。
4. 让 `BTRunnerComponent` 引用该资产。
5. 在 Inspector 选择 Tick Mode。
6. 进入 Play Mode，检查节点状态、当前子节点索引与已耗时。

编辑器把创作节点存入资产。树启动时，`BehaviorTree.Compile` 创建运行时节点；编译与校验错误会在运行时执行前报告。

## 运行宿主模式

| 模式 | 适用场景 |
| --- | --- |
| `Self` | 组件在每次 `Update` tick 一次 |
| `Manual` | 玩法框架持有更新时钟 |
| `Managed` | 共享 round-robin Manager 限制扫描量 |
| `PriorityManaged` | 使用优先级桶与距离 LOD 控制频率 |

Managed Runner 没有 Manager 时会输出一次警告并在本地 tick。要从 Composition root 挂载或显式创建 Manager，才能启用托管调度。

## 黑板诊断

调试生产树时先绑定严格 Schema。Schema 违规会在读取变成静默默认值前指出未知键或类型不匹配。Local-only 对象值不会跨越网络边界。

排查重评估问题时，检查树的 evaluation epoch、Composite 模式与观察键。事件驱动节点会请求重评估；应用无法提供可靠变更信号时，仍可使用轮询模式。

## Benchmark 窗口

打开 `Tools > CycloneGames > Behavior Tree > Behavior Tree Benchmark`。

运行矩阵或 soak 前，先建立有边界的 smoke 配置。窗口会在创建场景或同步运行前校验单字段、派生节点数、Tracked Key 总数与总工作量。

Benchmark 结果描述指定 synthetic workload、Unity 进程、Backend、硬件与电源状态，属于回归证据，不是平台认证。生产预算应在目标设备的 release Player 中测量后确定。

## 测试程序集

| 平台 | 程序集 |
| --- | --- |
| EditMode | `CycloneGames.BehaviorTree.Tests.Editor` |
| EditMode，条件激活 | `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` |
| EditMode | `CycloneGames.BehaviorTree.Tests.Performance.Editor` |
| PlayMode | `CycloneGames.BehaviorTree.Tests.PlayMode` |

集成包与 Networking 包各自持有测试程序集。跨程序集边界的修改必须同时运行对应包测试。

## Batchmode 验证

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform EditMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.Editor' `
  -testResults '<output>/behavior-tree-editmode.xml' `
  -logFile '<output>/behavior-tree-editmode.log'
```

记录退出码、total/pass/fail/skip、Unity 日志、测试 XML、Unity 版本、Backend，以及未运行的条件程序集。不要用 EditMode 结果推断 PlayMode 或 Player 行为。

## 源码检查

- 不保留包内兼容命名空间或任务审查类测试词汇。
- Native ownership 注释与 Scheduler、Flat Tree 的释放顺序一致。
- Serialized field、枚举值、Schema 字符串与网络消息值匹配各自基线。
- 文档链接可解析，代码示例使用当前 API 名称。

返回[包入口](../README.SCH.md)。
