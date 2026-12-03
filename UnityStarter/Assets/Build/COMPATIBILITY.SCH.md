# 集成兼容

[English](COMPATIBILITY.md)

可选集成在修改项目状态前解析兼容决策。Build Callback 必须先检查 `BlocksBuild` 与 `AllowsStateMutation`，再进入受保护代码。

## 策略

| 策略 | 状态写入 | 构建 |
| --- | --- | --- |
| `Active` | 允许 | 使用受保护 Contract 继续 |
| `Inert` | 禁止 | 不挂载 Guard，继续 |
| `Passive` | 禁止 | 不挂载 Guard，继续 |
| `Blocked` | 禁止 | 修改前失败 |

未匹配环境解析为 `Passive`。`Active` 规则要求 Agent 资格目录中存在匹配 Contract、Unity Stream 和 Package Release。Batch Mode 构建缺少资格记录时解析为 `Blocked`；交互式 Editor 构建缺少资格记录时使用 `Passive`，因此本地打包不依赖手工恢复 Agent 状态。

Build Profile 选择执行策略：

| 策略 | Batch 缺少资格 | 交互式缺少资格 |
| --- | --- | --- |
| `RequireQualifiedInBatch` | `Blocked` | `Passive` |
| `AllowPassive` | `Passive` | `Passive` |
| `RequireQualifiedAlways` | `Blocked` | `Blocked` |

`RequireQualifiedInBatch` 是默认值。`AllowPassive` 适用于明确接受未挂载 Guard 的项目。`RequireQualifiedAlways` 适用于要求交互式构建也必须有 Guard 的团队。

## Build Callback

```csharp
public void OnPreprocessBuild(BuildReport report)
{
    IntegrationCompatibilityDecision decision =
        IntegrationCompatibilityRegistry.Resolve("pt-build-assets");

    if (decision.BlocksBuild)
    {
        throw new BuildFailedException(decision.Reason);
    }

    if (!decision.AllowsStateMutation)
    {
        return;
    }

    // Begin the guarded transaction.
}
```

`BuildPipelineRunner` 在状态修改前解析已注册 Probe，并缓存本次构建的决策。Player Build Callback 复用同一缓存。

## Probe

Probe 实现 `IIntegrationContractProbe`，使用 `[IntegrationContractProbeRegistration]`，按顺序返回规则，首个匹配规则生效。

```csharp
[IntegrationContractProbeRegistration("example-guard", "com.example.package")]
public sealed class ExampleGuardContract : IIntegrationContractProbe
{
    private static readonly IntegrationCompatibilityRule[] QualificationRules =
    {
        new IntegrationCompatibilityRule(
            "guarded-band",
            "example-editorprefs",
            IntegrationCompatibilityPolicy.Active,
            IntegrationQualificationStatus.Qualified,
            "The package writes temporary Resources assets.")
        {
            PackageVersionFrom = "1.0.0",
            PackageVersionBefore = "2.0.0"
        }
    };

    public string ProbeId => "example-guard";
    public string PackageName => "com.example.package";
    public IReadOnlyList<IntegrationCompatibilityRule> Rules => QualificationRules;

    public IntegrationCapabilityEvidence Probe(
        BuildEnvironmentSnapshot environment)
    {
        bool registered = environment.TryGetPackage(
            PackageName,
            out InstalledPackageSnapshot package);
        return new IntegrationCapabilityEvidence
        {
            PackageName = PackageName,
            PackageRegistered = registered,
            PackageVersion = registered ? package.Version : string.Empty,
            PackageSource = registered ? package.Source : string.Empty,
            UnityVersion = environment.UnityVersion,
            UnityStream = environment.UnityStream,
            ActiveBuildTarget = environment.ActiveBuildTarget
        };
    }
}
```

版本范围是数值型半开区间。Prerelease 和 Build Suffix 会被忽略，缺少的 Patch 段补零。Package 可能缺失时，添加 `AppliesWhenPackageMissing = true` 的规则，让缺失场景解析为 `Inert`。

Probe 实现必须位于 `Build.Pipeline.Editor` Assembly，因为 Evidence Setter 是 internal。

Probe ID 重复、构造失败或 Probe 抛异常都会产生 `Blocked`。

## Evidence

```text
.buildpipeline/compatibility/<runId>.json
.buildpipeline/compatibility/active.json
<agent-config>/qualification.json                          # 通过 BUILD_PIPELINE_QUALIFICATION_PATH
<project>/.buildpipeline/compatibility/qualification.json  # 本地回退
```

`Write(projectRoot, decisions, runId)` 只序列化一次，并把相同字节写入归档路径和 active 路径。文档包含 `documentType`、每个 Probe 一条记录、聚合指纹和规范化校验和。

Qualification Catalog 描述 Build Agent 的能力，不属于项目源码，不应提交。CI Agent 应把 `BUILD_PIPELINE_QUALIFICATION_PATH` 设置为 Checkout 之外的绝对路径。变量未设置时，本地开发使用被忽略的工作区回退路径。变量已设置但路径无效时直接失败，不回退。

TeamCity 构建配置示例：

```text
BUILD_PIPELINE_QUALIFICATION_PATH=E:\Software\TeamCity\BuildAgent\conf\build-pipeline\qualification.json
```

Catalog 结构：

```json
{
    "documentType": "integration-compatibility-qualification",
    "schemaVersion": 1,
    "entries": [
        {
            "contractId": "<contract id>",
            "unityStream": "2022.3",
            "packageRelease": "<package version>",
            "evidenceSha256": "<归档资格证据的 sha256>"
        }
    ]
}
```

`.buildpipeline` 本地回退路径已被 Source Qualification 忽略。

BuildData Inspector 会把每个已注册集成的状态显示为 `ACTIVE`、`PASSIVE / GUARD OFF`、`INERT` 或 `BLOCKED`。构建结果 Manifest 会记录所选策略和每个集成决策，字段为 `integrations`。

Evidence 与 Journal 使用无 BOM 的 UTF-8。文档内路径使用 `/`。受保护写入前拒绝 Symbolic Link 与 Junction。

Guarded Journal 记录 `contractId` 和 `compatibilityFingerprint`。Recovery 必须使用创建 Journal 时的 Contract ID。

## 资格验证

`Active` 规则只有在支持的 Unity Stream 和 Package Release 上完成真实 Player 构建后才有效。

1. 在 `Assets/Resources` 下添加 Canary 文件及 `.meta`。
2. 使用该集成执行一次 Clean Player Build。
3. 通过 Batch Mode Entry Point 执行相同构建。
4. 验证 Canary 内容、`.meta` GUID 和输出树。
5. `Active` 还需验证无测试程序集构建、中断恢复和 Content-only 构建。
6. 归档 Decision Document、Terminal Manifest、Unity Log 和 Package Lock。
7. 通过 Build Agent 的 Qualification Catalog 提供匹配记录。

没有资格记录时，匹配的 `Active` 规则在 Batch Mode 下解析为 `Blocked`，在交互式 Editor 下解析为 `Passive`。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| 兼容检查失败 | 读取 `decision.Reason`，修正 Probe Registration |
| `Active` 规则的 Batch Build 为 `Blocked` | 提供匹配的 Agent Catalog Entry |
| 无 Catalog 时交互式构建为 `Passive` | 本地打包继续但不挂载 Guard；提供 Catalog Entry 后启用 |
| 决策为 `Inert` 但资产发生变化 | 把所有状态写入移到 `AllowsStateMutation` 之后 |
| Evidence 校验失败 | 保留文件，并使用相同输入复现 |
| Recovery 拒绝 Journal | 恢复所需 Package 或 Contract 后再执行恢复 |
