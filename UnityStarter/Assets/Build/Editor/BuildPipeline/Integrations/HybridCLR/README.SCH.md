# HybridCLR 集成

[English](README.md) | 简体中文

HybridCLR Provider 实现 `hot-update` Step。它编译配置的程序集，暂存 Runtime
DLL 与共享 AOT Metadata，并把暂存输出登记为暂存发布项。

当前项目 Package：`com.code-philosophy.hybridclr` `9.1.0`。

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR`，并分配给已启用的 `hot-update` 构建节点。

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

Capability Gate 只控制构建选择，不控制 Unity 对 asmdef 的编译。受控程序集还必须声明与构建条件一致的 `defineConstraints`。例如，只在 `ENABLE_CHEAT` 构建中使用的程序集应声明 `defineConstraints: ["ENABLE_CHEAT"]`。

## 构建期程序集同步

`Assembly Output Groups` 是每次构建的 HotUpdate Assembly 清单。Preflight 会按当前 `BuildRequest` 的 Capability Gate 选出 Active Group，并在本次 Editor Session 中同步 HybridCLR 的以下字段：

- `hotUpdateAssemblyDefinitions`：替换为 Active Group 引用的 asmdef
- `hotUpdateAssemblies`：清空
- `preserveHotUpdateAssemblies`：清空

这些字段只在当前 Editor Session 的内存中修改。正常成功或失败收尾会恢复原数组。整合不会调用 `HybridCLRSettings.Save()`，因此 `ProjectSettings/HybridCLRSettings.asset` 不会被改写；Editor 进程中断时，该资产也保持原文件，重启后直接重新加载。

HybridCLR 的 Player 后处理读取同一组 Settings。关闭某个 Group 后，该 Group 的 DLL 不会由 HybridCLR Patch 加入 `ScriptingAssemblies.json`。程序集是否被 Unity 编译进 Player，仍由 asmdef 的 `defineConstraints` 决定。Release Baseline 使用规范化后的 Settings 计算 Hash。

Desktop Player 构建完成后，管线会在发布前读取暂存产物中的 `ScriptingAssemblies.json`。Active Group 的程序集缺失，或 Inactive Group 的程序集仍出现在启动列表中时，构建失败并回滚 Player 发布。其他 Target 只在暂存产物包含该文件时执行同一检查。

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
    D --> E["暂存待发布的输出"]
    E --> F["统一终态决策"]
```

Clean 调用 HybridCLR Generation API，并暂存所有 Enabled Group。Output Folder
可供依赖的内容构建使用；发布完成前，所有权归 `HybridCLROutputTransaction`。

## Release Baseline

Clean Release 只有在以下条件全部满足时发布 HybridCLR Release Baseline：

- Request 是 Qualified Release
- Incrementality 为 Clean
- 恰好一个 Player 构建节点直接依赖该 Hot Update 构建节点
- 所有 Step、Publication 与 Terminal Evidence 成功

Local Release Preview 与 Local Update Preview 都不发布 Baseline。Local Update
Preview 可以消费已有 Qualified Release Baseline，且不能覆盖该 Baseline。

Baseline 目录：

```text
<BuildRoot>/.buildpipeline/baselines/hybridclr/
  <BuildTarget>/<ScriptingBackend>/<release-key>/
    baseline.json
    AOT/*.dll
```

`release-key` 绑定 Application ID、Application Version 和构建节点 ID。Manifest 还绑定 Target、Backend、Unity Version、HybridCLR Identity、Settings Hash、Player Settings、Assembly Inventory、Source Provenance、Size 与 SHA-256。

## Incremental

Incremental 使用经过验证的管线 Release Baseline 编译 Hot Update DLL，不会把当前全局 Stripped-AOT Directory 当作替代输入。

Baseline 缺失、被修改、不完整、跨 Target 或不兼容时，Preflight 会失败。

Incremental 可用于没有 Player 构建节点的 Qualified Release，也可用于
Local Update Preview。Local Update Preview 使用同一个 Build Root 查找 Baseline，
源码 Workspace 为 Dirty 时仍执行完整的 Baseline 身份与兼容性校验。

## Provider 限制

- 每次 Run 只支持一个进程级 HybridCLR Generation Session。
- 同一 Run 不允许出现多个 HybridCLR Family 构建节点。
- 多个部署身份使用 Assembly Output Groups；不要为此拆分多个 HybridCLR 构建节点。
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
| Output Ownership 不匹配 | 使用新的输出根，或恢复 `HybridCLROutputTransaction` |
| Release Baseline 未发布 | 验证 Clean Release 和一个直接 Player Consumer |
| Incremental Baseline 被拒绝 | 恢复匹配的完整 Baseline |
| 多个 HybridCLR 构建节点 | 合并为一个构建节点并使用 Output Groups |
| Cheat Player 被拒绝 | 禁用单次构建 Cheat，或更换支持构建节点级 Define 的 Provider |
