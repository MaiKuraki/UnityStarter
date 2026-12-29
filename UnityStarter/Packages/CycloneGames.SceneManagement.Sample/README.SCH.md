# CycloneGames.SceneManagement.Sample

[English](README.md) | 简体中文

CycloneGames.SceneManagement 的示例包：常驻场景加两个 StreamingScene 经 `SceneFlow` 切换，租约 provider 在运行时创建
场景，因此示例不需要 Build Settings 条目。

示例程序集由 `defineConstraints: ["UNITY_EDITOR"]` 与 `autoReferenced: false` 门控；`SamplePlayerBuildGuard` 会让任何
携带示例内容的 Player 构建失败。

## 安装与依赖

安装 `com.cyclone-games.scene-management.sample`，同时安装 `com.cyclone-games.scene-management`、UniTask、
CycloneGames.Logging 与 CycloneGames.Logging.Unity。依赖版本以 package.json 为准。

## 使用

1. 打开 `Samples/SceneFlowDemo/Scenes/SceneFlowDemo.unity`。
2. 进入 Play 模式。
3. 读取示例日志。

示例按顺序运行以下情景：

- 确保常驻场景，然后切换到 title 流式场景；
- 切换到 gameplay 流式场景，它在 initialize 期间加载一个 SubScene；
- 切回 title；gameplay 生命周期在流程卸载该流式场景之前先卸载它的 SubScene；
- 在提交点之前取消一次切换；
- 切换到未注册的 sceneID，以 `LifecycleNotRegistered` 失败并恢复遮罩。

## 内容

- `Samples/SceneFlowDemo/Scenes/SceneFlowDemo.unity`：带 runner 的示例场景。
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoRunner.cs`：组合根与情景序列。
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoSceneLeaseProvider.cs`：运行时创建场景的 `ISceneLeaseProvider`。
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoSceneLifecycle.cs`：流式场景生命周期，含一个 SubScene。
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoTransitionPresenter.cs`：充当加载遮罩的呈现端口。
- `Samples/Diagnostics/SceneManagementSamplesLog.cs`：示例日志通道。
- `Editor/SamplePlayerBuildGuard.cs`：让包含示例场景或示例脚本的 Player 构建失败。

示例不是生产接线的模板：项目应绑定自己的资源提供方、加载 UI 与内存回收策略。
