# CycloneGames.DataTable

[English](README.md) | 简体中文

`CycloneGames.DataTable` 是面向 Unity 与纯 C# Host 的强类型不可变配置数据层。载荷获取、解码、产品校验和发布都由组合代码显式完成。

## 特性

- 结构不可变的 `DataTable<TKey, TRow>`，使用字典查询 key。
- `DataTableCatalog` 与 `DataTableCatalogBuilder` 提供按精确 contract 类型组织的 catalog。
- 对载荷、行数、名称和 location 执行有界限制。
- 支持 manifest 校验、可移植名称与 SHA-256 内容校验。
- `DataTableStore` 与固定 generation 的 `DataTableReader` 支持运行时替换配置。
- Luban、MessagePack、AssetManagement 与 Logging integration 分属独立 assembly。
- 生成表通过显式 descriptor 注册，不使用运行时反射发现。

本包不读取文件，不选择运行时 provider，不持有产品信任策略，也不保存可变游戏状态。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.data-table` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | `com.cyclone-games.logging` `1.0.0`、`com.cysharp.unitask` `2.5.11` |
| Core assembly | `CycloneGames.DataTable.Core` |
| Core 引擎依赖 | 无 |

在 consumer asmdef 中加入 `CycloneGames.DataTable.Core`。Editor 工具、decoder 与 asset loader 位于其他 assembly，使用时需要显式引用。

## 快速开始

Runtime 上下文：

```csharp
using CycloneGames.DataTable;

public sealed class ItemRow : IDataRow
{
    public ItemRow(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }
    public string Name { get; }
}

var items = new DataTable<ItemRow>(new[]
{
    new ItemRow(1001, "Health Potion"),
    new ItemRow(1002, "Mana Potion")
});

ItemRow item = items.Get(1001);
```

Array constructor 会复制来源、保留 row 顺序，并拒绝 null key 与重复 key。

## 核心概念

运行时组合包含三个独立选择：

| 选择 | 可用方式 |
| --- | --- |
| 获取字节 | 产品 Provider、`DataTableBytesCache`、AssetManagement loader |
| 解码 | 生成 table、Luban、MessagePack 或产品 decoder |
| 发布 | 直接使用 `DataTableCatalog`，或使用版本化 `DataTableStore` |

如果一份已校验 catalog 覆盖整个 scope，直接组合即可。需要在旧 reader 完成读取后再切换完整新 generation 时，使用 `DataTableStore`。

## 第一个工作流

构建有界 catalog，并作为一个 generation 发布：

```csharp
var limits = new DataTableLoadLimits(
    maxTableCount: 16,
    maxBytesPerTable: 8 * 1024 * 1024,
    maxTotalBytes: 64L * 1024 * 1024,
    maxRowsPerTable: 100_000,
    maxTableNameLength: 96,
    maxLocationLength: 256);

DataTableCatalog catalog = new DataTableCatalogBuilder(capacity: 1)
    .Add<IDataTable<ItemRow>>(items)
    .Build();

using var candidate = new DataTableCandidate(
    catalog,
    new DataTableRevision(1, "content-release-1"),
    backingResourceOwner: null);

DataTableStoreMetadata before = store.Metadata;
DataTablePublishResult published = store.TryPublish(candidate, before.Generation);
using DataTableReader reader = store.RegisterReader();
IDataTable<ItemRow> current = reader.Get<IDataTable<ItemRow>>();
```

`store` 由产品代码持有。发布成功后，candidate 的所有权转给 store；发布被拒绝时，candidate 仍归调用方。

## 生命周期与限制

- 先 Dispose reader，再 Dispose 所属 store。
- 已发布 row 及其引用对象必须保持不可变。
- `AsSpan()` 是同步借用视图，不得跨 await、reader refresh 或 Dispose 保留。
- 每个并发执行上下文使用独立 reader，只在安全的 generation 边界调用 refresh。
- 产品信任策略与防回滚状态不属于 Core。
- Unity object 与 AssetManagement loader 保持在 Unity 主线程。

## 验证

相关 EditMode assembly：

- `CycloneGames.DataTable.Tests.Editor`
- `CycloneGames.DataTable.Tests.Editor.Tools.Luban`
- `CycloneGames.DataTable.Tests.Editor.Integrations.Logging`
- 对应可选依赖生效时，运行相应 integration assembly
- `CycloneGames.DataTable.Tests.Performance`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.DataTable.Tests.Editor;CycloneGames.DataTable.Tests.Editor.Tools.Luban;CycloneGames.DataTable.Tests.Editor.Integrations.Logging' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/data-table-editmode'
```

## 深层参考

- [Runtime 与工具契约](Documentation~/RuntimeAndTooling.SCH.md)
- [Runtime and tooling contracts](Documentation~/RuntimeAndTooling.md)
- [Luban 构建手册](../../../../../DataTable/Luban/README.SCH.md)
- [Luban build handbook](../../../../../DataTable/Luban/README.md)
