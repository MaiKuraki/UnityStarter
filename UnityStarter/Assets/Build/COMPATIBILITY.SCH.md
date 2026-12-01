# 集成兼容

[English](COMPATIBILITY.md)

`Assets/Build` 里的可选集成在写入项目状态前会解析一条执行决策。本文覆盖决策的消费方式、新集成的注册，以及证据与资格验证规则。

## 目录

- [1. 使用决策](#1-使用决策)
- [2. 策略](#2-策略)
- [3. 规则与 Probe](#3-规则与-probe)
- [4. 证据](#4-证据)
- [5. 资格验证](#5-资格验证)
- [6. 故障排查](#6-故障排查)

## 1. 使用决策

构建回调解析一次决策后分支，受保护代码只在 `Active` 下运行。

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

    // Start your guarded transaction here.
}
```

`BuildPipelineRunner` 在改动构建状态前解析全部已注册 Probe，并缓存本次构建的结果。全局 Player Build 回调复用缓存，因此从可组合管线之外发起的构建得到同一策略。

## 2. 策略

| 策略 | 状态写入 | 构建 | 条件 |
| --- | --- | --- | --- |
| `Active` | 允许 | 继续 | 集成接管、且有资格证据的契约 |
| `Inert` | 无 | 继续 | 包缺失，或 vendor 自己管理受保护状态 |
| `Passive` | 无 | 继续，附诊断 | 没有已验证规则 |
| `Blocked` | 无 | 改动前失败 | Probe 解析失败 |

未匹配环境解析为 `Passive`。`Active` 规则只有在项目自有的资格目录中存在该 contract、Unity Stream 与包发布号的记录时才生效，否则降级为 `Passive`。只添加版本区间不会启用 Guard。

## 3. 规则与 Probe

Probe 实现 `IIntegrationContractProbe`，带 `[IntegrationContractProbeRegistration]`，按顺序返回规则，首个匹配生效。probe id 只能使用小写 ASCII 字母、数字、`.`、`_`、`-`。

```csharp
[IntegrationContractProbeRegistration("example-guard", "com.example.package")]
public sealed class ExampleGuardContract : IIntegrationContractProbe
{
    private static readonly IntegrationCompatibilityRule[] QualificationRules =
    {
        new IntegrationCompatibilityRule(
            "guarded-band", "example-editorprefs",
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

    public IntegrationCapabilityEvidence Probe(BuildEnvironmentSnapshot environment)
    {
        bool registered = environment.TryGetPackage(
            PackageName, out InstalledPackageSnapshot package);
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

`Probe` 只读取可观测事实：`TryGetPackage`、`HasEditorType` 与快照字段，不实例化 vendor 类型，也不写状态。Probe 类型位于 `Build.Pipeline.Editor` 程序集，因此证据属性的 setter 保持 internal，已声明的规则在运行期不可变。包可能缺失时，再加一条 `AppliesWhenPackageMissing = true` 的规则，让缺失场景解析为 `Inert` 而不是落到 `Passive`。

版本边界是数值型半开区间，留空表示无界。prerelease 与 build 后缀会被忽略，缺少的 patch 段补零。Contract ID 使用能力名称而非发布号，规则变化时契约保持不变。

集成的每个构建回调都必须按 `AllowsStateMutation` 与 `BlocksBuild` 分支。probe id 重复、Probe 构造失败或抛异常都会产生 `Blocked` 决策。

## 4. 证据

```text
.buildpipeline/compatibility/<runId>.json         归档决策
.buildpipeline/compatibility/active.json          最新决策
.buildpipeline/compatibility/qualification.json  项目自有的资格证据
```

`Write(projectRoot, decisions, runId)` 只序列化一次，把同一份字节发布到两个文件。`Read(projectRoot, runId)` 取归档文档，`Read(projectRoot)` 取最新文档。每份文档包含 `documentType`、每个 Probe 一条记录、聚合指纹，以及基于规范化载荷的校验和。`Read` 与 `Validate` 会拒绝非法头部、校验和不符、未知策略，以及在非 `Active` 下声明状态写入的记录。

把 `aggregateFingerprint` 纳入 release provenance，工具链变化会让 Incremental Baseline 失效。受保护事务的 journal 记录 `contractId` 与 `compatibilityFingerprint`，Recovery 要求与创建该 journal 时一致的 contract id。替换模块前先清理未完成的 recovery evidence。

证据与 journal 文件使用无 BOM 的 UTF-8。磁盘路径用 `Path.Combine`，文档内的路径用 `/`。路径比较在 Windows 大小写不敏感，其他平台大小写敏感。受保护写入前会拒绝符号链接与 junction，文件按进程 umask 创建。Journal 各阶段分开写入，因为每个阶段都是崩溃恢复屏障。

## 5. 资格验证

规则只有在对应 Unity Stream 与包发布号上跑过真实 Player Build 之后才算 `Qualified`。EditMode 测试与源码审查不能验证 vendor 行为。

对你要支持的每个组合：

1. 在干净工作区的 `Assets/Resources` 下放一个用户 canary 文件及其 `.meta`。
2. 先跑一次选中该集成的 Clean Player Build，再跑一次 batchmode 入口构建。
3. 断言 canary 内容与 `.meta` GUID 未改变，且没有意外残留文件。对 `Active` 规则，追加一次无测试程序集的构建、一次硬中断恢复、一次 content-only 构建。
4. 归档决策文档、终态 manifest、Unity Log 与包锁证据，然后为每个已验证组合写入一条资格目录记录。

`.buildpipeline/compatibility/qualification.json`：

```json
{
  "documentType": "integration-compatibility-qualification",
  "schemaVersion": 1,
  "entries": [
    {
      "contractId": "example-editorprefs",
      "unityStream": "6000.0",
      "packageRelease": "1.0.0",
      "evidenceSha256": "<64 位十六进制字符>"
    }
  ]
}
```

`evidenceSha256` 是归档决策文档的 SHA-256。没有目录记录时，所有 `Active` 规则都会解析为 `Passive`。模块不附带项目特有的版本列表。

## 6. 故障排查

| 现象 | 处理 |
| --- | --- |
| 构建被 `Integration compatibility check failed` 阻止 | 读取证据文档中的 `decision.Reason`，修正 Probe 注册 |
| 决策为 `Passive` | 添加匹配规则，完成第 5 节验证并提交资格目录 |
| 决策为 `Inert` 但资产被修改 | 把所有状态写入移到 `AllowsStateMutation` 之后 |
| 证据校验失败 | 保留文件作为诊断产物并重跑构建，不要编辑 |
| Recovery 拒绝 journal | `contractId` 不一致；替换模块前先恢复未完成证据 |
