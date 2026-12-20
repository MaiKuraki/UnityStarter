# CycloneGames.Settings.Persistence

[English](README.md) | 简体中文

`CycloneGames.Settings.Persistence` 把 `SettingsState<T>` 连接到一个 `PersistenceStore<T>`。它读取 record、校验解码值、通过 revision 检查提交，并保存隔离的 settings snapshot。

## 特性

- 启动时把 record 加载到已校验 settings state。
- 异步读取期间由 revision 检查阻止旧数据覆盖。
- 提交前执行 schema 校验。
- 保存时使用隔离 snapshot。
- 每个 `PersistentSettings<T>` 实例同时只允许一个 load、save 或 delete。
- 明确返回 persistence、state commit、取消与 observer warning 结果。
- Owner-local operation 与 record-size counters。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.settings.persistence` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | Settings `1.0.0`、Persistence `1.0.0` |
| Assembly | `CycloneGames.Settings.Persistence` |

应用仍需选择 codec、storage provider 与 settings schema。

## 快速开始

Runtime 组合上下文。`ProductSettings` 与 `ProductSettingsSchema` 是产品代码实现的 Settings 契约：

```csharp
var schema = new ProductSettingsSchema();
var state = new SettingsState<ProductSettings>(schema);

IPersistenceCodec<ProductSettings> codec =
    new VYamlPersistenceCodec<ProductSettings>(GeneratedResolver.Instance);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/product.cgp");

var store = new PersistenceStore<ProductSettings>(
    storage,
    new PersistenceProfile<ProductSettings>(codec));

var settings = new PersistentSettings<ProductSettings>(state, store);
```

Integration 不持有 `state` 或 `store`。两者都由应用 composition root 保留。

## 核心概念

`PersistentSettings<T>` 在读取前记录 `SettingsState<T>.Revision`。只有 revision 未变化且 schema 校验成功时，加载值才会提交。内存中的较新 state 会胜出，旧 record 被丢弃。

Observer 失败发生在 commit 之后。它们作为 warning 返回，不回滚已经提交的 settings state。

## 第一个工作流

启动时 load，用户触发变更后 save：

```csharp
PersistentSettingsLoadResult loaded = await settings.LoadAsync(cancellationToken);

if (loaded.IsMissing)
{
    await settings.SaveAsync(cancellationToken);
}

SettingsUpdateResult update = state.Update(
    (ref ProductSettings candidate) => candidate.Language = selectedLanguage);

if (update.Succeeded)
{
    PersistenceOperationResult saved =
        await settings.SaveAsync(cancellationToken);
}
```

`DeleteStoredValueAsync` 只删除存储 record，不应重置运行时 state。

## 并发与取消

- 重叠 operation 会同步抛出 `InvalidOperationException`。
- Commit 前取消不会修改 state。
- 已经完成的 state commit 不会再归类为 cancelled。
- Continuation 可能在线程池运行。Unity observer 应把值送回主线程。

## 验证

`CycloneGames.Settings.Persistence.Tests.Core` 是 EditMode assembly。

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Settings.Persistence.Tests.Core' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/settings-persistence-editmode'
```

## 深层参考

- [完整中文 Integration 参考](Documentation~/IntegrationReference.SCH.md)
- [Integration reference](Documentation~/IntegrationReference.md)
