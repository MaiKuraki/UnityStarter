# 舞台指针输入

[English](StageInput.md) | 简体中文 | [面板搭建](Stage3D.SCH.md)

## 指针输入契约

### 桥与 Handler 解析

`UIEmbedded3DInputBridge` 实现了 `UnityEngine.EventSystems` 命名空间下的六个 UGUI 接口（所在程序集为 `UnityEngine.UI`）：`IPointerDownHandler`、`IPointerUpHandler`、`IPointerClickHandler`、`IDragHandler`、`IScrollHandler` 和 `IPointerMoveHandler`。每次回调在栈上构造一个 `StagePointerEvent` 值，同步调用 `handler.OnStagePointer(in pointerEvent)`。它不做射线检测、点击计数、键盘轮询、跨回调触摸追踪或事件去重，也不写任何 `Transform`。

桥的 asmdef 与代码都不引用任何输入包，只要 UGUI 输入模块派发标准 UGUI 指针事件就能驱动它。

每次回调由 `ResolveHandler()` 按以下顺序选出唯一 Handler：

1. 字段 `pointerHandler`（类型 `MonoBehaviour`）非空时，返回 `pointerHandler as IUIStage3DPointerHandler`。如果挂进来的 `MonoBehaviour` 没有实现 `IUIStage3DPointerHandler`，这里会得到 `null`，桥不会再回退到 `runtimeHandler` 或 `localHandler`。
2. `runtimeHandler` 非空时返回 `runtimeHandler`。
3. `localHandler`：`OnEnable` 时用 `GetComponent<IUIStage3DPointerHandler>()` 在桥所在 GameObject 上查找并缓存的实现，但仅当 `OnEnable` 那一刻 `pointerHandler` 和 `runtimeHandler` 都为 `null` 时才缓存（否则 `localHandler` 为 `null`）。

`SetPointerHandler(IUIStage3DPointerHandler handler)` 会执行 `runtimeHandler = handler` 和 `pointerHandler = handler as MonoBehaviour`；当 `handler` 为 `null` 时还会清空 `localHandler`。由此得到几个具体行为：

- 传入非空 Handler（包括 `MonoBehaviour`）会替换掉 Inspector 里配置的 `pointerHandler` 引用。
- 传入不继承 `MonoBehaviour` 的纯 C# 对象时，`pointerHandler` 被置为 `null`，事件改由 `runtimeHandler` 接收。
- 传入 `null` 会同时清空 `pointerHandler`、`runtimeHandler` 和 `localHandler`，停止一切派发。如果之后把桥禁用再重新启用，而两个 Handler 字段仍为 `null`，`OnEnable` 会重新从本 GameObject 上缓存 `localHandler`。

当解析到的 Handler 为 `null`、`eventData` 或 `panel` 为 null、或通过 `TryGetNormalizedViewportPosition` 坐标转换失败时，`Dispatch` 直接返回、不调用任何对象。只有 `screenDelta` 非零的事件才额外要求 `DisplayArea` 非空且 `rect.width`、`rect.height` 为正（用于计算 `NormalizedDelta`）；`screenDelta` 为零的事件不做这个尺寸检查。

```mermaid
flowchart LR
    UGUI["UGUI EventSystem"] --> Bridge["UIEmbedded3DInputBridge"]
    Bridge -->|六个 UGUI 回调| Event["StagePointerEvent 值"]
    Event -->|OnStagePointer in e| Handler["单个 IUIStage3DPointerHandler"]
    Handler --> Router["可选的上层路由器或手势状态机"]
    Router -.->|点击或按需调用| Hit["panel.TryRaycastStage"]
    Router -.->|坐标映射| Pos["panel.TryGetNormalizedViewportPosition"]
```

桥上的 `panel` 留空时在 `Awake`/`OnEnable` 自动取父级的 `UIEmbedded3DPanel`；`displayArea` 留空时回退到 `panel.DisplaySurface.rectTransform`。计算 `NormalizedPosition` 时传给面板方法的 `eventCamera` 取 `eventData.pressEventCamera ?? eventData.enterEventCamera`。

### UGUI 回调映射与相位

桥发出的事件都传入 `PointerId = eventData.pointerId`（保留鼠标左键 `-1`、中键 `-2`、右键 `-3`）、`Button = eventData.button` 和 `ScreenPosition = eventData.position`：

- `OnPointerDown`：`Phase = Down`，`ScreenDelta = Vector2.zero`，`ScrollDelta = Vector2.zero`。
- `OnPointerUp`：`Phase = Up`，`ScreenDelta = Vector2.zero`，`ScrollDelta = Vector2.zero`。拖拽后松手只发 `Up`；桥没有订阅 `IEndDragHandler`，也不会把拖拽结束转成 `Cancel`。
- `OnPointerClick`：`Phase = Click`，`ScreenDelta = Vector2.zero`，`ScrollDelta = Vector2.zero`（点击是否成立由 UGUI 自己的阈值规则决定）。
- `OnDrag`：`Phase = Drag`，`ScreenDelta = eventData.delta`，`ScrollDelta = Vector2.zero`（只在一次 UGUI 拖拽会话中派发）。
- `OnScroll`：`Phase = Scroll`，`ScreenDelta = Vector2.zero`，`ScrollDelta = eventData.scrollDelta`。
- `OnPointerMove`：`Phase = Move`，`ScreenDelta = eventData.delta`，`ScrollDelta = Vector2.zero`。指针进入或离开悬停对象时 UGUI 也会发移动通知，所以某些 `Move` 的增量可能是 `Vector2.zero`。

`Stage3DPointerPhase` 是普通非 `[Flags]` 枚举，共七个成员：`Down = 0`、`Up = 1`、`Click = 2`、`Drag = 3`、`Scroll = 4`、`Cancel = 5`、`Move = 6`。

桥自身从不发出 `Cancel`。`Cancel` 由上层手势状态机、焦点丢失策略或自定义输入源主动调用 `handler.OnStagePointer(in cancelEvent)` 发出，用来中止正在进行的手势。Handler 在收到 `Up` 和 `Cancel` 时都应复位按压标记、触点追踪和计时器。

### StagePointerEvent 字段与构造

`StagePointerEvent` 是不可变 `readonly struct`（52 字节），有 8 个只读属性、没有公开字段，只有一个公开构造函数：

```csharp
public StagePointerEvent(
    int pointerId,
    PointerEventData.InputButton button,
    Stage3DPointerPhase phase,
    Vector2 normalizedPosition,
    Vector2 normalizedDelta,
    Vector2 scrollDelta,
    Vector2 screenPosition,
    Vector2 screenDelta)
```

各属性的含义：

- `PointerId`（`int`）、`Button`（`PointerEventData.InputButton`）、`Phase`（`Stage3DPointerPhase`）：指针标识、按键和相位。
- `NormalizedPosition`（`Vector2`）：由桥生成时，是经过 `uvRect` 映射并 clamp 到 `[0, 1]` 的显示面 UV 坐标。
- `NormalizedDelta`（`Vector2`）：由桥生成时，在 `screenDelta` 非零情况下为 `(screenDelta.x / displayArea.rect.width, screenDelta.y / displayArea.rect.height)`，否则为 `Vector2.zero`，两个轴各自独立缩放。
- `ScrollDelta`（`Vector2`）：桥上只在 `Scroll` 相位非零（自定义输入源也可传入自己计算的值）。
- `ScreenPosition`（`Vector2`）和 `ScreenDelta`（`Vector2`）：屏幕像素坐标和像素位移。

构造函数把每个参数原样写入属性，不做换算。当你在桥之外自己构造 `StagePointerEvent` 时（例如手柄、触控或测试代码），需要在传入 `ScreenPosition` 和 `ScreenDelta` 的同时自己算好并传入 `NormalizedDelta`；结构体本身绝不会用 `ScreenDelta` 或 `NormalizedPosition` 推导 `NormalizedDelta`。如果下游 Handler 不用像素坐标，就显式传 `Vector2.zero`，不要把两套坐标混用。

### 同帧 Move 与 Drag，以及向量选择

UGUI 在同一帧先处理悬停移动再处理拖拽，并复用同一个 `PointerEventData.delta`。按住按键且光标在表面内移动时，Handler 会在同一帧先收到 `Move` 再收到 `Drag`，且位移相同。桥原样转发两者、不做过滤。按职责各管一种相位即可：拖拽逻辑只处理 `Drag`（可再加自己的按压标记或 `Button` 判断），悬停逻辑只处理 `Move`（需要时可在按住按键期间忽略 `Move`）。不要把 `Move` 和 `Drag` 的位移加在一起。

算几何角度或像素距离阈值时用 `ScreenDelta`/`ScreenPosition`。在 `320 x 180` 的表面上做真实 45° 的屏幕斜向拖拽 `(64, 64)` 像素，`NormalizedDelta` 是 `(0.2, 0.35556)`，对它求 `Atan2` 得到约 `60.64°` 而不是 `45°`。先判断 `pointerEvent.ScreenDelta.sqrMagnitude` 达到最小位移阈值，再用 `Mathf.Atan2(pointerEvent.ScreenDelta.y, pointerEvent.ScreenDelta.x) * Mathf.Rad2Deg` 计算角度。

## 输入接入方式

三种接入方式都可以直接使用包内现成代码。

### 方式一：向桥注入 Handler

在 Inspector 把一个实现 `IUIStage3DPointerHandler` 的 `MonoBehaviour` 赋给 `pointerHandler`，或在运行时调用 `SetPointerHandler` 传入任意实现（包括纯 C# 对象）。

下面的纯 C# Handler 在按住左键拖拽时旋转目标，只消费 `Drag` 相位，用 `ScreenDelta` 做像素死区判断，并在 `Up` 或 `Cancel` 时复位：

```csharp
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.UI
{
    public sealed class StageOrbitHandler : IUIStage3DPointerHandler
    {
        private readonly UIEmbedded3DPanel panel;
        private readonly Transform target;
        private readonly float degreesPerPixel;
        private bool dragging;

        public StageOrbitHandler(
            UIEmbedded3DPanel stagePanel,
            Transform targetTransform,
            float yawDegreesPerPixel)
        {
            panel = stagePanel;
            target = targetTransform;
            degreesPerPixel = yawDegreesPerPixel;
        }

        public void OnStagePointer(in StagePointerEvent pointerEvent)
        {
            switch (pointerEvent.Phase)
            {
                case Stage3DPointerPhase.Down:
                    if (pointerEvent.Button == PointerEventData.InputButton.Left)
                    {
                        dragging = true;
                    }
                    break;
                case Stage3DPointerPhase.Drag:
                    if (dragging && target != null && pointerEvent.ScreenDelta.sqrMagnitude >= 0.25f)
                    {
                        float yaw = -pointerEvent.ScreenDelta.x * degreesPerPixel;
                        target.Rotate(0f, yaw, 0f, Space.Self);
                        if (panel != null)
                        {
                            panel.RequestRedraw();
                        }
                    }
                    break;
                case Stage3DPointerPhase.Up:
                case Stage3DPointerPhase.Cancel:
                    dragging = false;
                    break;
            }
        }
    }
}
```

在界面控制器里注入与解绑：

```csharp
var handler = new StageOrbitHandler(stagePanel, modelRoot, 0.4f);
inputBridge.SetPointerHandler(handler);

// When closing the screen or destroying the model:
inputBridge.SetPointerHandler(null);
```

`SetPointerHandler(null)` 会立即停止桥向该 Handler 派发事件；如果还要释放模型实例，请另外调用 `Release()` 或移出模型父节点。

### 方式二：通过上层路由器分发

桥只向一个 Handler 发送事件。当一个显示面需要同时支持悬停提示、点击选中和拖拽视角时，写一个纯 C# 的 `IUIStage3DPointerHandler` 路由器，持有固定的 Handler 引用（在 Composition Root 一次创建，绝不在回调里分配），按自己的优先级或捕获规则转发：

```csharp
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace Game.UI
{
    public sealed class StagePointerRouter : IUIStage3DPointerHandler
    {
        private readonly IUIStage3DPointerHandler modalHandler;
        private readonly IUIStage3DPointerHandler cameraHandler;
        private bool modalOwnsPointer;

        public StagePointerRouter(
            IUIStage3DPointerHandler modalGestureHandler,
            IUIStage3DPointerHandler cameraInputHandler)
        {
            modalHandler = modalGestureHandler;
            cameraHandler = cameraInputHandler;
        }

        public void OnStagePointer(in StagePointerEvent pointerEvent)
        {
            if (pointerEvent.Phase == Stage3DPointerPhase.Down)
            {
                modalOwnsPointer = IsInsideHandle(pointerEvent.NormalizedPosition);
            }

            if (modalOwnsPointer)
            {
                modalHandler?.OnStagePointer(in pointerEvent);
            }
            else
            {
                cameraHandler?.OnStagePointer(in pointerEvent);
            }

            if (pointerEvent.Phase == Stage3DPointerPhase.Up
                || pointerEvent.Phase == Stage3DPointerPhase.Cancel)
            {
                modalOwnsPointer = false;
            }
        }

        private static bool IsInsideHandle(Vector2 normalizedPosition)
        {
            return normalizedPosition.x < 0.2f && normalizedPosition.y < 0.2f;
        }
    }
}
```

把路由器通过 `SetPointerHandler(router)` 交给桥即可。`modalOwnsPointer` 在 `Down` 时锁定捕获，在 `Up` 或 `Cancel` 时一定释放。如果需要不做拦截的多播广播，在你的路由器里按固定顺序依次调用各持有 Handler 的 `OnStagePointer(in pointerEvent)` 即可。

### 方式三：绕开桥

`UIEmbedded3DPanel` 不持有 `UIEmbedded3DInputBridge` 或 `IUIStage3DPointerHandler` 引用，所以完全可以不走桥：

- 挂一个使用你自己输入栈的 `MonoBehaviour`（外部输入包、手柄或 VR 射线轮询、触控笔设备事件流等）。像触控笔压感或倾角这类设备专有数据直接从原始事件读取，再用 `panel.TryGetNormalizedViewportPosition` 和 `panel.TryRaycastStage` 查询舞台，改变模型后调用 `panel.RequestRedraw()`。
- 想给已有的 `IUIStage3DPointerHandler` 喂非 UGUI 来源的事件（例如手柄焦点移动、回放数据或自动化测试），自己构造 `StagePointerEvent` 并调用 `handler.OnStagePointer(in e)`。按下游 Handler 实际读取的字段，一致地提供归一化值（`NormalizedPosition`、`NormalizedDelta`）和像素值（`ScreenPosition`、`ScreenDelta`）。

下面的示例把屏幕坐标转成一次经过射线确认的舞台点击，全程不用桥组件：

```csharp
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.UI
{
    public sealed class ExternalStagePicker
    {
        private readonly UIEmbedded3DPanel panel;
        private readonly Camera uiEventCamera;
        private readonly IUIStage3DPointerHandler selectionHandler;

        public ExternalStagePicker(
            UIEmbedded3DPanel stagePanel,
            Camera eventCamera,
            IUIStage3DPointerHandler onSelection)
        {
            panel = stagePanel;
            uiEventCamera = eventCamera;
            selectionHandler = onSelection;
        }

        public bool TryPickAtScreen(Vector2 screenPosition)
        {
            if (panel == null
                || !panel.TryGetNormalizedViewportPosition(
                    screenPosition,
                    uiEventCamera,
                    out Vector2 normalized))
            {
                return false;
            }

            if (!panel.TryRaycastStage(normalized, out _))
            {
                return false;
            }

            var clickEvent = new StagePointerEvent(
                0,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Click,
                normalized,
                Vector2.zero,
                Vector2.zero,
                screenPosition,
                Vector2.zero);
            selectionHandler?.OnStagePointer(in clickEvent);
            return true;
        }
    }
}
```

## 上层输入职责边界

对接外部输入框架或设备 API 时，保持依赖单向：项目侧适配器程序集同时引用输入包和 `CycloneGames.UIFramework.Stage3D`，把输入状态或动作转换成面板查询或 `StagePointerEvent` 调用，不把输入包类型带进 `CycloneGames.UIFramework`。`Stage3D` 程序集本身不引用任何输入包。

- 多点触控：每次回调都有 `PointerId`。活跃手指记录在你自己的手势 Handler 里，用定容缓冲区或字典保存，在 `Up`、`Cancel` 和组件失活时清空。
- 复合手势：双击间隔、长按时长、捏合比例、滑动手势角度范围、速度阈值放在 Handler 的序列化字段或构造参数里。计时在你的 `Update` 循环或单调时钟上推进，不放进包代码。
- 键盘修饰键（Shift、Ctrl、Alt）：`StagePointerEvent` 没有修饰键字段，桥也不轮询键盘。定义一个项目自有的小接口（例如只暴露布尔修饰键状态的接口），由 Composition Root 注入实现，具体实现里查询宿主使用的输入栈即可。高频回调里不要做输入包类型查找或访问设备单例。

## Sample 参考实现

主包不附带旋转组件。Sample 包单独提供了一份精简的 `IUIStage3DPointerHandler` 参考实现：`UIStage3DOrbitController`（`CycloneGames.UIFramework.Samples.StagePreview.UIStage3DOrbitController`，位于 `com.cyclone-games.ui-framework.sample` 包的 `Samples/StagePreview/Scripts/Interaction/UIStage3DOrbitController.cs`）。它在 `switch` 中只处理 `Drag`（按 `NormalizedDelta.x` 旋转偏航）和 `Click`（仅在开启 `rotateOnClickTarget` 时调用 `TryRaycastStage` 做命中判断后旋转），其他相位自然不进入分支，并提供 `SetTarget(Transform)` 供外部绑定运行时模型。在 `StagePreviewSample.unity` 中的运行步骤见 [Sample 场景指南](../../CycloneGames.UIFramework.Sample/Samples/README.SCH.md)。正式项目中请把这一写法抄进自己的程序集，不要让生产代码引用 Sample 程序集。
