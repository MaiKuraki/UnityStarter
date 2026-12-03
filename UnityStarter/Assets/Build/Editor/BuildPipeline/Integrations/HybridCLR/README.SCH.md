# HybridCLR 集成

[English](README.md)

HybridCLR Provider 实现 `hot-update` Step。它编译配置的程序集，暂存 Runtime DLL 与共享 AOT Metadata，并通过管线事务屏障发布输出。

当前项目 Package：`com.code-philosophy.hybridclr` `9.1.0`。

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR`，并分配给已启用的 `hot-update` Invocation。

| 字段 | 约定 |
| --- | --- |
| `Assembly Output Groups` | 一个或多个部署组 |
| `Deployment Group ID` | 下游内容配置使用的稳定组身份 |
| `Assembly Definitions` | `Assets/` 下的项目 asmdef main asset |
| `DLL Output Directory` | `Assets/` 下的构建专用目录 |
| `AOT Metadata Directory` | `Assets/` 下的共享构建专用目录 |
| `Auto-Provision Toolchain` | 允许 Preflight 安装或修复 HybridCLR Toolchain |

所有 Group Output 与 AOT Directory 必须不同且互不重叠。已有非空目录必须包含有效的 `.buildpipeline-owner.json`。

Package asmdef 会被拒绝。Build 模块不硬编码 Cheat、LiveContent 等业务 Group Name。

## 产物

```text
<group-output>/
  <AssemblyName>.dll.bytes
  HotUpdate.bytes

<aot-output>/
  <AssemblyName>.dll.bytes
  AOT.bytes
```

`.bytes` 表示可下载的字节载荷。`HotUpdate.bytes` 与 `AOT.bytes` 是列出二进制程序集载荷的 JSON Manifest。

## Clean

```mermaid
flowchart LR
    A["验证 Groups"] --> B["Provision Toolchain"]
    B --> C["生成 HybridCLR Output"]
    C --> D["验证 Manifest 与 DLL"]
    D --> E["Stage Output Transaction"]
    E --> F["统一终态决策"]
```

Clean 调用 HybridCLR Generation API，并暂存所有 Enabled Group。Output Folder 可以暂时提供给依赖的内容构建使用，但在完整管线到达终态前仍由 Transaction 所有。

## Release Baseline

Clean Release 只有在以下条件全部满足时发布 HybridCLR Release Baseline：

- Request 是 Qualified Release
- Incrementality 为 Clean
- 恰好一个 Player Invocation 直接依赖该 Hot Update Invocation
- 所有 Step、Publication 与 Terminal Evidence 成功

Baseline 目录：

```text
<BuildRoot>/.buildpipeline/baselines/hybridclr/
  <BuildTarget>/<ScriptingBackend>/<release-key>/
    baseline.json
    AOT/*.dll
```

`release-key` 绑定 Application ID、Application Version 和 Invocation ID。Manifest 还绑定 Target、Backend、Unity Version、HybridCLR Identity、Settings Hash、Player Settings、Assembly Inventory、Source Provenance、Size 与 SHA-256。

## Incremental

Incremental 使用经过验证的管线 Release Baseline 编译 Hot Update DLL，不会把当前全局 Stripped-AOT Directory 当作替代输入。

Baseline 缺失、被修改、不完整、跨 Target 或不兼容时，Preflight 会失败。

## Provider 限制

- 每次 Run 只支持一个进程级 HybridCLR Generation Session。
- 同一 Run 不允许出现多个 HybridCLR Family Invocation。
- 使用 Assembly Output Groups，而不是拆分多个 HybridCLR Invocation。
- 当前 Provider API 不支持 HybridCLR 与单次构建 `ENABLE_CHEAT` 同时用于 Player。
- `Auto-Provision Toolchain` 需要 Git 和访问已配置仓库的网络权限。

## CI

1. 恢复精确 Unity Editor、HybridCLR Package、Settings、Platform SDK 与 Generated Native Data。
2. Provision Toolchain，或启用 `Auto-Provision Toolchain`。
3. 调用规范 Batch Mode Entry Point。
4. 归档 Hot Update Output、AOT Metadata、Terminal Result Evidence 和合格 Baseline。

## 恢复

中断后，**Build > Pipeline > Workspace Health** 会阻止正常构建，直到 Recovery 完成。不要手工删除 Journal、Ownership Marker、Output Folder 或 Baseline。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Toolchain 缺失 | Provision Toolchain 或启用 Auto-Provision |
| Output Ownership 不匹配 | 使用新的输出根，或恢复所属 Transaction |
| Release Baseline 未发布 | 验证 Clean Release 和一个直接 Player Consumer |
| Incremental Baseline 被拒绝 | 恢复匹配的完整 Baseline |
| Multiple HybridCLR Invocations | 合并为一个 Invocation 并使用 Output Groups |
| Cheat Player 被拒绝 | 禁用单次构建 Cheat，或更换支持 Invocation Define 的 Provider |
