# CycloneGames.Factory.Sample

[English](README.md) | 简体中文

`CycloneGames.Factory` 示例包。包 ID：`com.cyclone-games.factory.sample`。

## 内容

- `Samples/CycloneGames.Factory.Samples.asmdef` - 基础示例程序集（`autoReferenced: false`），覆盖 Diagnostics、PureCSharp、PureUnity 与 OOPBullet。
- `Samples/Diagnostics/FactorySamplesLog.cs` - 示例日志通道（category `CycloneGames.Factory.Samples`）。
- `Samples/PureCSharp/` - 使用 `ObjectPool`、`IFactory<T>` 与手动帧推进的控制台粒子模拟。
- `Samples/PureUnity/` - `MonoObjectPool`、`MonoFastPool` 与 prefab factory 示例。
- `Samples/OOPBullet/` - 池化 Bullet 与 BulletSpawner 示例。
- `Samples/DODBullet/CycloneGames.Factory.Samples.DODBullet.asmdef` - DOD 示例程序集（`autoReferenced: false`，由 `PRESENT_BURST`、`PRESENT_COLLECTIONS` 与 `PRESENT_MATHEMATICS` 门控）。
- `Samples/DODBullet/` - Simple、Jobs 与 NativePool bullet manager，以及 `SampleScene.unity`、`InstancedLit.shader` 与 `Mat_IndtancedLit.mat`。

## 依赖

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

`Samples/DODBullet` 仅在安装 `com.unity.burst`、`com.unity.collections` 与 `com.unity.mathematics` 时参与编译。

## 使用

基础示例显式引用 `CycloneGames.Factory.Samples`，DOD 示例显式引用 `CycloneGames.Factory.Samples.DODBullet`。`PureCSharp` 为控制台入口（`Program.Main`）；`PureUnity`、`OOPBullet` 与 `DODBullet` 提供 MonoBehaviour 组件，`Samples/DODBullet/SampleScene.unity` 包含 DOD bullet managers。VContainer 示例位于 [CycloneGames.Factory.Sample.VContainer](../CycloneGames.Factory.Sample.VContainer/README.SCH.md)。核心 API 见 [Factory README](../CycloneGames.Factory/README.SCH.md)。
