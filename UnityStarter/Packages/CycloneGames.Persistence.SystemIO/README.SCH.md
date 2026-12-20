# CycloneGames.Persistence.SystemIO

[English](README.md) | 简体中文

`CycloneGames.Persistence.SystemIO` 使用 System.IO 提供一条 record 对应一个文件的 persistence storage，并提供 Unity persistent-data-path adapter。有界读取与原子替换委托给 `CycloneGames.IO`。

## 特性

- 纯 C# host 使用完全限定路径。
- `CreateSandboxed` 把可移植相对路径绑定到可信 root。
- `UnityPersistentStorage` 绑定 Unity `Application.persistentDataPath`。
- 支持有界读取、原子替换、幂等删除与取消。
- SystemIO assembly 与 Unity host assembly 分开，前者不引用引擎。
- 不选择 serializer，不管理存档槽位、加密或重试策略。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.persistence.systemio` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | Persistence `1.0.0`、IO `1.0.0` |
| SystemIO assembly | `CycloneGames.Persistence.SystemIO` |
| Unity assembly | `CycloneGames.Persistence.Unity` |

SystemIO assembly 设置 `noEngineReferences: true`。独立的 Unity assembly 负责解析 `Application.persistentDataPath`。

## 快速开始

Unity Runtime 上下文：

```csharp
using CycloneGames.Persistence;
using CycloneGames.Persistence.Unity;

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/audio.cgp");
```

在 Unity 主线程调用 `Create`。返回的 storage 保存解析后的路径，之后不再调用 Unity API。

纯 C# host：

```csharp
using System.IO;
using CycloneGames.Persistence.SystemIO;

var storage = new SystemFilePersistenceStorage(
    Path.GetFullPath("./Data/player.cgp"));
```

直接构造函数只接受完全限定路径。

## 核心概念

`SystemFilePersistenceStorage` 把一个规范化路径绑定到 `IPersistenceStorage`。读写委托给 `SystemFileStore`；文件不存在时返回 `PersistenceStorageReadResult.Missing()`；删除不存在的条目视为成功。

`CreateSandboxed` 拒绝 rooted path、`..`、空路径段与 Windows 保留设备名。该检查是词法检查，不能替代平台级 symlink 或 reparse point 防护。

## 第一个工作流

绑定可移植路径并完成一次原始字节 round trip：

```csharp
SystemFilePersistenceStorage storage =
    SystemFilePersistenceStorage.CreateSandboxed(
        trustedRootPath,
        "profiles/slot-001.cgp");

await storage.WriteAtomicallyAsync(recordBytes, cancellationToken);

PersistenceStorageReadResult result =
    await storage.ReadAsync(maxByteCount: 256 * 1024, cancellationToken);
```

首次写入前创建父目录。Provider 不创建目录，也不在启动时扫描临时文件。

## 生命周期与限制

- Storage 与父路径策略由调用方持有。
- 原子写入成功后，即使随后收到取消，提交仍然成立。
- 平台支持原子替换时，替换失败应保留之前的完整 record。
- 进程突然终止可能留下 `.cyclone-*.tmp`。
- WebGL 与不支持本地文件系统的 console player 必须注入平台存档 adapter。

## 验证

- `CycloneGames.Persistence.Tests.SystemIO`
- `CycloneGames.Persistence.Tests.Unity`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.SystemIO;CycloneGames.Persistence.Tests.Unity' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-systemio-editmode'
```

## 深层参考

- [完整中文 Storage 参考](Documentation~/StorageReference.SCH.md)
- [Storage reference](Documentation~/StorageReference.md)
