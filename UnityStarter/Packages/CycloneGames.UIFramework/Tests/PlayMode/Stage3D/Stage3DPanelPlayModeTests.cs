using System;
using System.Collections;
using System.Collections.Generic;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.PlayMode
{
    public sealed class Stage3DPanelPlayModeTests
    {
        [UnityTest]
        public IEnumerator Panel_EngineLifecycle_ReleasesLeaseAndRenderTextureOnDestroy()
        {
            GameObject rootObject = null;
            UI3DStageConfig config = null;
            UI3DStagePool pool = null;
            try
            {
                rootObject = CreateRig(
                    "PlayModePanelLifecycle",
                    out UIEmbedded3DPanel panel,
                    out UI3DStageHost host,
                    out config);
                pool = host.Pool;

                Assert.That(
                    panel.Activate(),
                    Is.EqualTo(UI3DStageActivationStatus.Active));
                RenderTexture texture = panel.TargetTexture;
                Assert.That(texture, Is.Not.Null);
                Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));

                yield return null;
                Assert.That(panel.RefreshCount, Is.GreaterThanOrEqualTo(1));

                UnityEngine.Object.Destroy(panel.gameObject);
                yield return null;

                Assert.That(panel == null, Is.True);
                Assert.That(pool.ActiveLeaseCount, Is.Zero);
                Assert.That(texture == null, Is.True);
            }
            finally
            {
                if (rootObject != null)
                {
                    UnityEngine.Object.Destroy(rootObject);
                }

                if (config != null)
                {
                    UnityEngine.Object.Destroy(config);
                }

                if (pool != null && !pool.IsDisposed)
                {
                    pool.ReleaseAll();
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Panel_EngineBridgeDispatch_DoesNotRotateStageAndUnbindStopsDelivery()
        {
            GameObject rootObject = null;
            UI3DStageConfig config = null;
            UIEmbedded3DPanel panel = null;
            try
            {
                rootObject = CreateRig(
                    "PlayModeBridge",
                    out panel,
                    out UI3DStageHost host,
                    out config);
                UI3DStagePool pool = host.Pool;

                RawImage surface = panel.DisplaySurface;
                RectTransform area = surface.rectTransform;
                area.sizeDelta = new Vector2(200f, 100f);

                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "BridgeTargetCube";
                cube.transform.SetParent(panel.StageRoot, false);
                cube.transform.localPosition = new Vector3(0f, 0f, 5f);

                // Add handler before bridge so the engine OnEnable lifecycle caches the local interface.
                var recorder = surface.gameObject.AddComponent<RecordingHandlerBehaviour>();
                var bridge = surface.gameObject.AddComponent<UIEmbedded3DInputBridge>();
                var bridgeSo = new SerializedObject(bridge);
                bridgeSo.FindProperty("panel").objectReferenceValue = panel;
                bridgeSo.FindProperty("displayArea").objectReferenceValue = area;
                bridgeSo.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
                Assert.That(bridge.PointerHandler, Is.SameAs(recorder));

                yield return null;

                Quaternion stageBefore = panel.StageRoot.localRotation;
                Quaternion cubeBefore = cube.transform.localRotation;
                Vector2 centerPoint = RectTransformUtility.WorldToScreenPoint(
                    null,
                    area.TransformPoint(area.rect.center));

                var down = new PointerEventData(null)
                {
                    pointerId = -2,
                    button = PointerEventData.InputButton.Middle,
                    position = centerPoint,
                };
                Assert.That(ExecuteEvents.Execute(surface.gameObject, down, ExecuteEvents.pointerDownHandler), Is.True);

                var drag = new PointerEventData(null)
                {
                    pointerId = -2,
                    button = PointerEventData.InputButton.Middle,
                    position = centerPoint + new Vector2(50f, 0f),
                    delta = new Vector2(50f, 0f),
                };
                Assert.That(ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.dragHandler), Is.True);

                Assert.That(ExecuteEvents.Execute(surface.gameObject, new PointerEventData(null) { pointerId = -2, position = centerPoint + new Vector2(50f, 0f) }, ExecuteEvents.pointerUpHandler), Is.True);
                Assert.That(ExecuteEvents.Execute(surface.gameObject, new PointerEventData(null) { pointerId = -1, button = PointerEventData.InputButton.Left, position = centerPoint }, ExecuteEvents.pointerClickHandler), Is.True);
                Assert.That(ExecuteEvents.Execute(surface.gameObject, new PointerEventData(null) { pointerId = -1, position = centerPoint, scrollDelta = new Vector2(0f, 2f) }, ExecuteEvents.scrollHandler), Is.True);

                Assert.That(recorder.Events.Count, Is.EqualTo(5));
                Assert.That(recorder.Events[0].Phase, Is.EqualTo(Stage3DPointerPhase.Down));
                Assert.That(recorder.Events[0].PointerId, Is.EqualTo(-2));
                Assert.That(recorder.Events[0].Button, Is.EqualTo(PointerEventData.InputButton.Middle));
                Assert.That(recorder.Events[1].Phase, Is.EqualTo(Stage3DPointerPhase.Drag));
                Assert.That(recorder.Events[1].NormalizedDelta.x, Is.EqualTo(0.25f).Within(0.001f));
                Assert.That(recorder.Events[3].Phase, Is.EqualTo(Stage3DPointerPhase.Click));
                Assert.That(recorder.Events[4].Phase, Is.EqualTo(Stage3DPointerPhase.Scroll));
                Assert.That(recorder.Events[4].ScrollDelta.y, Is.EqualTo(2f).Within(0.001f));

                var move = new PointerEventData(null)
                {
                    pointerId = -7,
                    button = PointerEventData.InputButton.Right,
                    position = centerPoint + new Vector2(20f, 10f),
                    delta = new Vector2(20f, 10f),
                };
                Assert.That(ExecuteEvents.Execute(surface.gameObject, move, ExecuteEvents.pointerMoveHandler), Is.True);
                Assert.That(recorder.Events.Count, Is.EqualTo(6));
                Assert.That(recorder.Events[5].Phase, Is.EqualTo(Stage3DPointerPhase.Move));
                Assert.That(recorder.Events[5].PointerId, Is.EqualTo(-7));
                Assert.That(recorder.Events[5].Button, Is.EqualTo(PointerEventData.InputButton.Right));
                Assert.That(recorder.Events[5].ScreenDelta, Is.EqualTo(new Vector2(20f, 10f)));
                Assert.That(recorder.Events[5].NormalizedDelta.x, Is.EqualTo(0.1f).Within(0.001f));
                Assert.That(recorder.Events[5].NormalizedDelta.y, Is.EqualTo(0.1f).Within(0.001f));

                Assert.That(Quaternion.Angle(stageBefore, panel.StageRoot.localRotation), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(cubeBefore, cube.transform.localRotation), Is.LessThan(0.001f));
                Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));

                bridge.SetPointerHandler(null);
                Assert.That(ExecuteEvents.Execute(surface.gameObject, move, ExecuteEvents.pointerMoveHandler), Is.True);
                Assert.That(ExecuteEvents.Execute(surface.gameObject, new PointerEventData(null) { pointerId = -1, position = centerPoint }, ExecuteEvents.pointerClickHandler), Is.True);
                Assert.That(recorder.Events.Count, Is.EqualTo(6));
                Assert.That(Quaternion.Angle(stageBefore, panel.StageRoot.localRotation), Is.LessThan(0.001f));

                panel.Release();
                Assert.That(pool.ActiveLeaseCount, Is.Zero);
            }
            finally
            {
                if (panel != null)
                {
                    panel.Release();
                }

                if (rootObject != null)
                {
                    UnityEngine.Object.Destroy(rootObject);
                }

                if (config != null)
                {
                    UnityEngine.Object.Destroy(config);
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Panel_FrameLimitedRefresh_ThrottlesRendersAndHonorsPauseSuppression()
        {
            GameObject rootObject = null;
            UI3DStageConfig config = null;
            UIEmbedded3DPanel panel = null;
            try
            {
                rootObject = CreateRig(
                    "FrameLimitedPlayMode",
                    out panel,
                    out UI3DStageHost host,
                    out config);
                var configSerialized = new SerializedObject(config);
                configSerialized.FindProperty("refreshMode").intValue =
                    (int)UI3DStageRefreshMode.FrameLimited;
                configSerialized.FindProperty("refreshIntervalFrames").intValue = 4;
                configSerialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
                Assert.That(panel.RefreshMode, Is.EqualTo(UI3DStageRefreshMode.FrameLimited));

                yield return null;
                int throttledStart = panel.RefreshCount;
                for (int frame = 0; frame < 16; frame++)
                {
                    yield return null;
                }

                int throttledDelta = panel.RefreshCount - throttledStart;
                Assert.That(throttledDelta, Is.GreaterThanOrEqualTo(2));
                Assert.That(throttledDelta, Is.LessThanOrEqualTo(5));
                Assert.That(panel.RenderCamera.enabled, Is.False);

                configSerialized.Update();
                configSerialized.FindProperty("refreshMode").intValue =
                    (int)UI3DStageRefreshMode.Continuous;
                configSerialized.ApplyModifiedPropertiesWithoutUndo();

                yield return null;
                int continuousStart = panel.RefreshCount;
                for (int frame = 0; frame < 12; frame++)
                {
                    yield return null;
                }

                int continuousDelta = panel.RefreshCount - continuousStart;
                Assert.That(continuousDelta, Is.GreaterThanOrEqualTo(10));
                Assert.That(continuousDelta, Is.GreaterThan(throttledDelta));

                panel.SetPaused(true);
                yield return null;
                int pausedStart = panel.RefreshCount;
                yield return null;
                yield return null;
                Assert.That(panel.RefreshCount, Is.EqualTo(pausedStart));
                Assert.That(panel.RenderCamera.enabled, Is.False);

                panel.SetPaused(false);
                yield return null;
                yield return null;
                Assert.That(panel.RefreshCount, Is.GreaterThan(pausedStart));
                Assert.That(host.Pool.ActiveLeaseCount, Is.EqualTo(1));

                panel.Release();
                Assert.That(host.Pool.ActiveLeaseCount, Is.Zero);
            }
            finally
            {
                if (panel != null)
                {
                    panel.Release();
                }

                if (rootObject != null)
                {
                    UnityEngine.Object.Destroy(rootObject);
                }

                if (config != null)
                {
                    UnityEngine.Object.Destroy(config);
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Panel_QueuedDestroyOnEngineTeardown_CancelsPendingAndLeavesPoolClean()
        {
            GameObject rootA = null;
            GameObject rootB = null;
            UI3DStageConfig configA = null;
            UI3DStageConfig configB = null;
            UI3DStagePool pool = null;
            try
            {
                rootA = CreateRig(
                    "QueuedEngineA",
                    out UIEmbedded3DPanel panelA,
                    out UI3DStageHost hostA,
                    out configA);
                rootB = CreateRig(
                    "QueuedEngineB",
                    out UIEmbedded3DPanel panelB,
                    out UI3DStageHost hostB,
                    out configB);
                pool = hostA.Pool;

                var configSoA = new SerializedObject(configA);
                configSoA.FindProperty("maxActiveInstances").intValue = 1;
                configSoA.FindProperty("overflowPolicy").intValue =
                    (int)UI3DStageOverflowPolicy.Queue;
                configSoA.ApplyModifiedPropertiesWithoutUndo();

                // Pass shared poolOverride and set identical stageKey on both configs.
                var configSoB = new SerializedObject(configB);
                configSoB.FindProperty("stageId").stringValue =
                    configSoA.FindProperty("stageId").stringValue;
                configSoB.FindProperty("maxActiveInstances").intValue = 1;
                configSoB.FindProperty("overflowPolicy").intValue =
                    (int)UI3DStageOverflowPolicy.Queue;
                configSoB.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(panelA.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
                Assert.That(panelB.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
                Assert.That(pool.PendingCount, Is.EqualTo(1));
                Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));

                UnityEngine.Object.Destroy(panelB.gameObject);
                yield return null;

                Assert.That(panelB == null, Is.True);
                Assert.That(pool.PendingCount, Is.Zero,
                    "Engine OnDestroy on a queued panel must cancel its pool pending entry.");
                Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
                Assert.That(panelA.IsActive, Is.True);

                panelA.Release();
                Assert.That(pool.ActiveLeaseCount, Is.Zero);
                Assert.That(pool.GrantedFromQueueCount, Is.Zero);
            }
            finally
            {
                if (pool != null && !pool.IsDisposed)
                {
                    pool.ReleaseAll();
                }

                if (rootA != null)
                {
                    UnityEngine.Object.Destroy(rootA);
                }

                if (rootB != null)
                {
                    UnityEngine.Object.Destroy(rootB);
                }

                if (configA != null)
                {
                    UnityEngine.Object.Destroy(configA);
                }

                if (configB != null)
                {
                    UnityEngine.Object.Destroy(configB);
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Bridge_RaycastAllHitsDisplaySurfaceInPlayMode()
        {
            GameObject canvasObject = null;
            GameObject eventSystemObject = null;
            try
            {
                canvasObject = new GameObject("RaycastTestCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                var surfaceObject = new GameObject("RaycastSurface", typeof(RectTransform));
                surfaceObject.transform.SetParent(canvasObject.transform, false);
                RawImage surface = surfaceObject.AddComponent<RawImage>();
                surface.raycastTarget = true;
                surface.rectTransform.sizeDelta = new Vector2(320f, 180f);
                var bridge = surfaceObject.AddComponent<UIEmbedded3DInputBridge>();

                eventSystemObject = new GameObject("RaycastTestEventSystem", typeof(EventSystem));
                EventSystem eventSystem = eventSystemObject.GetComponent<EventSystem>();

                // Graphic.depth is assigned during the render pass; EditMode tests cannot observe a non-negative depth.
                yield return null;
                yield return null;

                Assert.That(surface.depth, Is.GreaterThanOrEqualTo(0));

                Vector2 centerScreen = RectTransformUtility.WorldToScreenPoint(
                    null,
                    surface.rectTransform.TransformPoint(surface.rectTransform.rect.center));
                var pointer = new PointerEventData(eventSystem) { position = centerScreen };
                var results = new List<RaycastResult>();
                eventSystem.RaycastAll(pointer, results);

                bool hitBridge = false;
                for (int index = 0; index < results.Count; index++)
                {
                    if (results[index].gameObject == bridge.gameObject)
                    {
                        hitBridge = true;
                        break;
                    }
                }

                Assert.That(hitBridge, Is.True, "The display surface must be reachable through the scene EventSystem raycasters.");
            }
            finally
            {
                if (eventSystemObject != null)
                {
                    UnityEngine.Object.Destroy(eventSystemObject);
                }

                if (canvasObject != null)
                {
                    UnityEngine.Object.Destroy(canvasObject);
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator HostDestroy_DisposesPoolAndDestroysTrackedTextures()
        {
            GameObject rootObject = null;
            UI3DStageConfig config = null;
            UI3DStagePool pool = null;
            try
            {
                rootObject = CreateRig(
                    "HostDisposePlayMode",
                    out UIEmbedded3DPanel panel,
                    out UI3DStageHost host,
                    out config);
                pool = host.Pool;

                Assert.That(panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
                RenderTexture activeTexture = panel.TargetTexture;
                Assert.That(activeTexture, Is.Not.Null);
                Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));

                yield return null;

                UnityEngine.Object.Destroy(host.gameObject);
                yield return null;

                Assert.That(host == null, Is.True);
                Assert.That(pool.IsDisposed, Is.True);
                Assert.That(pool.ActiveLeaseCount, Is.Zero);
                Assert.That(pool.IdleTextureCount, Is.Zero);
                Assert.That(pool.PendingCount, Is.Zero);
                Assert.That(activeTexture == null, Is.True);
                Assert.That(rootObject == null, Is.True);
            }
            finally
            {
                if (pool != null && !pool.IsDisposed)
                {
                    pool.ReleaseAll();
                }

                if (rootObject != null)
                {
                    UnityEngine.Object.Destroy(rootObject);
                }

                if (config != null)
                {
                    UnityEngine.Object.Destroy(config);
                }
            }

            yield return null;
        }

        private static GameObject CreateRig(
            string name,
            out UIEmbedded3DPanel panel,
            out UI3DStageHost host,
            out UI3DStageConfig config)
        {
            var rootObject = new GameObject(name);
            host = rootObject.AddComponent<UI3DStageHost>();

            var panelObject = new GameObject(name + "Panel");
            panelObject.transform.SetParent(rootObject.transform, false);

            var subCanvasObject = new GameObject("SubCanvas", typeof(RectTransform));
            subCanvasObject.transform.SetParent(panelObject.transform, false);
            Canvas subCanvas = subCanvasObject.AddComponent<Canvas>();

            var displayObject = new GameObject("Surface", typeof(RectTransform));
            displayObject.transform.SetParent(subCanvasObject.transform, false);
            RawImage display = displayObject.AddComponent<RawImage>();

            var stageRootObject = new GameObject("StageRoot");
            stageRootObject.transform.SetParent(panelObject.transform, false);

            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(stageRootObject.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;

            config = ScriptableObject.CreateInstance<UI3DStageConfig>();
            var configSerialized = new SerializedObject(config);
            configSerialized.FindProperty("stageId").stringValue =
                "play.stage." + Guid.NewGuid().ToString("N");
            SerializedProperty tier = configSerialized
                .FindProperty("textureTiers").GetArrayElementAtIndex(0);
            tier.FindPropertyRelative("width").intValue = 64;
            tier.FindPropertyRelative("height").intValue = 36;
            tier.FindPropertyRelative("depth").intValue = 16;
            configSerialized.ApplyModifiedPropertiesWithoutUndo();

            panel = panelObject.AddComponent<UIEmbedded3DPanel>();
            var serialized = new SerializedObject(panel);
            serialized.FindProperty("subCanvas").objectReferenceValue = subCanvas;
            serialized.FindProperty("displaySurface").objectReferenceValue = display;
            serialized.FindProperty("renderCamera").objectReferenceValue = camera;
            serialized.FindProperty("stageRoot").objectReferenceValue = stageRootObject.transform;
            serialized.FindProperty("stageConfig").objectReferenceValue = config;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rootObject;
        }

        private sealed class RecordingHandlerBehaviour : MonoBehaviour, IUIStage3DPointerHandler
        {
            public readonly List<StagePointerEvent> Events = new List<StagePointerEvent>();

            public void OnStagePointer(in StagePointerEvent pointerEvent)
            {
                Events.Add(pointerEvent);
            }
        }
    }
}
