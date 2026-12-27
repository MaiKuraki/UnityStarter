# Window Creator and diagnostics

English | [简体中文](EditorTools.SCH.md) | [UIFramework](../README.md)

- Window Creator (`Tools > CycloneGames > UI Framework > Window Creator`): generates a window script, prefab, `Window Configuration` asset, and optional MVP files from `Editor/Templates/UI/`. Preflight checks output folders, `Layer` binding, `WindowId`, source mode, and that the target script assembly can resolve `CycloneGames.UIFramework.Runtime`. Title text substitution uses `UITextBackendRegistry` (`TMP_Text` backend by default; see [TextMeshPro and text backends](TextMeshPro.md) for custom backend registration). Asset writes use temporary files and create-new moves with `AssetDatabase.MoveAsset` commits, and cross-domain-reload bindings are tracked in a bounded `UserSettings/` journal.
- Template reference guard: never reference `Editor/Templates/UI/UIFramework_TEMPLATED.prefab` or `UIWindow_TEMPLATED.prefab` directly from project scenes or prefabs. Copy them into `Assets/` or let Window Creator unpack them. `UIPrefabTemplateReferenceGuard` checks template GUID references on asset import, on `Tools > CycloneGames > UI Framework > Validate Prefab Template References`, before Player builds, and in batchmode via `-executeMethod CycloneGames.UIFramework.Editor.UIPrefabTemplateReferenceGuard.ValidateFromCommandLine`.
- Inspectors: `UIRoot` context menu `Create UILayer` creates a layer child with `Canvas`, `GraphicRaycaster`, and `UILayer`. Custom inspectors for `UIWindowConfiguration`, `UILayer`, `UIRoot`, `UIAssetContextProvider`, and `UI3DStageConfig` support validation summaries, Undo/Redo, and `SerializedObject`-based editing. `UI3DStageConfigEditor` supports multi-object editing and per-tier memory estimates.
- Runtime and project diagnostics: `UIService.GetPerformanceStats()` returns bounded counters for sessions, states, scene bindings, binders, isolated canvases, and layers. `Tools > CycloneGames > UI Framework > Runtime Monitor` shows bounded snapshots from a selected `UIManager`. `Tools > CycloneGames > UI Framework > Performance Auditor` lists layout, raycaster, material, texture, mask, and canvas boundary review candidates and never writes assets.

The template guard scans project prefabs, scenes and assets in chunks. A missing template directory, unreadable input, metadata over 1 MiB or an asset over 512 MiB prevents a complete build check. Inspect the reported file before retrying.

## Persistence and files

Runtime window management and `Stage3D` write no files and never use `PlayerPrefs`, `EditorPrefs`, or `SessionState`. Only the Editor Window Creator writes local state, under the host Unity project's `UserSettings/` folder (paths below are relative to the Unity project root):

### `UserSettings/CycloneGames.UIFramework.WindowCreator.json`

`UIWindowCreatorWindow` form preferences: namespace, output folders, source mode, MVP toggle, selected template. Indented JSON with `schemaVersion: 1`, 1 MB read cap, atomic write.

Written on window close and after completed creation actions. A missing file leaves defaults untouched with no log entry; unreadable, malformed, or unsupported-`schemaVersion` files log one error in the `CycloneGames.UIFramework.Editor` category and never modify `Assets/`. To reset, close Window Creator first (closing saves), then delete the file.

### `UserSettings/CycloneGames.UIFramework.WindowCreator.Pending.json`

`UIWindowCreatorPostCompileProcessor` post-compile binding journal (script/prefab/config GUIDs and paths, retry counts). Formatted JSON with `schemaVersion: 2`, 1 MB read cap, up to 128 operations, atomic write.

Deleted automatically when the last queued operation finishes. Invalid files are moved to `CycloneGames.UIFramework.WindowCreator.Pending.invalid.<UTC-timestamp>.json` in the same folder (if the move fails, journal writes are blocked and an error logged). Do not delete while Editor is compiling bindings. With Editor closed, deleting `Pending.json` abandons unfinished post-compile binding but leaves prefabs and configs already saved in `Assets/` intact. Quarantined `.invalid.*.json` copies can be deleted after inspection.

Keep `UserSettings/` excluded in your project's `.gitignore`; neither file should be committed.

## Troubleshooting

- `WindowId` validation fails: set a non-empty `WindowId` on the `UIWindowConfiguration` asset.
- `OpenAsync(windowId)` throws a missing-provider error: pass an `IUIWindowAssetProvider` to `UIService`, or open a `PrefabReference` configuration.
- Configuration incomplete: fill the field matching `Source` (`WindowPrefab`, `PrefabLocation`, or `PrefabAssetReference.Location`) and `Layer`, and make sure `Layer` is referenced by a `UILayer` under `UIRoot`.
- Prefab rejected on open: add a `UIWindow`-derived component to the prefab root and assign it to `WindowPrefab`.
- Open rejected at capacity: close unused windows or raise `MaxActiveWindows` to a measured concurrency budget.
- `PreloadWindowAsync` throws `InvalidOperationException` for capacity: either `MaxPreloadedWindows` is `0` or all in-flight preload acquisition slots are still occupied. Release preloads or wait for provider `Acquire` calls to finish; resident FIFO eviction proceeds automatically once an in-flight slot is free.
- Binder registration rejected: close active sessions before calling `RegisterBinder`/`UnregisterBinder` or replacing binders.
- `NavigateAsync` fails or throws: ensure the leaving window is active, entering and leaving IDs differ, `OpenerId` rules hold for direct child opens, and only one `NavigateAsync` runs at a time.
- Calls throw on a worker thread: dispatch the call to the Unity main thread.
- Input stays blocked after driving a transition driver manually: ensure custom drivers stop tweens on `ct` and restore input state in your own owner code. Sessions managed by `UIService` tear down canceled or failed windows rather than re-enabling their input; restore `CanvasGroup` flags manually only for windows you drive outside `UIService` session cleanup.
- Stage `RawImage` is black or blank: check the `Activate()` return value and `panel.LastFailureReason`, verify `renderCamera.cullingMask` includes the model layer and the main camera excludes the stage layer, and confirm a reachable `UI3DStageHost` exists.
- `Activate()` returns `Failed`: call `stageConfig.Validate(errors)` to collect all rule violations and `panel.TryValidateRig(out detail)` to check the `subCanvas`/`displaySurface`/`stageRoot`/`renderCamera` hierarchy and `renderLayer`.
- Panel stays `Queued`: `Queue` has no timeout. Release another active stage with the same `stageId` or call `Release()` on the queued panel.
- Model rotates or moves twice on drag: consume `Drag` only for dragging and `Move` only for hover; never sum both deltas.
- Stage clicks or drags do nothing: assign a non-null `IUIStage3DPointerHandler`, enable `RawImage.raycastTarget`, and verify an `EventSystem` with an input module and a covering `GraphicRaycaster`.
- Drag angle is skewed on wide surfaces: compute `Mathf.Atan2(pointerEvent.ScreenDelta.y, pointerEvent.ScreenDelta.x)` after checking `ScreenDelta.sqrMagnitude` instead of using `NormalizedDelta`.
- External model remains after window close: `Release()` never destroys `AttachVisual` instances. Detach, reparent, or dispose them from their owning script or asset provider.
