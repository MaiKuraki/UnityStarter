# 窗口创建与诊断

[English](EditorTools.md) | 简体中文 | [UIFramework](../README.SCH.md)

- Window Creator（`Tools > CycloneGames > UI Framework > Window Creator`）：根据 `Editor/Templates/UI/` 下的模板生成窗口脚本、Prefab、`Window Configuration` 资产和可选的 MVP 文件。写入前的预检会检查输出目录、`Layer` 绑定、`WindowId`、来源模式，以及目标脚本程序集能否解析到 `CycloneGames.UIFramework.Runtime`。标题文本替换通过 `UITextBackendRegistry` 完成（默认注册 TMP 的 `TMP_Text`，也可注册其他文本后端，见 [TextMeshPro 与自定义文本后端](TextMeshPro.SCH.md)）。资产写入先写临时文件再做不覆盖已有文件的移动提交（`AssetDatabase.MoveAsset`），跨域重载的待绑定任务记录在有界的 `UserSettings/` 日志文件中。
- 模板引用守卫：项目场景或 Prefab 不要直接引用 `Editor/Templates/UI/UIFramework_TEMPLATED.prefab` 和 `UIWindow_TEMPLATED.prefab`，请复制到 `Assets/` 下或由 Window Creator 解包。`UIPrefabTemplateReferenceGuard` 会在资源导入时、执行 `Tools > CycloneGames > UI Framework > Validate Prefab Template References` 时、Player 构建前，以及批处理 `-executeMethod CycloneGames.UIFramework.Editor.UIPrefabTemplateReferenceGuard.ValidateFromCommandLine` 时检查对模板 GUID 的引用。
- Inspector：`UIRoot` 的右键菜单 `Create UILayer` 会创建带 `Canvas`、`GraphicRaycaster` 和 `UILayer` 的子层。`UIWindowConfiguration`、`UILayer`、`UIRoot`、`UIAssetContextProvider` 和 `UI3DStageConfig` 的自定义 Inspector 支持校验信息汇总、Undo/Redo 以及基于 `SerializedObject` 的编辑。`UI3DStageConfigEditor` 支持多对象编辑和按纹理档位估算显存。
- 运行期与工程诊断：`UIService.GetPerformanceStats()` 返回会话数、各状态数量、场景绑定数、Binder 数、隔离 Canvas 数和层数等有界统计。`Tools > CycloneGames > UI Framework > Runtime Monitor` 展示所选 `UIManager` 的有界状态快照。`Tools > CycloneGames > UI Framework > Performance Auditor` 列出布局、射线检测器、材质、贴图、Mask 和 Canvas 边界方面的排查候选，只读取数据、不修改资产。

模板检查按块读取项目中的 Prefab、场景和资产。模板目录缺失、文件不可读、元数据超过 1 MiB 或单个资产超过 512 MiB 时，构建检查会失败。请先处理报错中指出的文件。

## 持久化与文件

运行期的窗口管理和 `Stage3D` 不写任何文件，也不使用 `PlayerPrefs`、`EditorPrefs` 或 `SessionState`。只有 Editor 下的 Window Creator 会在宿主 Unity 项目的 `UserSettings/` 目录写入本地状态（下表路径均相对 Unity 项目根目录）：

### `UserSettings/CycloneGames.UIFramework.WindowCreator.json`

`UIWindowCreatorWindow` 表单偏好：命名空间、输出目录、来源模式、MVP 开关、所选模板。 带缩进的 JSON，`schemaVersion: 1`，读取上限 1 MB，原子写入。

在窗口关闭及完成创建操作后写入。文件不存在时直接使用默认值且不写日志；文件不可读、JSON 损坏或 `schemaVersion` 不受支持时，在 `CycloneGames.UIFramework.Editor` 分类下记录一条错误日志，绝不修改 `Assets/`。恢复默认时先关闭 Window Creator（关闭动作会保存），再删除该文件。

### `UserSettings/CycloneGames.UIFramework.WindowCreator.Pending.json`

`UIWindowCreatorPostCompileProcessor` 的编译后绑定任务日志（脚本/Prefab/配置 GUID 与路径、重试次数）。 格式化 JSON，`schemaVersion: 2`，读取上限 1 MB，最多 128 条任务，原子写入。

最后一条排队任务完成时自动删除。校验失败的文件会被移动到同目录的 `CycloneGames.UIFramework.WindowCreator.Pending.invalid.<UTC时间戳>.json`（若移动失败，会阻止后续日志写入并记录错误）。Editor 编译绑定期间不要删除。关闭 Editor 后删除 `Pending.json` 只会放弃未完成的编译后绑定，`Assets/` 中已保存的 Prefab 和配置不受影响。`.invalid.*.json` 隔离副本检查后即可删除。

请在项目的 `.gitignore` 中排除 `UserSettings/`，这两个文件都不应提交到版本库。

## 故障排查

- `WindowId` 校验失败：在 `UIWindowConfiguration` 资产上填写非空的 `WindowId`。
- `OpenAsync(windowId)` 报缺少 Provider：给 `UIService` 传入 `IUIWindowAssetProvider`，或改用 `PrefabReference` 配置资产打开窗口。
- 配置不完整：按 `Source` 补齐对应字段（`WindowPrefab`、`PrefabLocation` 或 `PrefabAssetReference.Location`）和 `Layer`，并确认 `UIRoot` 下某个 `UILayer` 引用了这份 `Layer` 配置。
- 打开时 Prefab 被拒绝：在 Prefab 根节点挂上 `UIWindow` 子类组件，并赋给配置的 `WindowPrefab`。
- 容量满导致打不开窗口：关闭闲置窗口，或按实测并发需求调高 `MaxActiveWindows`。
- `PreloadWindowAsync` 因容量抛 `InvalidOperationException`：`MaxPreloadedWindows` 为 `0`，或全部在途预热获取槽位仍被占用。释放部分预热或等待在途 `Acquire` 返回；只要有空闲的在途槽位，驻留满时会自动按 FIFO 淘汰。
- Binder 注册被拒绝：先关闭活跃会话，再调用 `RegisterBinder`/`UnregisterBinder` 或替换 Binder。
- `NavigateAsync` 失败或抛异常：确认离开窗口已打开、进入与离开 ID 不同、直接开子窗口时 `OpenerId` 规则满足，且同一时刻只发起一次 `NavigateAsync`。
- 工作线程调用抛异常：把调用切回 Unity 主线程执行。
- 手动驱动过渡后输入仍被挡住：确认自定义驱动在 `ct` 取消时停止了补间，并在你自己的持有方代码里恢复输入状态。由 `UIService` 管理的会话在取消或失败时会拆除会话，而不是恢复其输入；只有在 `UIService` 会话清理之外自行驱动并保留窗口实例时，才需要自己恢复 `CanvasGroup` 的 `interactable` 和 `blocksRaycasts`。
- 舞台 `RawImage` 黑屏或无画面：查看 `Activate()` 返回值和 `panel.LastFailureReason`，确认 `renderCamera.cullingMask` 包含模型图层、主相机排除了舞台图层，并确认能解析到可用的 `UI3DStageHost`。
- `Activate()` 返回 `Failed`：调用 `stageConfig.Validate(errors)` 查看全部规则错误，并调用 `panel.TryValidateRig(out detail)` 检查 `subCanvas`/`displaySurface`/`stageRoot`/`renderCamera` 层级和 `renderLayer` 取值。
- 面板一直停在 `Queued`：`Queue` 没有超时时间。释放另一个同 `stageId` 的活跃舞台，或对排队面板调用 `Release()`。
- 拖拽时模型转了两倍角度：拖拽只消费 `Drag`，悬停只消费 `Move`，不要把两者的位移相加。
- 舞台上点击或拖拽没反应：指定非空的 `IUIStage3DPointerHandler`，开启 `RawImage.raycastTarget`，并确认场景中有带输入模块的 `EventSystem` 和覆盖显示面的 `GraphicRaycaster`。
- 宽屏上算出的拖拽角度不对：先判断 `ScreenDelta.sqrMagnitude` 达到阈值，再用 `Mathf.Atan2(pointerEvent.ScreenDelta.y, pointerEvent.ScreenDelta.x)` 计算，不要用 `NormalizedDelta`。
- 关窗后外部挂载的模型还在：面板从不销毁 `AttachVisual` 挂载的实例，请由持有它的脚本或资源 Provider 调用 `DetachVisual` 后重新挂回或释放。
