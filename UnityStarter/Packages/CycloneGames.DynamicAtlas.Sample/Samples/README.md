# CycloneGames.DynamicAtlas Samples

English | [简体中文](README.SCH.md)

Add `DynamicAtlasLeaseSample` to a GameObject with a `SpriteRenderer`. The component creates one bounded runtime atlas, acquires a sprite lease on enable, releases it on disable, and disposes the service on destroy.

## Setup

1. Assign **Target Renderer** and a rectangular **Source Sprite**.
2. For a sprite from a `SpriteAtlas`, disable rotation and Tight Packing on that atlas, or enable the Runtime Extraction preset on the `CycloneGames.AtlasPipeline` rule.
3. Keep the default key `samples/dynamic-atlas/icon`, or replace it with a namespaced content identity.
4. Enter Play Mode. Disable and re-enable the component to test release and reacquisition.
5. Open `Tools > CycloneGames > Dynamic Atlas > Dynamic Atlas Debugger` to inspect pages, leases, copy path, and estimated texture bytes.

`Awake` creates `DynamicAtlasService` with a 512-pixel page, 64 entries, a 2 MiB texture budget, `RemoveWhenUnused`, and `AllowSynchronousReadback`. `OnEnable` acquires a `DynamicAtlasSpriteLease`; `OnDisable` releases it; `OnDestroy` disposes the service. Sprites packed with rotation or tight packing are rejected.

See the [Dynamic Atlas Guide](../../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.md) for copy paths, retention, diagnostics, and capacity planning.
