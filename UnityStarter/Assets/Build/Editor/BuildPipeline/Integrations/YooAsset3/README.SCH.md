# YooAsset 3 集成

[English](README.md)

YooAsset 3 Provider 为 `com.tuyoogame.yooasset` `[3.0.6,4.0.0)` 实现 `asset-content` Step。

Editor Integration Assembly 由 `BUILD_PIPELINE_HAS_YOOASSET_3` 门控。Package 缺失时，Assembly 与 Provider 会被排除，不影响核心 Build Assembly 编译。

## 配置步骤

1. 安装并锁定受支持的 `com.tuyoogame.yooasset` 版本。
2. 创建并保存有效的 Bundle Collector Settings。
3. 将 BuildData 使用的 Package 加入 Collector Catalog。
4. 创建 `CycloneGames/Build/Content/YooAsset`。
5. 将配置分配给已启用的 `asset-content` Invocation。
6. 保存 YooAsset Settings 与 BuildData Profile。

## 配置字段

| 字段 | 约定 |
| --- | --- |
| `Build Output Root` | 项目相对 YooAsset Build Root |
| `Bundled File Root` | 可选的项目相对 Built-in File Root |
| `Packages` | 最多 128 个 Package Profile |
| `Cryptography` | 可选的强类型 Package Cryptography 配置 |

Package Profile：

| 字段 | 值 |
| --- | --- |
| `Package Name` | 唯一 Package 身份 |
| `Build Pipeline` | `Scriptable`、`RawFile`、`ArchiveFile` |
| `Compression` | Provider 支持的 Scriptable Compression |
| `File Name Style` | Provider 支持的 Bundle 命名方式 |
| `Bundled Copy` | `None` 或受支持的 `OnlyCopy...` 模式 |
| `Bundled Copy Tags` | 所选 Copy 模式使用的 Tag |
| `Use Asset Dependency Database` | 启用 Provider 依赖分析 |
| `Enable Share Pack Rule` | 启用 Provider 共享规则 |
| `Verify Building Result` | 启用 Provider 结果验证 |
| `Version Collision Policy` | `FailIfVersionExists` 或 `ReplaceExactVersion` |

Package 与 Version Token 必须为 1-128 个可移植 ASCII 字符，首尾为字母或数字，并拒绝 Windows 保留名称。

## 构建流程

```mermaid
flowchart LR
    A["验证 Collector Catalog"] --> B["生成 Build Plan"]
    B --> C["清理失效的 Bundled Package"]
    C --> D["YooAsset Build"]
    D --> E["验证 Package 输出"]
    E --> F["Stage Publication"]
    F --> G["统一终态发布决策"]
```

输出布局：

```text
<BuildOutputRoot>/<BuildTarget>/<Package>/<PackageVersion>/
```

创建 Publication Journal 前，事务会比较当前配置的 Bundled Package 集合与 `Bundled File Root` 下的直接包子目录。当前 Build Plan 未声明的目录，只有在 `.yoo-pub.json` 能证明其归构建管线所有时，才会连同同级 `.meta` 一起删除。没有有效 Ownership Evidence 的非空目录会使构建失败，并保持原样。

该清理只修改 `Assets/StreamingAssets` 下的内置副本，不会删除 `Build Output Root` 下的历史版本。

启用 `OnlyCopy...` 的 Profile 可以打开临时 Player Session。Session 会把 Bundled Files 暂存到 `Assets/StreamingAssets`，并在 Player 构建失败时恢复原状态。

## Clean 与 Incremental

两种模式都保留 YooAsset 原生 Build Cache。Adapter 始终传入 `ClearBuildCacheFiles = false`，因为该选项会删除 Package Root 及全部历史版本。

`Clean` 创建新的 Package Version。`Incremental` 复用兼容且由管线所有的既有 Publication；资格由 Provider Compatibility Fingerprint 决定，不保证 Provider 原生 Delta。

两种模式都会移除当前配置已不再声明的、归构建管线所有的 Bundled Package，使 Player StreamingAssets 目录与有效 Package Plan 保持一致，同时保留 Package-Version 历史。

## Cryptography

Cryptography 按 Package 通过 `YooAssetCryptographyConfiguration` 选择。Build 模块不提供加密算法、Key 或 Runtime 解密实现。

Runtime 必须提供 `RuntimeDecryptContractId` 对应的解密实现。不要把 Secret 写入 Build 配置资产。

## CI

1. 恢复锁定的 YooAsset Package 与 Bundle Collector Settings。
2. Incremental 构建恢复所需的既有 Package Publication。
3. 调用规范 Batch Mode Entry Point。
4. 归档当前完整的 Package-Version 与 Bundled-Package 目录。
5. 归档 Terminal Result Manifest 与 Provider Ownership Evidence。

## 恢复

YooAsset Staging 与 Publication 使用 `.buildpipeline/transactions` 下的 Durable Journal。中断后：

1. 打开 **Build > Pipeline > Workspace Health**。
2. 保持兼容 YooAsset Package 已安装。
3. 在开始下一次构建前恢复 Pending Transaction。

不要手工删除 Journal、Backup、Staged Package Directory 或 `.yoo-pub.json`。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 安装受支持的 YooAsset Package 并重新编译 |
| Catalog 缺少 Package | 将精确 Package Name 加入 Bundle Collector Settings |
| Version Collision | 使用新 Version，或启用受保护的精确版本替换 |
| Incremental 被拒绝 | 恢复匹配 Publication 或执行 Clean |
| Bundled Files 缺失 | 检查 Package Profile 与 Bundled Copy Mode |
| Cryptography 不可用 | 恢复 Provider Adapter 与匹配的 Runtime Decryptor |
| Recovery 被阻止 | 恢复创建 Journal 时使用的 Package Version |

## 源码

- `YooAssetBuildConfiguration.cs`
- `YooAsset3BuildAdapter.cs`
- `YooAsset3BuildPlan.cs`
- `YooAsset3PublicationTransaction.cs`
- `Publication/`
- `Tests/`
