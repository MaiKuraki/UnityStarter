# 概览

[English](Overview.md) | 简体中文 | [SceneManagement](../README.SCH.md)

CycloneGames.SceneManagement 是面向 Unity 的 provider 中立场景流底座。它负责场景切换顺序、常驻场景保证、显式场景租约、
Active Scene 策略与内存回收端口；资源提供方、切换 UI 与场景策略由宿主项目通过端口注入。

## 依赖预算

- `package.json` 声明 `com.cysharp.unitask` 与 `com.cyclone-games.logging`。
- 运行时程序集只引用 `UniTask` 与 Unity 核心模块（含 `UnityEngine.SceneManagement`）。
- Editor 程序集引用 `CycloneGames.Logging.Core`，经 `SceneManagementEditorLog` 门面写出日志；包内源码不直接调用
  `UnityEngine.Debug`。
- 资源管理、UI 框架、网络、渲染管线、输入、文本渲染与项目类型都不被本包引用。

## 程序集

- `CycloneGames.SceneManagement.Runtime`（全部平台，`autoReferenced: false`）：端口、流程、诊断与 Unity API 适配 shim。
- `CycloneGames.SceneManagement.Editor`（Editor，`autoReferenced: true`）：Editor 场景设置校验。
- `CycloneGames.SceneManagement.Integrations.AssetManagement`、`.Integrations.Logging`、`.Integrations.VContainer`
  （`autoReferenced: false`）：可选集成，各自由 `CYCLONEGAMES_HAS_<X>` 的 `defineConstraints` 与 `versionDefines` 门控。
- `CycloneGames.SceneManagement.Tests.Editor`、`CycloneGames.SceneManagement.Editor.Tests.Editor`、
  `CycloneGames.SceneManagement.Tests.PlayMode`（`autoReferenced: false`）：包侧测试。
- `CycloneGames.SceneManagement.Tests.Performance`（`autoReferenced: false`）：可选性能测试，由
  `CYCLONEGAMES_HAS_PERFORMANCE_TESTING` 门控。

所有 asmdef 显式声明全部字段；可选程序集在依赖缺失时不编译。

## 边界

- 端口非泛型，热更程序集实现它们时不会触发 AOT 泛型实例化。
- 状态变更限定在创建线程并显式守卫。
- 本包不携带任何光照资产，也不改写 `RenderSettings`。
- 场景释放走 provider 的卸载路径；wrapper 的 `Dispose` 不能代替它。
- 示例不属于本包，随独立的 Sample 包分发。

## 安装

在项目清单中加入本包，并让消费程序集引用 `CycloneGames.SceneManagement.Runtime`：

```json
{
  "dependencies": {
    "com.cyclone-games.scene-management": "file:../path/to/CycloneGames.SceneManagement"
  }
}
```

## 验证

包侧测试在 Editor 中运行：

- `CycloneGames.SceneManagement.Tests.Editor`
- `CycloneGames.SceneManagement.Editor.Tests.Editor`
- `CycloneGames.SceneManagement.Tests.PlayMode`

`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` 依据 `SceneFlowEditorValidationProfile` 资产中的
角色声明校验当前打开的场景设置，并对每一条被违反的不变量失败闭合。

## 文档

- [架构](Architecture.SCH.md)
- [生命周期与提交点](LifecycleAndCommit.SCH.md)
- [常驻场景与 Active Scene](PersistentSceneAndActiveScene.SCH.md)
- [端口](Ports.SCH.md)
- [集成](Integrations.SCH.md)
- [迁移](Migration.SCH.md)
