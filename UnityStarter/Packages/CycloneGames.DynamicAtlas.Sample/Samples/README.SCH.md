# CycloneGames.DynamicAtlas 示例

[English](README.md) | 简体中文

将 `DynamicAtlasLeaseSample` 添加到带 `SpriteRenderer` 的 GameObject。组件创建一个有界运行时图集，在 enable 时获取 sprite lease，在 disable 时释放，并在 destroy 时销毁服务。

## 设置步骤

1. 指定 **Target Renderer** 与矩形的 **Source Sprite**。
2. 若 Sprite 来自 `SpriteAtlas`，关闭该图集的 rotation 与 Tight Packing，或在 `CycloneGames.AtlasPipeline` 规则上启用 Runtime Extraction 预设。
3. 保留默认键 `samples/dynamic-atlas/icon`，或替换为带命名空间的 content identity。
4. 进入 Play Mode。禁用再启用组件以验证释放与重新获取。
5. 打开 `Tools > CycloneGames > Dynamic Atlas > Dynamic Atlas Debugger` 查看页、lease、拷贝路径与估算纹理字节数。

`Awake` 创建 `DynamicAtlasService`：512 像素单页、64 个条目、2 MiB 纹理预算、`RemoveWhenUnused` 与 `AllowSynchronousReadback`。`OnEnable` 获取 `DynamicAtlasSpriteLease`；`OnDisable` 释放；`OnDestroy` 销毁服务。带 rotation 或 tight packing 的 Sprite 会被拒绝。

拷贝路径、保留策略、诊断与容量规划见[动态图集指南](../../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.SCH.md)。
