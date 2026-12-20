# CycloneGames.Persistence

[English](README.md) | 简体中文

`CycloneGames.Persistence` 通过显式 codec 与 storage provider 提供有界单记录持久化。它负责 record framing、checksum 校验、payload limit、save/load/delete 编排、取消与结果分类。

## 特性

- 每个 `PersistenceStore<T>` 绑定一个 codec 与一个 storage location。
- 每条 record 保存稳定的 `PersistenceCodecId` 身份。
- 对 payload 和编码后的 record 执行有界限制。
- 使用 XXH64 校验 record，并保持确定性编码。
- 明确区分 `Loaded`、`Missing`、`Cancelled`、完整性失败、格式失败与 I/O 失败。
- `CycloneGames.Persistence.Resilience` 提供可选的恢复编排。
- 不选择全局 serializer，也不选择全局文件系统。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.persistence` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | `com.cyclone-games.hash` `1.0.0` |
| Core assembly | `CycloneGames.Persistence.Core` |
| Resilience assembly | `CycloneGames.Persistence.Resilience` |

在应用 composition root 中选择 VYaml 或 MessagePack 等 codec package，以及 SystemIO 等 storage package。

## 快速开始

下面的 Runtime 组合还使用 `CycloneGames.Persistence.VYaml` 与 `CycloneGames.Persistence.SystemIO`：

```csharp
using CycloneGames.Persistence;
using CycloneGames.Persistence.Unity;
using CycloneGames.Persistence.VYaml;
using VYaml.Annotations;

[YamlObject]
public sealed partial class PlayerSettings
{
    public int MasterVolume { get; set; } = 80;
}

var codec = new VYamlPersistenceCodec<PlayerSettings>(
    GeneratedResolver.Instance);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/player.cgp");

var store = new PersistenceStore<PlayerSettings>(
    storage,
    new PersistenceProfile<PlayerSettings>(
        codec,
        new PersistenceLimits(256 * 1024)));
```

`UnityPersistentStorage.Create` 必须在 Unity 主线程执行。构造后的 storage 可以继续用于异步 store 操作。

## 核心概念

| 契约 | 职责 |
| --- | --- |
| `IPersistenceCodec<T>` | 在 DTO 与 encoded payload 之间转换，并提供 `CodecId` |
| `IPersistenceStorage` | 有界读取、原子写入并删除一个 location |
| `PersistenceProfile<T>` | 绑定 codec 与配置的 limits |
| `PersistenceStore<T>` | 生成 record framing 并编排 save、load、delete |

Store 会在解码前拒绝 codec id 不同的 record。Checksum 有效只证明 record 未被损坏，不证明发布者身份或产品信任策略。

## 第一个工作流

保存并加载当前 DTO：

```csharp
var settings = new PlayerSettings { MasterVolume = 65 };

PersistenceOperationResult saved = await store.SaveAsync(in settings, cancellationToken);
if (!saved.IsSuccess)
{
    HandlePersistenceFailure(saved);
}

PersistenceLoadResult<PlayerSettings> loaded =
    await store.LoadAsync(cancellationToken);

if (loaded.Status == PersistenceLoadStatus.Loaded)
{
    ApplyPlayerSettings(loaded.Value);
}
```

保存时机与每种结果的恢复方式由产品代码决定。Store 不合并 DTO，也不维护全局存档槽位。

## 生命周期与限制

- 一个 store 实例同时只执行一个 store operation。
- 取消不会改写已经提交的 record。
- Storage provider 负责文件或平台语义，store 负责 record 有效性。
- 根据实测产品数据设置 `PersistenceLimits`，不要直接使用 hard maximum。
- 需要保持可读的序列化字段发生变化时，应明确处理 codec id 与数据迁移。

## 验证

- `CycloneGames.Persistence.Tests.Core`
- `CycloneGames.Persistence.Resilience.Tests`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.Core;CycloneGames.Persistence.Resilience.Tests' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-editmode'
```

## 深层参考

- [完整中文 Runtime 参考](Documentation~/RuntimeReference.SCH.md)
- [Record 格式](Documentation~/RecordFormat.SCH.md)
- [Runtime reference](Documentation~/RuntimeReference.md)
- [Record format](Documentation~/RecordFormat.md)
