# CycloneGames.Logging

[English](README.md) | [简体中文](README.SCH.md)

`CycloneGames.Logging` 提供 CycloneGames 各包共享的、不依赖 Unity 的日志生产者契约。调用代码通过它提交带分类的日志记录；队列、线程、sink、文件格式、Unity 生命周期和具体后端由宿主选择。

包版本为 `1.0.0`。Core assembly 名称为 `CycloneGames.Logging.Core`，并设置 `noEngineReferences: true`；公共生产者 API 位于 `CycloneGames.Logging` namespace。消费方 asmdef 需要显式声明 assembly 依赖。

## 特性（Features）

日志包族包含三个 package root：

| Package | 职责 | Unity 依赖 |
| --- | --- | --- |
| `com.cyclone-games.logging` | 生产者契约与安全的进程级 fallback | 无 |
| `com.cyclone-games.logging.pipeline` | 由宿主显式拥有的队列、路由、sink、监控与关闭流程 | 无 |
| `com.cyclone-games.logging.unity` | Unity settings、bootstrap、Console bridge、Editor 工具与示例 | 必需 |

## 安装（Installation）

要接入该包，先在消费包的 `package.json` 中加入 `"com.cyclone-games.logging": "1.0.0"`，
然后在生产者 asmdef 的 `references` 中加入 `CycloneGames.Logging.Core`。

基础 package ID 为 `com.cyclone-games.logging`，不依赖 Unity 的实现位于
`Core/`，并编译为 `CycloneGames.Logging.Core`。
`CycloneGames.Logging.Pipeline` 包含 `Runtime/` 与 `Tests/`；
`CycloneGames.Logging.Unity` 额外包含 `Editor/`、`Samples/` 与
`Documents~/`。

业务包只依赖本包，不引用 Pipeline 或 Unity composition 包。具体后端由宿主选择并拥有，因此可复用包可以运行在 Unity、命令行测试、headless 进程和其他 C# host 中。

`LogRuntime.Writer` 提供唯一的进程级 writer 槽位。

## 核心概念（Core concepts）

| 类型 | 用途 |
| --- | --- |
| `ILogWriter` | 与后端无关的接纳与写入接口 |
| `LogSeverity` | 有序的 `Trace`、`Debug`、`Info`、`Warning`、`Error` 与 `Fatal`；`None` 是过滤哨兵 |
| `LogChannel` | 绑定显式 writer 或当前进程级 writer 的不可变 category |
| `LogChannelExtensions` | 统一的级别方法，以及 string、延迟 builder、generic-state 和 exception 重载 |
| `LogWriterGuard` | 校验生产者输入，并隔离非灾难性后端故障 |
| `LogRuntime` | 原子安装并按引用身份安全交接不拥有生命周期的进程 fallback |
| `NullLogWriter` | 宿主尚未安装后端时使用的静默默认实现 |

`ILogWriter` 只面向生产者。Sink 注册、flush、shutdown 与 disposal 由具体 owner 负责。

Category 是稳定标识符。使用 `CycloneGames.<Package>[.<Area>]`，例如 `CycloneGames.AssetManagement.Download`。消息文本不重复 category。异常使用 exception 重载，让后端收到异常类型、stack 和 inner exception，而不是只保留 `Exception.Message`。

## 第一个工作流：添加包内日志门面（Workflow）

每个产生日志记录的非 Core assembly，都在一个内部文件中集中创建 category，例如 `Diagnostics/AssetManagementLog.cs`：

```csharp
using System;
using CycloneGames.Logging;

internal static class AssetManagementLog
{
    internal const string Category = "CycloneGames.AssetManagement";
    internal static readonly LogChannel Channel = LogChannel.Create(Category);

    internal static LogChannel Create(ILogWriter logWriter)
    {
        return LogChannel.Create(
            Category,
            logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
    }
}
```

这个 assembly-local facade 只集中 category，并统一各模块的调用方式：

- 静态入口或 Unity 拥有的入口使用 `AssetManagementLog.Channel`；
- 通过构造创建的服务接收 `ILogWriter`，并调用 `AssetManagementLog.Create(logWriter)`；
- 实现文件不临时创建 category；
- Samples、Tests、Runtime 与 Editor assembly 如果拥有不同 category，就使用互不冲突的 facade 类型名。

### 严格 PureCore 边界

包契约需要诊断时，无引擎的 PureCore assembly 可以直接引用 `CycloneGames.Logging.Core`。该契约不依赖 Unity，队列、sink、文件与关闭流程的所有权仍留在 Core 之外。

严格 Core 不得引用 `CycloneGames.Logging.Pipeline`、`CycloneGames.Logging.Unity` 或 `<Module>.Integrations.Logging`。如果 Core 必须在不安装任何 Logging package 时单独使用，就自行拥有最小的模块专属 port，例如 `IAssetDiagnostics`、disabled 实现以及诊断级别/category 模型。可选 adapter 放在 `<Module>.Integrations.Logging`，同时引用模块 Core 与 `CycloneGames.Logging.Core`。

Assembly 独立和 package 安装独立是不同问题。Core asmdef 可以完全不引用 Logging，但如果同一个物理 UPM package 内的其他 assembly 需要 Logging，该 package root 仍会声明 `com.cyclone-games.logging`，安装整个 package 时仍会解析该依赖。必须在不安装任何 Logging package 的情况下单独使用 Core 时，需要拆成独立的物理 Core package root。

## 快速开始（Quick start）

普通 C# 服务优先通过构造函数显式注入：

```csharp
public sealed class CacheService
{
    private readonly LogChannel _log;

    public CacheService(ILogWriter logWriter)
    {
        _log = AssetManagementLog.Create(logWriter);
    }

    public void Clear()
    {
        _log.Info("Cache cleared.");
    }
}
```

需要显式静默时，传入 `NullLogWriter.Instance`，不要用 `null` 表达该选择。

静态入口和 Unity 拥有的入口可以跟随进程级 writer：

```csharp
private static readonly LogChannel Log = AssetManagementLog.Channel;

Log.Warning("The download queue reached its soft limit.");
```

`LogChannel.Create(category)` 每次调用都会解析 `LogRuntime.Writer`，因此可以观察到宿主控制的替换。`LogChannel.Create(category, writer)` 始终绑定传入的 writer。

对于经过测量的热路径，不要预先构造可能被过滤的插值字符串。将 state 单独传入，并使用 static 或缓存的 delegate：

```csharp
Log.Debug(
    itemCount,
    static (value, builder) => builder.Append("Queued items: ").Append(value));
```

合规 writer 只在记录通过接纳检查后调用 builder。该写法避免了示例中的闭包与预格式化字符串，但具体后端或 sink 仍可能分配内存。

## 生命周期与所有权

`LogRuntime` 只拥有一个原子的 `ILogWriter` 引用：

- `TryInstallWriter` 只在静默默认实现仍被安装时成功；`NullLogWriter` 哨兵不能取得 owner 身份；
- `TryReplaceWriter(expected, replacement)` 按引用身份执行受保护的交接；
- `TryResetWriter(expected)` 只允许预期的非哨兵 owner 恢复静默默认值。

这些方法都不会 flush 或 dispose writer。组合根必须保留具体 owner，停止或重定向生产者，按引用身份重置进程级引用，再按后端契约 drain 并 dispose。除非能独立证明所有权，否则不要 dispose 返回的 writer。

## 故障与限制

通过 `LogChannel` 和 `LogWriterGuard` 的调用是观察性的。Writer 或延迟 formatter 抛出的非 `OutOfMemoryException` 会被隔离；`IsEnabled` 返回 `false`，写入调用直接返回，不改变业务控制流。`OutOfMemoryException` 仍会向上传播。

调用方错误会在 dispatch 前暴露：

- 创建 channel 时拒绝空白 category 或显式 `null` writer；
- 有效 channel 拒绝 `null` builder 或 exception；
- `default(LogChannel)`、`LogSeverity.None`、未知 severity 值与 `NullLogWriter.Instance` 都是静默路径，不调用 writer 或 builder。

`LogWriterGuard.TryWrite* == true` 只表示 writer 调用正常返回，不证明记录已经入队、到达 sink、完成 flush 或完成持久化。直接调用 `ILogWriter` 会绕过 guard，只适合受控的 adapter/backend 代码。

## 线程、性能与 AOT

`LogRuntime.Writer` 使用 `Volatile` 与 `Interlocked` 进行原子发布和替换。契约本身不加锁，也不规定后端的线程亲和性。每个 `ILogWriter` 实现必须支持其所有生产者实际使用的线程。

静默、禁用的 severity 与无效 severity 路径会在 builder 执行前短路。Generic-state builder 可以避免捕获闭包。真实分配率、吞吐、延迟与竞争取决于选定 writer 和 sink，必须在代表性的 Player build 中 profile。

Runtime 不使用 Unity API、反射发现、动态代码生成、unsafe code 或隐式生命周期回调。静态分析可以将其用于面向 AOT 的组合，但 IL2CPP、stripping、平台与目标设备行为仍需要在消费方 build 中验证。

## 持久化与隐私

本包不写入文件、asset、preference、registry 或 cache，不拥有序列化数据，也不需要清理。持久化、保留周期、路径策略、脱敏与隐私由选定 sink 和应用 owner 负责。

调用方的文件路径与成员名属于生产者契约的一部分。将它们转发到文件或远程系统时，应视为可能包含敏感信息的元数据。

## 集成工作流

普通 CycloneGames 包按以下步骤接入：

1. 在 `package.json` 中加入 `"com.cyclone-games.logging": "1.0.0"`。
2. 在每个生产者 asmdef 的 `references` 中加入 `CycloneGames.Logging.Core`。
3. 新增一个 assembly-local `Diagnostics/<FeatureName>Log.cs` facade。
4. 构造型服务注入 `ILogWriter`，进程级 channel 只用于静态入口或 Unity 拥有的边界。
5. 由应用 composition root 选择 `CycloneGames.Logging.Pipeline`、`CycloneGames.Logging.Unity` 或其他 `ILogWriter` 实现。

该接入不需要 PlayerSettings scripting symbol。可选 adapter 放在独立 integration assembly 中，不把条件编译散布到业务代码。

在 `Assets/` 下的 asset-style checkout 中，`package.json` 不会自动启用或排序本地 package dependency，显式 asmdef 引用才是编译事实。作为 UPM package 分发时，manifest dependency 还会参与 package resolution。

## 验证（Validation）

最小包验证：

1. 确认 `CycloneGames.Logging.Core.asmdef` 没有引用，并保持 `noEngineReferences: true`。
2. 运行 `CycloneGames.Logging.Core.Tests.Editor`。
3. 验证 ambient channel 能观察到身份安全的 writer 替换，而显式绑定 channel 不会改变。
4. 验证 disabled 与无效 severity 路径不会调用延迟 builder。
5. 只安装本日志包族中的 `com.cyclone-games.logging`，编译一个代表性业务包。
6. 让严格 PureCore assembly 直接引用 `CycloneGames.Logging.Core` 并编译，同时单独编译可选 integration。需要 package 安装独立时，改为使用模块本地诊断 port 编译 Core。
7. 运行项目源码/analyzer 检查，禁止直接平台输出 API 与临时 channel 构造。

这些检查只能建立对应的已测试契约，不能单独证明 Player 性能、IL2CPP、stripping 或目标平台行为。
