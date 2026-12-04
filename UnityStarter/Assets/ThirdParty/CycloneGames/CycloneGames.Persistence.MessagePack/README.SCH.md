# CycloneGames.Persistence.MessagePack

[English](README.md) | 简体中文

`CycloneGames.Persistence.MessagePack` 为 [CycloneGames.Persistence](../CycloneGames.Persistence/README.SCH.md) 提供 `IPersistenceCodec<T>` 实现。`MessagePackPersistenceCodec<T>` 使用 `MessagePackPersistenceProfile` 序列化单个 DTO。Record framing、checksum、payload ceiling 与 storage 编排由 Persistence Core 负责。

推荐 wire id 是 `messagepack-nocompress`。该 profile 不启用压缩或 `MessagePackMessageProcessor`，并使用显式 formatter。

## 目录

- [概述](#概述)
- [Assembly 与依赖](#assembly-与依赖)
- [快速上手](#快速上手)
- [公共 API](#公共-api)
- [构造与 limit 校验](#构造与-limit-校验)
- [序列化与反序列化](#序列化与反序列化)
- [Wire 身份](#wire-身份)
- [安全策略](#安全策略)
- [AOT 与 IL2CPP](#aot-与-il2cpp)
- [测试](#测试)
- [问题排查](#问题排查)

## 概述

| 项目 | 值 |
| --- | --- |
| Namespace | `CycloneGames.Persistence.MessagePack` |
| Assembly | `CycloneGames.Persistence.MessagePack` |
| 推荐 wire id | `messagepack-nocompress` |
| 契约 | `IPersistenceCodec<T>` |
| Wire profile | 无压缩、无 `MessagePackMessageProcessor`、显式 DTO formatter |

Codec 不持有文件路径、全局 resolver 或应用状态。

## Assembly 与依赖

| Assembly | 引用 | `defineConstraints` | `autoReferenced` |
| --- | --- | --- | --- |
| `CycloneGames.Persistence.MessagePack` | `CycloneGames.Persistence.Core`、`MessagePack.dll` | `CYCLONEGAMES_HAS_MESSAGEPACK` | `false` |
| `CycloneGames.Persistence.Tests.MessagePack` | Core、provider、`MessagePack.dll`、`SerializerFoundation.dll`、`System.Runtime.CompilerServices.Unsafe.dll` | `UNITY_INCLUDE_TESTS`、`CYCLONEGAMES_HAS_MESSAGEPACK` | `false` |

两个 asmdef 都声明同一条 `versionDefines`：`com.messagepack-csharp.unity` 在 `[4.0.0,5.0.0)` 范围内时定义 `CYCLONEGAMES_HAS_MESSAGEPACK`。缺少该 package 时，provider 与测试不参与编译。不要从 PlayerSettings 手动添加该符号。

启用 provider 前，安装版本匹配的 `MessagePack` NuGet DLL、`SerializerFoundation` 与 source generator，再安装 `com.messagepack-csharp.unity`。MessagePack 4.0 的 annotations 包含在 `MessagePack.dll` 中。consumer asmdef 还需要显式引用 `CycloneGames.Persistence.MessagePack`。

```mermaid
flowchart LR
    App["应用 composition root"] --> Codec["MessagePack provider"]
    Codec --> Core["Persistence.Core"]
    Codec --> Dll["MessagePack.dll"]
    Gate["versionDefines capability symbol"] -.-> Codec
```

## 快速上手

以下代码位于 Runtime composition root。示例使用 `UnityPersistentStorage`，因此还需要 `CycloneGames.Persistence.SystemIO`。

### 第 1 步：定义二进制契约

```csharp
using MessagePack;

[MessagePackObject]
public sealed class PlayerPreferences
{
    [Key(0)] public float LookSensitivity { get; set; }
    [Key(1)] public bool InvertY { get; set; }
}
```

使用 `[MessagePackObject]` 和显式整数 `[Key]`。MessagePack 4.0 source generator 会把该类型的 formatter 注册到生成的 formatter factory。

### 第 2 步：创建 wire profile

```csharp
MessagePackPersistenceProfile wireProfile = MessagePackPersistenceProfile.CreateAot(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: 1024 * 1024);
```

`CreateAot` 从 `MessagePackFormatterFactory.DefaultAot` 起步，启用 hash-flooding 防护和严格 validation，并排除 `MessageProcessor`。Profile 要求两个 limit 为正数；创建 `MessagePackPersistenceCodec<T>` 时，`MaxBufferedMessageSize` 还必须不超过 `PersistenceLimits.HardMaximumPayloadBytes`。

### 第 3 步：创建并绑定 codec

```csharp
var codec = new MessagePackPersistenceCodec<PlayerPreferences>(
    wireProfile);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/input.cgp");

var profile = new PersistenceProfile<PlayerPreferences>(
    codec,
    new PersistenceLimits(256 * 1024));

var store = new PersistenceStore<PlayerPreferences>(storage, profile);
```

### 第 4 步：保存与加载

将以下代码放入接收 `CancellationToken ct` 的异步方法。

```csharp
var preferences = new PlayerPreferences
{
    LookSensitivity = 0.65f,
    InvertY = false
};

PersistenceOperationResult saved = await store.SaveAsync(in preferences, ct);
PersistenceLoadResult<PlayerPreferences> loaded = await store.LoadAsync(ct);

if (loaded.Status == PersistenceLoadStatus.Loaded)
{
    ApplyPreferences(loaded.Value); // Product-owned method.
}
```

## 公共 API

| 成员 | 说明 |
| --- | --- |
| `MessagePackPersistenceCodec(MessagePackPersistenceProfile profile)` | 校验 profile buffer limit 是否超过 `PersistenceLimits.HardMaximumPayloadBytes`。 |
| `CodecId` | 已验证的 `profile.WireId`，转换为 `PersistenceCodecId`。 |
| `Serialize(in T value, IBufferWriter<byte> destination, in PersistenceWriteContext context)` | 写入 `IBufferWriter<byte>`，并在序列化前后检查 cancellation。 |
| `Deserialize(ReadOnlyMemory<byte> payload, in PersistenceReadContext context)` | 读取一个顶层 value，并在反序列化前后检查 cancellation。 |

Codec 在生命周期内持有 profile。需要不同 wire contract 或资源预算时，为对应 record 创建独立 profile 和 codec。

## 构造与 limit 校验

| Option | 值 |
| --- | --- |
| `MessagePackPersistenceCodec<T>` profile 参数 | 不能为 null |
| `MessagePackPersistenceProfileSettings` limits | `MaxDepth` 与 `MaxBufferedMessageSize` 必须为正数 |
| `MaxBufferedMessageSize` 与 Persistence | 创建 codec 时不能超过 `PersistenceLimits.HardMaximumPayloadBytes` |

## 序列化与反序列化

| 路径 | 行为 |
| --- | --- |
| `Serialize` | 直接写入 Core store 的 `IBufferWriter<byte>`；codec 不创建中间 payload array。 |
| `Deserialize` | 用 `MessagePackReader` 读取借用的 `ReadOnlyMemory<byte>`，并检查 `BytesRemaining`。 |
| Trailing bytes | 抛 `InvalidDataException`，消息中给出未读取的字节数。 |
| 截断的 payload | MessagePack reader 抛异常，Store 归类为 `DeserializeFailed`。 |

一个 record 承载一个顶层 MessagePack value。拒绝 trailing bytes 可以发现重复编码和 framing 错误。

## Wire 身份

`messagepack-nocompress` 表示无压缩、使用显式 key 的 MessagePack。`MessagePackPersistenceProfile` 从 source-generated `DefaultAot` chain 起步，常规接入路径不包含 contractless 或 typeless formatter。Codec 把 `profile.WireId` 写入 record。编码契约变化时应更换 wire id。

`MessagePackPersistenceProfile` 属于该 provider 包。Persistence.MessagePack 不依赖 DataTable 或 Networking。

热更新 composition root 可以直接构造 settings：

```csharp
var settings = new MessagePackPersistenceProfileSettings(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: PersistenceLimits.HardMaximumPayloadBytes,
    validateRequiredMembers: false,
    validateNullableAnnotations: false,
    throwOnLegacyFormatter: false);

MessagePackPersistenceProfile compatibilityProfile =
    MessagePackPersistenceProfile.CreateAot(settings);
```

`MessagePackPersistenceProfile.CreateValidated(wireId, options)` 接收外部完整 options，但仍拒绝 `MessageProcessor`、未启用 hash-flooding 防护的 resolver 和非正数 limits。

HybridCLR 场景下，应把 `CycloneGames.Persistence.MessagePack` 保留在 AOT Player；热更新 assembly 负责 DTO、formatter factory、profile settings 与 storage composition，AOT provider 继续作为稳定的 codec 实现。

provider assembly 带有 `[assembly: Preserve]`，且只有在 `CYCLONEGAMES_HAS_MESSAGEPACK` 成立时参与编译。该 attribute 只控制 managed-code stripping，不注册 formatter，也不执行 runtime discovery。加载或执行热更新 assembly 前，先读取构建输出的 `AOT.bytes` manifest，再用目标配置要求的 mode 通过 `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly` 加载其中列出的每个 metadata DLL。Provider asmdef 不得加入 hot-update assembly 列表。若需要更大范围地保留外部 assembly，应使用 `Assets` 下的项目级 `link.xml`；Unity 2022.3 不会读取 package 内部的 `link.xml`。

## 安全策略

`MessagePackPersistenceProfile` 始终要求启用 hash-flooding 防护的 resolver，并排除 `MessageProcessor`。Required-member validation、nullable-annotation validation 与 legacy formatter rejection 默认开启，可通过 settings 调整。`MessagePackPersistenceCodec<T>` 另行检查 Persistence hard payload ceiling。

两个 codec API 都在调用线程同步执行。实际分配量取决于 DTO 与 formatter，应以发布配置测量。

## AOT 与 IL2CPP

IL2CPP 下每个持久化 DTO 都需要 generated 或显式注册的 formatter。Profile 从 `DefaultAot` 起步，additional factory 只用于显式 custom 或 Unity formatter。用发布时的 DTO 集合和 stripping 配置做 Player build 验证。MessagePack NuGet package、`SerializerFoundation`、source generator 与 Unity packages 保持同一 release。

## 测试

`CycloneGames.Persistence.Tests.MessagePack` 是由 `UNITY_INCLUDE_TESTS` 与 `CYCLONEGAMES_HAS_MESSAGEPACK` 门控的 EditMode assembly。`MessagePackPersistenceCodecTests.cs` 覆盖 class/struct round trip、profile 派生的 codec identity、trailing 与截断 payload、null profile、hard-limit 拒绝，以及与 profile wire shape 逐字节一致的输出。

## 问题排查

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| Provider assembly 不编译 | 缺少 `com.messagepack-csharp.unity`，或 release 不在 `[4.0.0,5.0.0)` | 安装匹配的 Unity package，让 `versionDefines` 解析出符号。 |
| 首次序列化或反序列化抛异常 | Resolver 没有 `T` 的 formatter | 添加 `[MessagePackObject]` 与 `[Key]`，确认 MessagePack 4.0 source generator 已运行。 |
| 构造函数抛 `ArgumentException` | Profile buffer limit 超过 persistence hard limit | 用不超过 `PersistenceLimits.HardMaximumPayloadBytes` 的 `maxBufferedMessageSize` 重新创建 profile。 |
| `InvalidDataException` 提示 trailing bytes | Payload 在第一个值之后还有数据 | 检查是否重复编码或写入方追加了数据。 |
| 反序列化后字段值不对 | Key 编号与 DTO 不一致 | 让 DTO 的 key 属性与序列化数据一致。 |
| IL2CPP Player 找不到 formatter | DTO formatter 未生成、未注册或未被保留 | 添加 MessagePack contract 属性，运行 source generator，并在 Player build 中验证 formatter 覆盖。 |
| Load 返回 `RecordFormatMismatch` | Record 由不同 codec id 写入 | 绑定写入该 record 的 codec，或用当前 profile 重新写入。 |
