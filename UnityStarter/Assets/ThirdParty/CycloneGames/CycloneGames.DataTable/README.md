# CycloneGames.DataTable

English | [简体中文](README.SCH.md)

`CycloneGames.DataTable` is a typed, immutable configuration-data layer for Unity and pure C# hosts. Payload acquisition, decoding, product validation, and publication remain explicit composition steps.

## Features

- Structurally immutable `DataTable<TKey, TRow>` values with dictionary-key lookup.
- Exact-contract catalogs through `DataTableCatalog` and `DataTableCatalogBuilder`.
- Bounded payload, row, name, and location limits.
- Manifest validation, portable names, and SHA-256 content checks.
- Generation replacement through `DataTableStore` and pinned `DataTableReader` instances.
- Optional Luban, MessagePack, AssetManagement, and Logging integrations in separate assemblies.
- No runtime reflection discovery for generated table registration.

The package does not read files, choose a runtime provider, own product trust policy, or store mutable game state.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.data-table` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependencies | `com.cyclone-games.logging` `1.0.0`, `com.cysharp.unitask` `2.5.11` |
| Core assembly | `CycloneGames.DataTable.Core` |
| Engine dependency | None in Core |

Add `CycloneGames.DataTable.Core` to the consumer asmdef. Editor tools, decoders, and asset loaders live in separate assemblies and must be referenced explicitly when used.

## Quick start

Runtime context:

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

The array constructor copies the source, preserves row order, and rejects duplicate or null keys.

## Core concepts

The runtime composition has three independent decisions:

| Decision | Options |
| --- | --- |
| Acquire bytes | Product provider, `DataTableBytesCache`, AssetManagement loader |
| Decode | Generated tables, Luban, MessagePack, or a product decoder |
| Publish | Direct `DataTableCatalog` or versioned `DataTableStore` |

Use direct catalog composition when one validated catalog lives for the entire scope. Use `DataTableStore` when a complete new generation must become visible while existing readers finish on their pinned generation.

## First workflow

Build a bounded catalog and publish it as one generation:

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

`store` is product-owned. A successful publish transfers candidate ownership to the store. A rejected publish leaves the candidate caller-owned.

## Lifetime and limits

- Dispose readers before the owning store.
- Keep published rows and referenced objects immutable.
- Treat `AsSpan()` as a synchronous borrowed view. Do not retain it across awaits, reader refresh, or disposal.
- Register one reader per concurrent execution context and refresh it only at a safe generation boundary.
- Product trust policy and anti-rollback state stay outside Core.
- Unity objects and AssetManagement loaders remain on the Unity main thread.

## Validation

Relevant EditMode assemblies:

- `CycloneGames.DataTable.Tests.Editor`
- `CycloneGames.DataTable.Tests.Editor.Tools.Luban`
- `CycloneGames.DataTable.Tests.Editor.Integrations.Logging`
- Integration assemblies only when their optional dependency is active
- `CycloneGames.DataTable.Tests.Performance`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.DataTable.Tests.Editor;CycloneGames.DataTable.Tests.Editor.Tools.Luban;CycloneGames.DataTable.Tests.Editor.Integrations.Logging' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/data-table-editmode'
```

## Deep references

- [Runtime and tooling contracts](Documentation~/RuntimeAndTooling.md)
- [Runtime and tooling contracts, Chinese](Documentation~/RuntimeAndTooling.SCH.md)
- [Luban build handbook](../../../../../DataTable/Luban/README.md)
- [Luban build handbook, Chinese](../../../../../DataTable/Luban/README.SCH.md)
