# CycloneGames.Persistence.MessagePack

[English](README.md) | 简体中文

`CycloneGames.Persistence.MessagePack` 提供基于 source-generated MessagePack formatter 的 `IPersistenceCodec<T>`。Record framing、checksum 与 storage 编排仍由 `CycloneGames.Persistence.Core` 负责。

## 特性

- 持久化 DTO 使用显式 MessagePack key。
- 支持 source-generated AOT formatter。
- Resolver 启用 hash-flooding 防护。
- `messagepack-nocompress` profile 不使用 `MessageProcessor`，也不启用压缩。
- 可配置 depth、buffer size、required-member validation 与 nullable-annotation validation。
- 拒绝 trailing bytes 与截断 payload。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.persistence.messagepack` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | Persistence `1.0.0` |
| 外部 Provider | MessagePack Unity provider `com.messagepack-csharp.unity` `4.0.0`（单独安装） |
| Assembly | `CycloneGames.Persistence.MessagePack` |
| Capability symbol | `CYCLONEGAMES_HAS_MESSAGEPACK` |

`com.messagepack-csharp.unity` 不是包依赖，需要在消费方项目中单独安装 `[4.0.0,5.0.0)` 范围内的版本及匹配的 MessagePack NuGet 二进制；Unity 会通过 `versionDefines` 定义 `CYCLONEGAMES_HAS_MESSAGEPACK` 并编译 provider。未安装时包可以正常解析，但 runtime 与 test 程序集不参与编译。Consumer asmdef 需要引用 `CycloneGames.Persistence.MessagePack`。

## 快速开始

Runtime 上下文：

```csharp
using MessagePack;

[MessagePackObject]
public sealed class PlayerPreferences
{
    [Key(0)] public float LookSensitivity { get; set; }
    [Key(1)] public bool InvertY { get; set; }
}

var wireProfile = MessagePackPersistenceProfile.CreateAot(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: 1024 * 1024);

var codec = new MessagePackPersistenceCodec<PlayerPreferences>(wireProfile);
```

使用显式整数 `[Key]`。生成后的 MessagePack contract 发生变化时重新构建项目。

## 核心概念

`MessagePackPersistenceProfile` 持有已校验的 `MessagePackSerializerOptions` 与 wire id。`MessagePackPersistenceCodec<T>` 检查 buffer limit 是否不超过 Persistence hard payload limit，并把 profile wire id 暴露为 `CodecId`。

`CreateAot` 从 `MessagePackFormatterFactory.DefaultAot` 起步。只有产品提供 custom 或 Unity formatter 时，才传入额外 formatter factory。

## 第一个工作流

把 codec 绑定到 persistence store，并完成一次 record round trip：

```csharp
IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/input.cgp");

var store = new PersistenceStore<PlayerPreferences>(
    storage,
    new PersistenceProfile<PlayerPreferences>(
        codec,
        new PersistenceLimits(256 * 1024)));

var value = new PlayerPreferences
{
    LookSensitivity = 0.65f,
    InvertY = false
};

PersistenceOperationResult saved = await store.SaveAsync(in value, cancellationToken);
PersistenceLoadResult<PlayerPreferences> loaded =
    await store.LoadAsync(cancellationToken);
```

该示例还需要 `CycloneGames.Persistence.SystemIO`。

## 限制与 AOT

- Profile depth 与 buffer limit 必须为正数。
- 创建 codec 时，profile buffer limit 不能超过 `PersistenceLimits.HardMaximumPayloadBytes`。
- IL2CPP 中每个持久化 DTO 都需要 generated 或显式注册的 formatter。
- 编码后的 DTO 契约变化时更换 wire id。
- MessagePack DLL、`SerializerFoundation`、source generator 与 Unity package 保持同一 release。

## 验证

`CycloneGames.Persistence.Tests.MessagePack` 是 EditMode assembly。

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.MessagePack' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-messagepack-editmode'
```

## 深层参考

- [完整中文 Codec 参考](Documentation~/CodecReference.SCH.md)
- [Codec reference](Documentation~/CodecReference.md)
