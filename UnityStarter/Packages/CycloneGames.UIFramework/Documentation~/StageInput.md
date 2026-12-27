# Stage pointer input

English | [简体中文](StageInput.SCH.md) | [Panel setup](Stage3D.md)

## Pointer input contract

### Bridge and handler resolution

`UIEmbedded3DInputBridge` implements six UGUI interfaces from `UnityEngine.EventSystems` (in the `UnityEngine.UI` assembly): `IPointerDownHandler`, `IPointerUpHandler`, `IPointerClickHandler`, `IDragHandler`, `IScrollHandler`, and `IPointerMoveHandler`. On each callback it builds one stack-allocated `StagePointerEvent` and synchronously calls `handler.OnStagePointer(in pointerEvent)`. It performs no raycasts, click counting, keyboard polling, cross-callback touch tracking, or deduplication, and writes no `Transform`.

The bridge references no input package, so any UGUI input module that dispatches standard UGUI pointer events drives it unchanged.

`ResolveHandler()` selects one handler in this order:

1. `pointerHandler` field (type `MonoBehaviour`) when non-null, returned as `pointerHandler as IUIStage3DPointerHandler`. If the assigned `MonoBehaviour` does not implement `IUIStage3DPointerHandler`, this returns `null` and the bridge does not fall through to `runtimeHandler` or `localHandler`.
2. `runtimeHandler` when non-null.
3. `localHandler`, cached in `OnEnable` via `GetComponent<IUIStage3DPointerHandler>()` on the bridge GameObject only when both `pointerHandler` and `runtimeHandler` were `null` at `OnEnable` (otherwise `localHandler` is `null`).

`SetPointerHandler(IUIStage3DPointerHandler handler)` writes `runtimeHandler = handler` and `pointerHandler = handler as MonoBehaviour`; when `handler` is `null`, it also clears `localHandler`. Practical consequences:

- Passing a non-null handler (including a `MonoBehaviour`) replaces any `pointerHandler` reference assigned in the Inspector.
- Passing a plain C# object that does not derive from `MonoBehaviour` sets `pointerHandler` to `null` and routes events through `runtimeHandler`.
- Passing `null` clears `pointerHandler`, `runtimeHandler`, and `localHandler` together, silencing delivery. If the bridge is later disabled and re-enabled while both handler fields remain `null`, `OnEnable` re-caches `localHandler` from the GameObject again.

When the resolved handler is null, `eventData` or `panel` is null, or coordinate conversion via `TryGetNormalizedViewportPosition` fails, `Dispatch` returns without calling anything. Only events with a non-zero `screenDelta` also require `DisplayArea` to be non-null with positive `rect.width` and `rect.height` (for `NormalizedDelta` scaling); events with zero `screenDelta` skip that size check.

```mermaid
flowchart LR
    UGUI["UGUI EventSystem"] --> Bridge["UIEmbedded3DInputBridge"]
    Bridge -->|Six UGUI callbacks| Event["StagePointerEvent value"]
    Event -->|OnStagePointer in e| Handler["Single IUIStage3DPointerHandler"]
    Handler --> Router["Optional upper-layer router or gesture state machine"]
    Router -.->|Click or on demand| Hit["panel.TryRaycastStage"]
    Router -.->|Coordinate mapping| Pos["panel.TryGetNormalizedViewportPosition"]
```

`panel` on the bridge auto-resolves from a parent `UIEmbedded3DPanel` in `Awake`/`OnEnable` if left unassigned. `displayArea` falls back to `panel.DisplaySurface.rectTransform` when left unassigned. `NormalizedPosition` uses `eventCamera = eventData.pressEventCamera ?? eventData.enterEventCamera` when calling `panel.TryGetNormalizedViewportPosition`.

### UGUI callback mapping and phases

All bridge events pass `PointerId = eventData.pointerId` (preserving mouse IDs `-1` left, `-2` middle, `-3` right), `Button = eventData.button`, and `ScreenPosition = eventData.position`:

- `OnPointerDown`: `Phase = Down`, `ScreenDelta = Vector2.zero`, `ScrollDelta = Vector2.zero`.
- `OnPointerUp`: `Phase = Up`, `ScreenDelta = Vector2.zero`, `ScrollDelta = Vector2.zero`. Releasing after a drag emits `Up` only; the bridge does not emit `Cancel` on drag end or subscribe to `IEndDragHandler`.
- `OnPointerClick`: `Phase = Click`, `ScreenDelta = Vector2.zero`, `ScrollDelta = Vector2.zero` (UGUI applies its own click threshold rules).
- `OnDrag`: `Phase = Drag`, `ScreenDelta = eventData.delta`, `ScrollDelta = Vector2.zero` (dispatched only during a UGUI drag session).
- `OnScroll`: `Phase = Scroll`, `ScreenDelta = Vector2.zero`, `ScrollDelta = eventData.scrollDelta`.
- `OnPointerMove`: `Phase = Move`, `ScreenDelta = eventData.delta`, `ScrollDelta = Vector2.zero`. Pointer enter/exit notifications can also produce `Move` callbacks whose delta is `Vector2.zero`.

`Stage3DPointerPhase` is a plain non-flags enum with seven members: `Down = 0`, `Up = 1`, `Click = 2`, `Drag = 3`, `Scroll = 4`, `Cancel = 5`, `Move = 6`.

`Cancel` has no UGUI producer in the bridge. An upper-layer gesture state machine, focus-loss policy, or custom input source emits it by calling `handler.OnStagePointer(in cancelEvent)` to abort an in-progress gesture. Handlers should reset press flags, touch tracking, and timers on both `Up` and `Cancel`.

### StagePointerEvent fields and construction

`StagePointerEvent` is an immutable `readonly struct` (52 bytes) with eight read-only properties, no public fields, and one public constructor:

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

Properties and values:

- `PointerId` (`int`), `Button` (`PointerEventData.InputButton`), `Phase` (`Stage3DPointerPhase`): pointer identity, button, and phase.
- `NormalizedPosition` (`Vector2`): display surface UV position mapped through `uvRect` and clamped to `[0, 1]` when produced by the bridge.
- `NormalizedDelta` (`Vector2`): when produced by the bridge, `(screenDelta.x / displayArea.rect.width, screenDelta.y / displayArea.rect.height)` for non-zero `screenDelta`, otherwise `Vector2.zero`. Axes are scaled independently.
- `ScrollDelta` (`Vector2`): non-zero on `Scroll` from the bridge (or whatever a custom source passes).
- `ScreenPosition` (`Vector2`) and `ScreenDelta` (`Vector2`): screen pixel position and pixel displacement.

The constructor stores each argument unchanged. When you construct `StagePointerEvent` yourself (for example from a gamepad, touch, or test source), compute and pass `NormalizedDelta` explicitly in addition to `ScreenPosition` and `ScreenDelta`; the struct never derives `NormalizedDelta` from `ScreenDelta` or `NormalizedPosition`. If a downstream handler does not use pixel-space values, pass `Vector2.zero` for them explicitly rather than leaving them ambiguous.

### Same-frame Move and Drag, and delta choice

UGUI processes hover move before drag in the same frame and reuses `PointerEventData.delta`. While a button is held and the cursor moves inside the surface, handlers receive `Move` followed by `Drag` with the same displacement. The bridge forwards both without filtering. Choose one phase per responsibility: drag logic handles `Drag` (optionally gated by your own pressed flag or `Button`), and hover logic handles `Move` (optionally ignoring `Move` while pressed). Never add `Move` and `Drag` deltas together.

For geometric angles or pixel thresholds, use `ScreenDelta`/`ScreenPosition`. On a `320 x 180` surface, a true 45-degree screen drag of `(64, 64)` pixels gives `NormalizedDelta = (0.2, 0.35556)`, whose `Atan2` is about `60.64` degrees rather than `45`. Compute angles with `Mathf.Atan2(pointerEvent.ScreenDelta.y, pointerEvent.ScreenDelta.x) * Mathf.Rad2Deg` after checking `pointerEvent.ScreenDelta.sqrMagnitude` against your minimum movement threshold.

## Input integration patterns

All three patterns work with the package as shipped.

### Pattern 1: Inject a handler into the bridge

Assign a `MonoBehaviour` implementing `IUIStage3DPointerHandler` to `pointerHandler` in the Inspector, or call `SetPointerHandler` at runtime with any implementation (including plain C# objects).

The plain C# handler below rotates a target on left-button drag, consumes `Drag` only, applies a small pixel deadzone with `ScreenDelta`, and resets on `Up` or `Cancel`:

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

Inject and clear it from a screen controller:

```csharp
var handler = new StageOrbitHandler(stagePanel, modelRoot, 0.4f);
inputBridge.SetPointerHandler(handler);

// When closing the screen or destroying the model:
inputBridge.SetPointerHandler(null);
```

`SetPointerHandler(null)` stops bridge delivery to that handler immediately, but call `Release()` or unparent the model separately if you also want to free the model instance.

### Pattern 2: Route through an upper-layer compositor

The bridge sends each event to one handler only. When one surface needs hover tooltip, click selection, and drag camera logic at the same time, write a plain C# `IUIStage3DPointerHandler` router that holds fixed handler references (created once in the composition root, never allocated per callback) and applies your own priority or capture rule:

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

Give this router to the bridge via `SetPointerHandler(router)`. `modalOwnsPointer` captures a gesture on `Down` and always releases on `Up` or `Cancel`. For non-intercepting broadcast to several handlers, call each held handler's `OnStagePointer(in pointerEvent)` in a fixed order inside your own router.

### Pattern 3: Bypass the bridge

`UIEmbedded3DPanel` holds no reference to `UIEmbedded3DInputBridge` or `IUIStage3DPointerHandler`. You can skip the bridge entirely:

- Attach your own `MonoBehaviour` using your input stack directly (an external input package, gamepad or VR ray polling, or a pen/tablet device event stream). Read device-specific facts such as pen pressure or tilt directly from that source, use `panel.TryGetNormalizedViewportPosition` and `panel.TryRaycastStage` for stage queries, and call `panel.RequestRedraw()` after changing the model.
- To feed an existing `IUIStage3DPointerHandler` without UGUI (for example from gamepad focus movement, replay data, or automated tests), construct `StagePointerEvent` and call `handler.OnStagePointer(in e)` yourself. Supply both normalized values (`NormalizedPosition`, `NormalizedDelta`) and pixel-space values (`ScreenPosition`, `ScreenDelta`) consistently for the downstream handlers you use.

The example below turns screen coordinates into a raycast-verified stage click without a bridge:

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

## Upper-layer input responsibilities

When connecting an input framework or device API, keep dependencies one-way. A project-side adapter assembly references both the input package and `CycloneGames.UIFramework.Stage3D`, converts input state or actions into panel queries or `StagePointerEvent` calls, and keeps input package types out of `CycloneGames.UIFramework`. The Stage3D assembly never references an input package.

- Multi-touch: `PointerId` is provided on every event. Track active fingers in fixed-capacity buffers or dictionaries owned by your gesture handler, and clear them on `Up`, `Cancel`, and component disable.
- Composite gestures: double-click intervals, long-press durations, pinch ratios, swipe angle cones, and velocity thresholds belong in your handler's serialized fields or constructor options. Advance timers from your own update loop or monotonic clock, not inside the package.
- Keyboard modifiers (Shift, Ctrl, Alt): `StagePointerEvent` has no modifier field and the bridge never polls keyboard state. Define a small project-owned interface (for example an interface exposing boolean modifier-state properties) and inject its implementation from your composition root; the project-side implementation queries whichever input stack the host uses. Keep handler hot-path callbacks free of input-package type lookups and device singleton access.

## Sample reference implementation

The main package ships no rotation component. A compact reference implementation of `IUIStage3DPointerHandler` is provided in the Sample package only: `UIStage3DOrbitController` (`CycloneGames.UIFramework.Samples.StagePreview.UIStage3DOrbitController`, file `Samples/StagePreview/Scripts/Interaction/UIStage3DOrbitController.cs` in package `com.cyclone-games.ui-framework.sample`). It handles `Drag` (yaw scaled by `NormalizedDelta.x`) and `Click` (raycast via `TryRaycastStage` only when `rotateOnClickTarget` is enabled), ignores other phases by switch dispatch, and exposes `SetTarget(Transform)` for runtime model binding. See [Sample scenes guide](../../CycloneGames.UIFramework.Sample/Samples/README.md) to run it in `StagePreviewSample.unity`. Copy the pattern into your own assembly for production use rather than referencing the Sample assembly.
