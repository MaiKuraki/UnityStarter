# HybridCLR 集成

[English](README.md) | 简体中文

HybridCLR Provider 实现通用 `hot-update` Step，编译配置的 Assembly，发布 DLL
Output 与共享 AOT Metadata，并登记下游 Content 与 Player Step 使用的暂存输出。

当前 Package：`com.code-philosophy.hybridclr` `10.0.0`。

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR`，并分配给已启用的
`hot-update` 构建节点。

| 字段 | 约定 |
| --- | --- |
| `Assembly Output Groups` | 一个或多个部署组 |
| `Deployment Group ID` | 下游 Content 配置使用的稳定身份 |
| `Assembly Source` | `HotUpdateAssemblySource` 资产，解析 `Assets/` 或 `Packages/` 下的 asmdef |
| `DLL Output Directory` | `Assets/` 下的构建专用目录 |
| `AOT Metadata Directory` | `Assets/` 下的共享构建专用目录 |
| `Auto-Provision Toolchain` | 允许 Preflight 安装或修复 HybridCLR Toolchain |

Group Output 与 AOT Directory 不得重叠。非空输出目录必须包含有效的
`.buildpipeline-owner.json`。

Provider 不解释 Group ID。

## 程序集来源与顺序

每个 Output Group 引用一个 `HotUpdateAssemblySource` ScriptableObject。
`HotUpdateAssemblyDefinitionSource` 是共享层的项目无关来源，保存显式 asmdef
引用。项目可以提供自己的 `HotUpdateAssemblySource` 实现（例如基于稳定资产标识），
来源只负责提供 asmdef 路径，不能绕过共享解析与校验。

`HotUpdateAssemblyResolver` 解析位于 `Assets/` 或 `Packages/` 的所有成员 asmdef，
并在以下情况失败关闭：路径不是持久 `.asmdef` 主资产、名称为空、条目重复、JSON
无效、成员是 Editor-only 或测试程序集。成员集合之外的引用按 AOT 常驻程序集处理，
如果解析到 Editor-only 或测试 asmdef 同样失败。

成员按依赖图排序；生成的 `HotUpdate.bytes` 与暂存顺序中，集合内依赖先于依赖方，
存在依赖环时构建失败。

Capability Gate 只控制构建选择，不改变 Unity asmdef 编译。受控 Assembly 还必须
声明匹配的 `defineConstraints`。

程序集范围在 HybridCLR / HybridCLR + Obfuz 热更步骤配置（`HybridCLRBuildConfiguration`）
的 Assembly Output Groups 中设置，每个组通过 `HotUpdateAssemblySource` 提供来源。
出包时按已启用的组写入 HybridCLR 自己的 Settings（`HybridCLRSettings.asset`），
不需要再手工往里加 asmdef。手写进去的列表只在手动生成时生效，两边一旦不一致，
本地生成的结果和出包结果就对不上。

## 本次 Editor Session 的程序集设置

Preflight 计算 Active Output Group，并更新当前 Editor Session 的 HybridCLR
Settings：

- `hotUpdateAssemblyDefinitions`：Active Group 的 asmdef
- `hotUpdateAssemblies`：清空
- `preserveHotUpdateAssemblies`：清空

集成不调用 `HybridCLRSettings.Save()`。正常成功与失败清理都会恢复原数组。
Desktop Player 发布前会检查暂存输出中的 `ScriptingAssemblies.json`。

## HybridCLR Settings 的字段归属

用 Build 流程出包时，`HybridCLRSettings.asset` 里还要人来维护的只有下面几组字段。程序集列表由构建流程写入。

| 字段 | 归属 |
| --- | --- |
| `hotUpdateAssemblyDefinitions` | 构建期覆盖，结束后恢复 |
| `hotUpdateAssemblies`、`preserveHotUpdateAssemblies` | 构建期清空 |
| `outputLinkFile`、`outputAOTGenericReferenceFile` | 维护；全流程唯一来源，路径改到 `Assets/` 下时同步 `.gitignore` |
| `enable`、`useGlobalIl2cpp`、两个 repo URL | 维护；Provider 与 Toolchain 判定 |
| `linkPreserveLevel`、两个迭代上限 | 维护；影响裁剪面与生成耗时 |

这份列表只在手动执行 `HybridCLR/Generate/*` 时生效，内容应当等于发布用的最小集合。要生成带 Cheat 的产物，跑一次 `cheatBuildMode: Enabled` 的 Build Profile。手改列表会让本地 `link.xml` 带上 Cheat 类型；Incremental 构建不重新生成这个文件，这份残留会被 il2cpp 带进后续产物。

改动任何字段都会改变 `hybridCLRSettingsHash`，已有的 Baseline 随之失效，下一次 Incremental 之前要补一次 Clean。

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
Manifest。`HotUpdate.bytes` 按依赖优先的拓扑顺序列出成员。

受管输出发布替换完整的 active inventory。已有 Owner 目录可以包含成对的、不在当前
Owner Manifest 中的陈旧 `*.dll.bytes` 与 `.meta`；事务会把整个旧目录放入备份，
提交时删除陈旧文件，回滚时恢复完全相同的字节。其他未声明文件仍然失败关闭。

生成的 `.meta` 使用 `\n` 行尾与固定字段布局，使记录的 size 与 SHA-256 身份在
Windows 与 Unix 构建主机上完全一致。

CI 暂存只复制 Owner Marker 中声明的文件。源输出目录里的未声明文件不会进入
Code Package 或远程 Release Artifact。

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

- 每次构建只支持一个进程级 HybridCLR Generation Session。
- 同一次构建不允许出现多个 HybridCLR Family 构建节点。
- 多个部署身份使用 Assembly Output Groups。
- `ENABLE_CHEAT` 由 Global State Scope 在编译前归一化，热更 DLL 与 Player 使用同一份符号集合；Cheat 是否随包由 Build Profile 与 Output Group 的 Capability Gate 决定。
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
