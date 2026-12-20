# CycloneGames.DynamicAtlas Samples

English | [简体中文](README.SCH.md)

The sample is in `CycloneGames.DynamicAtlas.Samples` (`autoReferenced: false`). A host assembly must reference it explicitly.

## Features

The sample creates one bounded runtime atlas, acquires a sprite lease, displays it through a
`SpriteRenderer`, and releases the lease when the component is disabled.

## Installation

Install `CycloneGames.DynamicAtlas.Sample` (`com.cyclone-games.dynamic-atlas.sample`); it depends on
`CycloneGames.DynamicAtlas`. The sample assembly is `CycloneGames.DynamicAtlas.Samples` with
`autoReferenced: false`; add an explicit assembly reference from the consuming project.

## Quick Start

1. Create or select a GameObject with a `SpriteRenderer`.
2. Add `DynamicAtlasLeaseSample`.
3. Assign **Target Renderer** and a rectangular **Source Sprite**.
4. If the source belongs to a `SpriteAtlas`, disable rotation and Tight Packing on that atlas, or enable the Runtime Extraction preset on the `CycloneGames.AtlasPipeline` rule.
5. Keep the default key `samples/dynamic-atlas/icon`, or replace it with a namespaced content identity.
6. Enter Play Mode; disable and re-enable the component to exercise release and reacquisition.
7. Open `Tools > CycloneGames > Dynamic Atlas > Dynamic Atlas Debugger` to inspect pages, leases, copy path, and estimated texture bytes.

`Awake` creates a `DynamicAtlasService` with a 512-pixel page, 64 entries, a 2 MiB texture budget, `RemoveWhenUnused`, and `AllowSynchronousReadback`. `OnEnable` acquires a `DynamicAtlasSpriteLease`; `OnDisable` releases it; `OnDestroy` disposes the service.

## Core Concepts

`DynamicAtlasLeaseSample` owns the service and its lease. The source sprite must support rectangular
region extraction. A sprite packed with rotation or tight packing is rejected.

## Workflow

Use the numbered steps above as the complete sample workflow. Disable and re-enable the component
to test lease release and reacquisition.

See the [Dynamic Atlas Guide](../../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.md) for copy paths, retention, diagnostics, and capacity planning.

## Validation

Run `CycloneGames.DynamicAtlas.Tests.PlayMode` for the runtime path and use the Dynamic Atlas
Debugger to confirm page, lease, and copy-mode state.
