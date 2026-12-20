# CycloneGames.Logging.Unity

[English](README.md) | 简体中文

`CycloneGames.Logging.Unity` 在 Unity 中组合日志契约与 Pipeline。它提供 Unity 生命周期接入、序列化 `LoggingSettings` asset、Unity Console 投递、Editor 工具与构建期覆盖。

## 特性

- 首个 scene 前自动执行 Unity lifecycle bootstrap。
- 可在主线程显式初始化。
- 确定性的 settings 解析：可选 Provider、Profile id 与解析元数据。
- 根据目标平台与 settings 使用 threaded 或 caller-pumped processing。
- Unity Console handoff 有界，并在 Editor 中保留 source location。
- 可配置 process console、Unity Console 与 file sink。
- Edit Mode pipeline owner 处理 domain reload。
- 构建期 settings override 与恢复流程采用 fail-closed。

业务 assembly 仍只引用 logging contract。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.logging.unity` `1.0.0` |
| Unity | `2022.3` |
| 已验证编译版本 | `2022.3 LTS`、`6000.0 LTS`、`6000.3 LTS`、`6000.7`（零警告零错误） |
| Runtime 依赖 | Logging `1.0.0`、Logging.Pipeline `1.0.0` |
| Runtime assembly | `CycloneGames.Logging.Unity` |
| Editor assembly | `CycloneGames.Logging.Unity.Editor` |

可选的 `CycloneGames.Logging.Unity.Samples` 程序集与示例内容不属于本包，位于独立的 [CycloneGames.Logging.Unity.Sample](../CycloneGames.Logging.Unity.Sample/README.SCH.md) 包中，`autoReferenced: false`。

本包放在应用 composition root。

## 快速开始

1. 选择 `Tools/CycloneGames/Logging/Create Default Settings`。
2. 编辑 `Assets/Resources/CycloneGames.Logging.Unity/LoggingSettings.asset`。
3. 至少启用一个 sink。
4. 让 automatic bootstrap 运行，或在主线程显式初始化。

Runtime 上下文：

```csharp
using CycloneGames.Logging.Unity;

LoggingInitializationResult initialized =
    LoggingBootstrap.Initialize(settings);

if (!initialized.IsInitialized)
{
    Debug.LogError($"Logging initialization failed: {initialized.Status}");
}
```

`settings` 是 Unity authoring 的 `LoggingSettings` asset，或显式传入的实例。

## 核心概念

`LoggingBootstrap` 持有自己创建的 pipeline。`LogRuntime.Writer` 仍是唯一 ambient writer 槽位。业务代码通过 `LogChannel` 或 `ILogWriter` 写入。

Unity Console 投递有两个独立边界：

1. `LogPipeline` queue limit 与 overflow policy。
2. `UnityConsoleLogSink` main-thread handoff limit 与 overflow policy。

Sink 注册成功后才把所有权转给 pipeline。显式构造的 sink 在此之前由调用方持有。

## 第一个工作流

写入一条记录，然后关闭 Unity pipeline：

```csharp
LogChannel log = LogChannel.Create("MyGame.Startup");
log.Info("Startup complete.");

LogPipelineShutdownResult shutdown =
    LoggingBootstrap.Shutdown(LogFlushMode.Buffered);
```

Shutdown 未完成时，先释放阻塞的 sink 或依赖，再调用 `Shutdown` 或 `Reinitialize`。旧 pipeline 未完成关闭时，`Reinitialize` 不会创建替代实例。

## 生命周期与限制

- `Initialize`、`Reinitialize` 与 `Shutdown` 必须在 Unity 主线程调用。
- WebGL Player 强制 single-thread processing，并禁用 file output。
- 没有 settings 时，Dedicated Server 默认使用 process console output。
- Runtime settings 在初始化时复制，不回写 asset。
- Settings 按显式参数、可选 Provider、Player build override、Resources 资产、内置默认值的顺序解析；`LoggingInitializationResult` 返回来源、Profile id 与平台调整项。
- File output 是明文，密钥和应用数据必须在到达 sink 前完成脱敏。
- Build override 是 Editor preprocessing 输入，不是 Player runtime command-line setting。

## 验证

当前测试 assembly 为 `CycloneGames.Logging.Unity.Tests.Editor`。

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Logging.Unity.Tests.Editor' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/logging-unity-editmode'
```

## 示例

- [CycloneGames.Logging.Unity.Sample](../CycloneGames.Logging.Unity.Sample/README.SCH.md)
- [示例工作流与所有权指南](../CycloneGames.Logging.Unity.Sample/Samples/README.SCH.md)
- [Sample workflow and ownership guide](../CycloneGames.Logging.Unity.Sample/Samples/README.md)

## 深层参考

- [完整中文 Unity Integration 参考](Documentation~/UnityIntegrationReference.SCH.md)
- [Unity integration reference](Documentation~/UnityIntegrationReference.md)
