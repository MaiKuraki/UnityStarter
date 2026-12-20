# CycloneGames.Persistence.VYaml

[English](README.md) | 简体中文

`CycloneGames.Persistence.VYaml` 提供基于 generated VYaml formatter 的 UTF-8 YAML `IPersistenceCodec<T>`。Record framing、checksum、payload limit 与 storage 由 Persistence core 负责。

## 特性

- 为 `[YamlObject]` DTO 使用 generated formatter。
- 输出无 BOM 的规范 UTF-8，并只使用 LF 行尾。
- 固定格式 id 为 `vyaml-utf8-lf`。
- Resolver 顺序固定为 generated resolver、VYaml standard resolver、Unity resolver。
- 通过 core buffer writer 执行目标预算限制。
- 不使用全局 resolver registry，也不使用运行时 type-name contract。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.persistence.vyaml` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | Persistence `1.0.0` |
| 外部 Provider | VYaml Unity package `jp.hadashikick.vyaml` `1.4.0`（单独安装） |
| Assembly | `CycloneGames.Persistence.VYaml` |
| Capability symbol | `CYCLONEGAMES_HAS_VYAML` |

`jp.hadashikick.vyaml` 不是包依赖，需要在消费方项目中单独安装 `[1.4.0,2.0.0)` 范围内的版本及匹配的 NuGet assemblies 与 source generator；Unity 会通过 `versionDefines` 定义 `CYCLONEGAMES_HAS_VYAML` 并编译 provider 与 tests。未安装时包可以正常解析，但其程序集不参与编译。

## 快速开始

Runtime 上下文：

```csharp
using VYaml.Annotations;

namespace MyGame.Contracts
{
    [YamlObject]
    public sealed partial class AudioSettings
    {
        public float MasterVolume { get; set; } = 1f;
        public bool Muted { get; set; }
    }
}

var codec = new VYamlPersistenceCodec<AudioSettings>(
    GeneratedResolver.Instance);
```

DTO 必须声明为 `partial` 并标注 `[YamlObject]`。命名空间不能遮蔽 `VYaml`。

## 核心概念

构造函数先确认传入 resolver 包含 `T` 的 formatter。Codec 按以下顺序解析类型：

1. 调用方的 generated resolver；
2. `StandardResolver`；
3. `UnityResolver`。

Public codec 构造完成后没有可变配置。

## 第一个工作流

把 codec 绑定到 store 并保存当前 DTO：

```csharp
IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/audio.cgp");

var store = new PersistenceStore<AudioSettings>(
    storage,
    new PersistenceProfile<AudioSettings>(
        codec,
        new PersistenceLimits(256 * 1024)));

var settings = new AudioSettings
{
    MasterVolume = 0.8f,
    Muted = false
};

PersistenceOperationResult saved =
    await store.SaveAsync(in settings, cancellationToken);
PersistenceLoadResult<AudioSettings> loaded =
    await store.LoadAsync(cancellationToken);
```

该示例还需要 `CycloneGames.Persistence.SystemIO`。

## DTO 与 AOT 规则

- 持久化类型标注 `[YamlObject]` 并声明为 `partial`。
- 字段改变后重新构建，以更新 generated resolver。
- 添加当前 VYaml 版本需要的 assembly-local `ModuleInitializerAttribute` shim。
- IL2CPP 中每个持久化 DTO 都需要 generated 或显式注册的 formatter。
- YAML 中缺失的字段取类型默认值。旧 record 必须继续可读时，保持字段名稳定。

## 验证

`CycloneGames.Persistence.Tests.VYaml` 是 EditMode assembly。

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.VYaml' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-vyaml-editmode'
```

## 深层参考

- [完整中文 Codec 参考](Documentation~/CodecReference.SCH.md)
- [Codec reference](Documentation~/CodecReference.md)
