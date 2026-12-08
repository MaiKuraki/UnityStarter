# HybridCLR 集成

[English](README.md) | 简体中文

HybridCLR Provider 实现通用 `hot-update` Step，编译配置的 Assembly，发布 DLL
Output 与共享 AOT Metadata，并登记下游 Content 与 Player Step 使用的暂存输出。

当前 Package：`com.code-philosophy.hybridclr` `9.1.0`。

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR`，并分配给已启用的
`hot-update` 构建节点。

| 字段 | 约定 |
| --- | --- |
| `Assembly Output Groups` | 一个或多个部署组 |
| `Deployment Group ID` | 下游 Content 配置使用的稳定身份 |
| `Assembly Definitions` | `Assets/` 下的项目 asmdef |
| `DLL Output Directory` | `Assets/` 下的构建专用目录 |
| `AOT Metadata Directory` | `Assets/` 下的共享构建专用目录 |
| `Auto-Provision Toolchain` | 允许 Preflight 安装或修复 HybridCLR Toolchain |

Group Output 与 AOT Directory 不得重叠。非空输出目录必须包含有效的
`.buildpipeline-owner.json`。

Package asmdef 会被拒绝。Provider 不解释 Group ID。

Capability Gate 只控制构建选择，不改变 Unity asmdef 编译。受控 Assembly 还必须
声明匹配的 `defineConstraints`。

## 本次 Editor Session 的程序集设置

Preflight 计算 Active Output Group，并更新当前 Editor Session 的 HybridCLR
Settings：

- `hotUpdateAssemblyDefinitions`：Active Group 的 asmdef
- `hotUpdateAssemblies`：清空
- `preserveHotUpdateAssemblies`：清空

集成不调用 `HybridCLRSettings.Save()`。正常成功与失败清理都会恢复原数组。
Desktop Player 发布前会检查暂存输出中的 `ScriptingAssemblies.json`。

## 产物

```text
<group-output>/
  <AssemblyName>.dll.bytes
  HotUpdate.bytes

<aot-output>/
  <AssemblyName>.dll.bytes
  AOT.bytes
```

`HotUpdate.bytes` 与 `AOT.bytes` 是同一目录中二进制 Assembly Payload 的 JSON
Manifest。

## Clean

```mermaid
flowchart LR
    A["验证 Groups"] --> B["Provision Toolchain"]
    B --> C["生成 HybridCLR Output"]
    C --> D["执行所选 Processor"]
    D --> E["验证 Manifest 与 DLL"]
    E --> F["暂存输出发布"]
```

没有 Processor 时，Clean 直接发布标准 HybridCLR Output。集成可通过
`IHybridCLRHotUpdateProcessor` 增加 Provider 专用 Generation Path 与
Post-processing。

## Release Baseline

Clean Release 在以下条件全部满足时发布 Baseline：

- Request 是 Qualified Release
- Incrementality 为 Clean
- 恰好一个 Player 构建节点直接依赖该 Hot Update 构建节点
- 所有 Step 与 Publication 成功

Baseline 目录：

```text
<BuildRoot>/.buildpipeline/baselines/hybridclr/
  <BuildTarget>/<ScriptingBackend>/<release-key>/
    baseline.json
    AOT/*.dll
```

`baseline.json` 记录 Target、Backend、Unity Version、HybridCLR Identity、
Settings Hash、Player Settings、Assembly Inventory、Source Provenance、文件大小
与 SHA-256。

## Incremental

Incremental 使用经过验证的 Baseline 编译 Hot Update DLL。编译前，
`HybridCLRReleaseBaselineAotScope` 替换隐式 Stripped AOT Directory；所选
Processor 完成后恢复。

Provider 中立 Processor Contract 为 `IHybridCLRHotUpdateProcessor`：

```text
IncludeVendorOutputPaths
IncludeVendorAotBinding
ConfigureGenerationPlan
ResolveHotUpdateAssemblySourceDirectory
ProcessCleanGeneration
ProcessIncrementalGeneration
```

纯 HybridCLR 构建不传 Processor。集成专用行为在该目录之外实现。

## 限制

- 每次 Run 只支持一个进程级 HybridCLR Generation Session。
- 同一 Run 不允许出现多个 HybridCLR Family 构建节点。
- 多个部署身份使用 Assembly Output Groups。
- HybridCLR 与单次构建 `ENABLE_CHEAT` 不能同时用于 Player Build。
- `Auto-Provision Toolchain` 需要 Git 与网络访问。

## CI

1. 恢复精确 Unity Editor、HybridCLR Package、Settings、Platform SDK 与 Generated
   Native Data。
2. Provision Toolchain，或启用 `Auto-Provision Toolchain`。
3. 调用 Batch Mode Build Entry Point。
4. 归档 Hot Update Output、AOT Metadata、Result Evidence；合格构建同时归档
   Baseline。

## Recovery

Recovery 未完成时，**Build > Pipeline > Workspace Health** 阻止正常构建。不要
手工删除 Journal、Ownership Marker、Output Folder 或 Baseline。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Toolchain 缺失 | Provision Toolchain 或启用 Auto-Provision |
| Output Ownership 不匹配 | 使用新的输出根或恢复 `HybridCLROutputTransaction` |
| Release Baseline 未发布 | 验证 Clean Release 和一个直接 Player Consumer |
| Incremental Baseline 被拒绝 | 恢复匹配的完整 Baseline |
| 多个 HybridCLR 构建节点 | 合并为一个构建节点并使用 Output Groups |
| Cheat Player 被拒绝 | 禁用单次构建 Cheat |
