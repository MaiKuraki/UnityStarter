# CycloneGames.Factory.Sample

[English](README.md) | 简体中文

`CycloneGames.Factory` 的示例包。Package ID 为 `com.cyclone-games.factory.sample`，版本与核心包保持一致。

## 内容

- `Samples/CycloneGames.Factory.Samples.asmdef` - 基础示例 assembly（`autoReferenced: false`），覆盖 Diagnostics、PureCSharp、PureUnity 与 OOPBullet。
- `Samples/Diagnostics/FactorySamplesLog.cs` - category `CycloneGames.Factory.Samples` 的示例日志 channel facade。
- `Samples/PureCSharp/` - 使用 `ObjectPool`、`IFactory<T>` 与手动帧推进的控制台粒子模拟。
- `Samples/PureUnity/` - 由 MonoBehaviour 驱动的 `MonoObjectPool`、`MonoFastPool` 与 prefab factory 示例。
- `Samples/OOPBullet/` - 池化 Bullet 与 BulletSpawner MonoBehaviour 示例。
- `Samples/DODBullet/CycloneGames.Factory.Samples.DODBullet.asmdef` - 可选 DOD 示例 assembly（`autoReferenced: false`，由 `PRESENT_BURST`、`PRESENT_COLLECTIONS` 与 `PRESENT_MATHEMATICS` 门控）。
- `Samples/DODBullet/` - Simple、Jobs 与 NativePool bullet manager，以及 `SampleScene.unity`、`InstancedLit.shader` 与 `Mat_IndtancedLit.mat`。

## 依赖

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

基础示例 assembly 只需要核心 Factory 包与 Logging。`Samples/DODBullet` 仅在安装 `com.unity.burst`、`com.unity.collections` 与 `com.unity.mathematics` 时编译；示例包不声明可选集成依赖。

## 使用

基础示例显式引用 `CycloneGames.Factory.Samples`，安装 Burst、Collections 与 Mathematics 后可再引用 `CycloneGames.Factory.Samples.DODBullet`。`PureCSharp` 为控制台入口（`Program.Main`）；`PureUnity`、`OOPBullet` 与 `DODBullet` 提供 MonoBehaviour 示例组件，`Samples/DODBullet/SampleScene.unity` 包含 DOD bullet managers。核心 API 文档见 [Factory README](../CycloneGames.Factory/README.SCH.md)。
