# 常驻场景与 Active Scene

[English](PersistentSceneAndActiveScene.md) | 简体中文 | [SceneManagement](../README.SCH.md)

## 模式

- `RuntimeEmpty`：运行时 `SceneManager.CreateScene`；零资产、零地址、零 bundle。默认模式。
- `ProjectScene`：经 `ISceneLeaseProvider` 按声明的常驻场景 ID 加载。
- `AdoptActive`：provider 创建时当前激活的场景；启动期借用。

`SceneFlowOptions` 校验模式与 ID 的组合：只有 `ProjectScene` 可以声明常驻场景 ID，且必须声明。

## 保证

- 会话任何时刻至少有一个常驻场景已加载。
- StreamingScene 永不卸载常驻场景。
- 无常驻场景时流程拒绝卸载 StreamingScene，返回 `PersistentSceneMissing`。
- 替换时先建立新的常驻场景再卸载旧的。
- `HasPersistentScene` 每次读取都对照引擎重新校验所持场景。

```mermaid
stateDiagram-v2
    [*] --> None
    None --> Held: EnsureAsync
    Held --> Held: ReplaceAsync
    Held --> None: ReleaseAsync
```

`AdoptActive` 只是启动期借用：替换总是落到稳定模式。

## Active Scene 策略

- 卸载 StreamingScene 前重新应用常驻场景。
- 加载目标后应用目标场景。
- 回落期间重新应用常驻场景。

本包不携带任何光照资产，也不改写 `RenderSettings`；持久可渲染对象与 StreamingScene 光照的隔离由项目负责
（layer、光照 culling mask、不依赖环境光的材质、相机 culling）。

## 光照中立

常驻场景在每次切换中都会短暂成为 Active Scene，因此它不拥有任何光照：无灯光、无光照探针组、无反射探针、
无受光渲染器、无天空盒材质、无烘焙数据。`SceneRootHost` 在该场景中托管持久服务根对象，并在常驻场景被替换时迁移它们。

`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` 针对当前打开的场景设置断言这些不变量。角色来自
`Assets > Create > CycloneGames > SceneManagement > Editor Validation Profile` 创建的
`SceneFlowEditorValidationProfile` 资产。违反不变量会以错误上报并抛出 `SceneFlowEditorValidationException`。

## SubScene

一个 StreamingScene 可以拥有多个 SubScene。SubScene 使用与 StreamingScene 相同的租约与生命周期能力，由所属生命周期
加载与卸载，不改变 Active Scene，且必须先于所属场景卸载。
