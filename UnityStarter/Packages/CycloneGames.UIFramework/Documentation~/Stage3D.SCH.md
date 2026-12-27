# Stage3D 参考与输入指南

[English](Stage3D.md) | 简体中文

用 3D 舞台在 UGUI 窗口中预览角色、道具等可交互模型。在面板所属程序集引用 `CycloneGames.UIFramework.Stage3D`。窗口配置见 [UIFramework](../README.SCH.md)。

```mermaid
flowchart LR
    Window["窗口 View 或控制器"] -->|Activate / Release| Panel["UIEmbedded3DPanel"]
    Host["UI3DStageHost"] --> Pool["UI3DStagePool"]
    Config["UI3DStageConfig 资产"] --> Panel
    Panel --> Pool
    Pool --> RT["池化 RenderTexture"]
    RT --> Raw["RawImage displaySurface"]
    Panel --> Cam["舞台相机与主光源"]
    UGUI["UGUI EventSystem"] --> Bridge["UIEmbedded3DInputBridge"]
    Bridge --> Handler["IUIStage3DPointerHandler"]
    Handler -.->|按需查询| Panel
```

## 搭建面板结构

1. 在窗口的子 GameObject 上挂 `UIEmbedded3DPanel`，舞台打开期间保持该 GameObject 激活，让 `LateUpdate` 能推进刷新节拍。
2. 在面板下创建子 Canvas（`subCanvas`），关闭 `overrideSorting`。需要指针输入时，在 `RawImage` 所属的 Canvas 上添加 `GraphicRaycaster`。
3. 在 `subCanvas` 上或它下面放 `RawImage`（`displaySurface`），需要指针输入时开启 `raycastTarget`。创作期留空 `RawImage.texture`（`Awake` 会清空它，`Activate` 会绑定池纹理）。
4. 在面板对象下建空子 `Transform` `stageRoot`，把 `renderCamera`（`Camera`）放到 `stageRoot` 下。`TryValidateRig(out detail)` 会在分配资源前检查这套父子结构。
5. 绑定 `UIEmbedded3DPanel` 序列化字段：`subCanvas`、`displaySurface`、`renderCamera`、`stageRoot`、`stageConfig`（通过 `Assets > Create > CycloneGames > UIFramework > 3D Stage Config` 创建）、可选 `keyLight`（留空时默认取 `stageRoot` 下第一个子 `Light`）、可选 `stageVolumeBehaviour`、可选 `stageHost`、`renderLayer`（`-1` 或 `0..31`，默认 `-1`）和 `preferredTierIndex`（默认 `0`）。
6. 在常驻根对象（如 `UIRoot` 或应用根节点）上放一个 `UI3DStageHost`（`[DisallowMultipleComponent]`），并确保它比使用它的面板活得更久。面板按顺序解析池：`Activate(poolOverride)` 传入的池、序列化 `stageHost`、父级 `UI3DStageHost`、`transform.root` 下的宿主；找不到或池已释放时返回 `Failed`。
7. 需要指针输入时，在 `displaySurface.gameObject` 上挂 `UIEmbedded3DInputBridge`，绑定 `panel`（可选 `displayArea` 留空时回退到 `panel.DisplaySurface.rectTransform`），并通过 `pointerHandler` 或 `SetPointerHandler` 指定 `IUIStage3DPointerHandler`。场景里需要有带输入模块的 `EventSystem`，以及覆盖 `displaySurface` 的 `GraphicRaycaster`。

## 生命周期、预算与模型所有权

在 `UIWindow.OnOpened` 调用 `Activate()`（或 `Activate(poolOverride)`），在 `OnClosed` 调用 `Release()`。`Activate()` 在 `Active` 或 `Queued` 状态下重复调用是幂等的，返回 `UI3DStageActivationStatus`：

- `Inactive`（`0`）：初始状态，或 `Release()` 之后的状态。
- `Active`（`1`）：持有池化 `RenderTexture` 和预算租约，并已绑定到 `displaySurface`。
- `Rejected`（`2`）：该 `stageId` 的 `maxActiveInstances` 已满且 `overflowPolicy` 为 `Reject`。拒绝属于预算策略结果，不打错误日志。
- `Queued`（`3`）：预算已满且 `overflowPolicy` 为 `Queue`。面板进入按 `stageId` 划分的 FIFO 队列，排队没有自动超时；同 `stageId` 的活跃面板释放时会授权下一个排队者。调用 `Release()` 可取消排队项。
- `Failed`（`4`）：配置非法、结构检查未过、池缺失或已释放、纹理绑定失败。查看 `panel.LastFailureReason`，并调用 `stageConfig.Validate(errors)` 获取全部校验错误；每次进入 `Failed` 会在 `CycloneGames.UIFramework.Stage3D` 分类下记录一条错误日志。
- `Disposed`（`5`）：`OnDestroy` 已执行，之后再调用 `Activate()` 都返回 `Disposed`。

预算在同一个 `UI3DStagePool` 内按 `stageConfig.StageId` 共享。模型所有权分三种情况：

- 配置上的 `stageModelPrefab`：由面板在 `stageRoot` 下实例化，通过 `panel.OwnedModelInstance` 暴露，并在 `Release()` 时由面板销毁。
- Prefab 里预先摆在 `stageRoot` 下的对象：保持 Prefab 子物体身份，`Release()` 不会销毁它们。
- 通过 `AttachVisual` 传入的对象：面板只记录引用。`DetachVisual` 和 `Release()` 都不销毁它们，也不改变它们的父节点；归还或销毁由持有它们的脚本或资源 Provider 负责。

同一池内共享 `stageId` 的面板应配置相同的 `maxActiveInstances`。首次申请确定并发上限，最后一个持有者释放后可重新设置。每个客户端仅持有一份活跃或排队请求。上限冲突或队列已满时返回 `Rejected`。默认全池最多允许 64 个等待请求。调用 `Release()` 可取消排队。授权失败或回调抛出异常时，池会继续尝试下一位等待者。

```csharp
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace Game.UI
{
    public sealed class CharacterPreviewWindow : UIWindow
    {
        [SerializeField] private UIEmbedded3DPanel stagePanel;

        protected override void OnOpened()
        {
            base.OnOpened();
            if (stagePanel != null)
            {
                stagePanel.Activate();
            }
        }

        protected override void OnClosed()
        {
            if (stagePanel != null)
            {
                stagePanel.Release();
            }

            base.OnClosed();
        }

        public bool ShowExternalModel(GameObject loadedInstance)
        {
            return stagePanel != null && stagePanel.AttachVisual(loadedInstance);
        }

        public void ReturnExternalModel(GameObject loadedInstance, Transform ownerRoot)
        {
            if (stagePanel == null || loadedInstance == null)
            {
                return;
            }

            if (stagePanel.DetachVisual(loadedInstance))
            {
                loadedInstance.transform.SetParent(ownerRoot, false);
            }
        }
    }
}
```

## 配置资产：UI3DStageConfig

从 `Assets > Create > CycloneGames > UIFramework > 3D Stage Config` 创建资产。`UI3DStageConfig` 是一个 `ScriptableObject`（非 `sealed`），17 个序列化字段各自对应只读的 PascalCase 属性。面板只读这一份配置来决定相机、灯光、纹理档位、MSAA/HDR、刷新方式和实例预算。

各字段默认值与合法范围：

- `stageId`（`string`，默认 `""`）：池预算键，不是资源路径。必须非空且首尾不含空白字符。共享同一个池且 `StageId` 相同的多个面板共用一份并发预算。
- `stageModelPrefab`（`GameObject`，默认 `null`）：激活时由面板实例化的可选模型 Prefab。非空时必须至少包含一个子级 `Renderer`（用 `GetComponentInChildren<Renderer>(true)` 检查）。留空 `null` 时保留 `StageRoot` 下已有内容，或由运行时通过 `AttachVisual` 挂载模型。
- `fieldOfView`（`float`，默认 `35`）：相机垂直视场角（度），有限值且在 `(0, 180)` 内。预览常用 `10` 到 `90`。
- `nearClipPlane`（`float`，默认 `0.1`）与 `farClipPlane`（`float`，默认 `20`）：有限正数，且满足 `farClipPlane > nearClipPlane`。
- `clearFlags`（`CameraClearFlags`，默认 `SolidColor`）：允许 `SolidColor`、`Depth` 或 `Nothing`，`Skybox` 会被判非法。`backgroundColor`（`Color`，默认 `(0.05, 0.07, 0.12, 1)`）要求各分量有限；当 `clearFlags` 为 `SolidColor` 时作为背景色应用到相机。
- `lighting`（`UI3DStageLightingSettings`）：包含 `applyToKeyLight`（默认 `true`）、`keyLightColor`（默认 `Color.white`）、`keyLightIntensity`（默认 `1.1`，有限且 `>= 0`）、`keyLightEulerAngles`（默认 `(40, 50, 0)`，各分量有限）和 `keyLightShadows`（默认 `LightShadows.None`，取值 `None`、`Hard` 或 `Soft`）。
- `volume`（`UI3DStageVolumeSettings`）：包含 `enabled`（默认 `false`）、`weight`（默认 `0`，合法范围 `0..1`）和 `priority`（默认 `0`，合法范围 `-100..100`）。
- `textureTiers`（`UI3DStageTextureTier[]`）：默认三档 `512x288x24`、`768x432x24`、`1024x576x24`。数组必须非空且 `(width, height, depth)` 不重复；`width`、`height` 在 `16..4096` 内；`depth` 只能是 `0`、`16` 或 `24`。
- `antiAliasing`（`int`，默认 `1`）：MSAA 采样数，只能是 `1`、`2`、`4` 或 `8`。
- `useHdrFormat`（`bool`，默认 `false`）：为 `true` 时池纹理申请 `RenderTextureFormat.DefaultHDR`，为 `false` 时申请 `RenderTextureFormat.ARGB32`（两者都使用 `RenderTextureReadWrite.sRGB`）。该开关不改变项目色彩空间，也不自动开启后处理或指定材质。
- `refreshMode`（`UI3DStageRefreshMode`，默认 `Continuous`）：取值 `Continuous`、`DirtyFrame` 或 `FrameLimited`。
- `refreshIntervalFrames`（`int`，默认 `1`）：`FrameLimited` 模式下的帧间隔，范围 `1..120`。
- `maxActiveInstances`（`int`，默认 `1`）：该池中每个 `stageId` 的最大并发活跃数，范围 `1..64`。
- `overflowPolicy`（`UI3DStageOverflowPolicy`，默认 `Reject`）：取值 `Reject` 或 `Queue`。
- `idleTextureRetentionPerTier`（`int`，默认 `0`）：每个档位最多保留的空闲纹理数，范围 `0..8`。默认 `0` 表示面板释放纹理时直接销毁。

### 校验方法

- `bool IsValid`：只返回布尔值，不格式化字符串也不分配集合，面板申请资源前会先调用它。
- `bool Validate(ICollection<string> errors)`：`errors` 为 `null` 时抛 `ArgumentNullException`；否则把当前检测到的全部英文错误文本追加到调用方集合末尾（不清空集合原有内容），仅在本配置没有错误时返回 `true`。
- `bool HasTextureTier(int width, int height, int depth)`：存在宽高深完全一致的档位时返回 `true`。

`IsValid` 与 `Validate` 的通过结论一致，且都不查询 GPU 能力。MSAA 档位或 `DefaultHDR` 的硬件支持情况只在 Inspector 里作为非阻塞提示展示，保证同一配置资产在不同机器和 GPU 上的校验结果一致。

## 自定义 Inspector（UI3DStageConfigEditor）

`UI3DStageConfigEditor`（`Editor/InspectorDrawer/UI3DStageConfigEditor.cs`）顶部显示 `VALID` 或 `INVALID` 徽标，并在折叠分组上方列出全部校验错误。它支持多对象编辑（`[CanEditMultipleObjects]`）与混合值提示，每批修改合并为一次 Undo/Redo。字段按六个分组排列：

- `Stage & Model`：`stageId` 与 `stageModelPrefab`，提示里说明 `Stage Id` 是预算键，模型 Prefab 留空时使用 Prefab 已摆子物体或运行时挂载对象。
- `Camera`：`fieldOfView`、`nearClipPlane`/`farClipPlane`（裁剪面顺序非法时行内红字提示）、`clearFlags` 下拉框（`Solid Color`、`Depth`、`Nothing`；既有序列化值不在三者之内时给错误提示），以及 `backgroundColor`（非 `Solid Color` 时置灰）。
- `Key Light`：`Apply to Key Light` 开关，以及颜色、强度、欧拉角、阴影模式子字段。子字段始终可见，开关关闭时置灰。
- `Stage Volume`：`Enable Stage Volume` 开关，以及 `weight` 滑条（`0..1`）和 `priority` 输入框（`-100..100`），开关关闭时置灰。底部弱化提示写明真实运行规则：面板只切换所绑定 `stageVolumeBehaviour` 的 enabled 状态，`weight` 和 `priority` 要设在 `Volume` 组件自身上或由上层代码写入。
- `Render Texture Tiers`：紧凑的 `width`/`height`/`depth` 行，含 `depth` 下拉（`0 (No Depth)`、`16-bit`、`24-bit`）、每行删除按钮（最后一档或混合值时禁用）、`+ Add Tier`、`Presets` 菜单，以及仅在出现重复档位时显示的 `Remove Duplicates` 按钮。每行展示最大公约数宽高比、显存估算（`width * height * (颜色字节数 + depth / 8) * MSAA`，LDR 颜色按 4 字节、HDR 按 8 字节计），重复时给黄色提示。
- `Refresh, Anti-Aliasing & Budget`：`refreshMode` 说明、`refreshIntervalFrames`（非 `FrameLimited` 时置灰；`FrameLimited` 下附估算帧率提示）、`antiAliasing` 下拉（`1 (Off)` 到 `8 (8x MSAA)`，大于 1 时附 MSAA 显存与 resolve 提示）、`useHdrFormat` 说明与 `DefaultHDR` 不受支持时的非阻塞 `SystemInfo` 警告、`maxActiveInstances` 滑条（`1..64`）、按真实池行为编写的 `overflowPolicy` 说明，以及 `idleTextureRetentionPerTier` 滑条（`0..8`）和空闲保留/并发预算显存上界估算。估算只按当前配置里去重后的档位计算，不代表池里按配置实时记账的字节数。

运行时，相机字段与灯光字段（`applyToKeyLight` 为 `true` 时）会应用到 `renderCamera` 和 `keyLight`（`keyLight` 为空时取 `stageRoot` 下第一个子 `Light`）。体积方面，面板只在 `stageVolumeBehaviour` 非空时执行 `stageVolumeBehaviour.enabled = config.Volume.enabled`。

## 池与面板生命周期细节

`UI3DStagePool` 以 `UI3DStageTextureTier` 的值相等（`width`、`height`、`depth`）作为空闲纹理分桶键。池创建的纹理使用双线性过滤、clamp 环绕、关闭 mipmap，名字格式为 `"UIEmbedded3D_" + ownerInstanceId`。

`AcquireTexture` 检查空闲列表时，同时匹配 `candidate.graphicsFormat`（对照 `GraphicsFormatUtility.GetGraphicsFormat(format, true)`）和 `candidate.antiAliasing`（对照请求的 MSAA 采样数）。比较解析后的 `GraphicsFormat` 是必要的：在 D3D11 上 `DefaultHDR` 会解析成设备相关格式（例如 `ARGBHalf`），不等于请求枚举 `RenderTextureFormat.DefaultHDR`。该档位桶里格式或 MSAA 不匹配的空闲纹理会直接销毁，不再复用。`ReleaseTexture` 在空闲列表数量小于 `idleTextureRetentionPerTier` 时保留纹理，超出的立即销毁。

池的计数与方法：

- `ActiveLeaseCount`：当前活跃预算租约数。
- `IdleTextureCount` 和 `PendingCount`：当前空闲缓存纹理数和排队客户端数。
- 累计计数：`CreatedTextureCount`、`ReusedTextureCount`、`DestroyedTextureCount`、`RejectedCount`、`QueuedRequestCount`、`GrantedFromQueueCount`。
- `TrimIdle()` 销毁所有空闲缓存纹理，不影响活跃租约。`ReleaseAll()` 释放整个池并销毁池追踪的全部纹理（含活跃中的纹理）。池释放后调用 `RequestActivation` 和 `AcquireTexture` 会抛 `ObjectDisposedException`。
- 资源池方法、面板命令和输入事件均应在 Unity 主线程执行。

面板回调与状态细节：

- `Awake` 应用相机、灯光与体积开关设置，停用 `renderCamera` 并清空 `displaySurface.texture`。只有显式调用 `Activate()`（一般放在 `UIWindow.OnOpened`）才会真正申请资源。
- 已处于 `Active` 时再调 `Activate()` 只重新应用显隐/暂停抑制并返回 `Active`；已处于 `Queued` 时返回 `Queued`，不会重复入队。
- `Release()` 取消排队，停用相机，解绑并归还纹理，销毁面板自有模型，再归还并发槽位。下一个排队客户端可立即复用纹理。
- `OnDisable` 立即停用 `renderCamera`；`OnEnable` 在仍处于 `Active` 时重新应用抑制；`OnDestroy` 调用 `Release()` 并把状态置为 `Disposed`。
- `SetHostVisible(bool)` 和 `SetPaused(bool)` 保留 RT 与预算租约，从抑制恢复时在 `DirtyFrame` 模式下补渲一帧。`RequestRedraw()` 只在 `Active` 且 `DirtyFrame` 模式下生效（并递增 `RedrawRequestCount`）。
- `AttachVisual(GameObject visual, Transform anchor = null)` 要求面板处于 `Active`、`visual` 非空且无父子循环。`anchor` 是 `stageRoot` 或其子孙时挂到 `anchor` 下，否则挂到 `stageRoot` 下，随后重置局部位置/旋转/缩放、去掉名字末尾的 `(Clone)`、递归设置有效图层并标脏。输入非法或未激活返回 `false`。
- 首选档位索引越界时，面板使用配置中的第一档。

## 空间隔离、图层与刷新

资源池为每个活跃客户端分配独立的局部偏移，释放时回收槽位。默认间距为 100 个局部单位。需要自定义时，创建共享的 `new UI3DStagePool(maxPendingRequests: 16, stageSpacing: 200f)`，通过 `panel.Activate(pool)` 传入，在所有面板释放后调用 `pool.ReleaseAll()`。接入时检查模型包围盒和父节点变换。不同资源池或不同局部坐标系下的模型仍可能在世界空间重叠，主相机应排除舞台图层。

`renderLayer` 规则：

- `renderLayer = -1`（默认）：不覆写 `stageRoot` 图层，也不改相机或灯光的 `cullingMask`。由 `stageModelPrefab` 生成或经 `AttachVisual` 挂载的模型图层设为 `stageRoot.gameObject.layer`（手动摆在 `stageRoot` 下的对象保留各自原图层）。
- `renderLayer` 在 `0..31`：把 `stageRoot` 整棵子树的图层设为该值，把 `renderCamera.cullingMask` 设为 `1 << renderLayer`，并把所有子 `Light.cullingMask` 设为同一掩码。之后挂载或生成的模型同样使用 `renderLayer`。
- `renderLayer` 不影响 Canvas `sortingOrder`、兄弟顺序或窗口 `Priority`。
- 物理射线显式分支计算掩码（`renderLayer >= 0 ? 1 << renderLayer : renderCamera.cullingMask`），因为 C# 移位计数会取低 5 位（相当于对 32 取模）。

`Active` 且未受抑制时的刷新行为：

- `Continuous`：`renderCamera.enabled` 保持 `true`，由 Unity 每帧渲染，适合持续动画的模型。
- `DirtyFrame`：`renderCamera.enabled` 保持 `false`，只在标脏那一帧的 `LateUpdate` 调用一次 `renderCamera.Render()`。激活、`RequestRedraw()`、`AttachVisual`、`DetachVisual` 以及从隐藏/暂停恢复都会标脏。静态展示或手势触发刷新建议选这个模式以省 GPU 开销。
- `FrameLimited`：`renderCamera.enabled` 保持 `false`，距上次渲染达到 `refreshIntervalFrames` 帧时调用一次 `renderCamera.Render()`。

## 按需查询

`UIEmbedded3DPanel` 在指针回调中从不自动做射线检测。上层按需调用两个无状态方法：

- `bool TryGetNormalizedViewportPosition(Vector2 screenPosition, Camera eventCamera, out Vector2 normalizedViewportPosition)`：用 `RectTransformUtility.ScreenPointToLocalPointInRectangle` 把 `screenPosition` 转到 `displaySurface.rectTransform` 局部坐标（Screen Space - Overlay 传 `eventCamera = null`），换算为 `[0, 1]` UV，再过 `displaySurface.uvRect` 映射并再次 clamp。当 `displaySurface` 为空、转换失败或表面宽高非正数时返回 `false` 并把 `Vector2.zero` 写入 `normalizedViewportPosition`。该方法不分配内存、不改状态，舞台未激活时也可调用。
- `bool TryRaycastStage(Vector2 normalizedViewportPosition, out RaycastHit hit)`：只在 `Active` 且 `renderCamera`、`stageRoot` 非空时继续，否则返回 `false`。把入参 clamp 到 `[0, 1]` 后用 `renderCamera.ViewportPointToRay` 构造射线，执行 `Physics.SyncTransforms()` 与 `Physics.Raycast(..., farClipPlane, mask, QueryTriggerInteraction.Ignore)`，仅当命中碰撞体属于 `stageRoot` 子树（`hit.collider.transform.IsChildOf(stageRoot)`）时返回 `true`；否则把 `hit` 置为 `default` 并返回 `false`。因为内部会调用 `Physics.SyncTransforms()`，应在点击等明确操作里按需调用，而不是每次悬停都调。

拖拽、点击、自定义输入路由与手势处理见[舞台指针输入](StageInput.SCH.md)。
