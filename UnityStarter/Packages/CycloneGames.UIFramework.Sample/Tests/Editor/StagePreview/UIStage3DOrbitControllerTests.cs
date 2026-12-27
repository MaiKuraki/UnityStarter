using System.Collections.Generic;
using System.Reflection;
using CycloneGames.UIFramework.Samples.StagePreview;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class UIStage3DOrbitControllerTests
    {
        private readonly List<UnityEngine.Object> cleanupObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = cleanupObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object target = cleanupObjects[index];
                if (target != null)
                {
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }

            cleanupObjects.Clear();
        }

        [Test]
        public void Orbit_BelongsToSampleAssemblyWithoutStageAssemblyBackReference()
        {
            Assert.That(
                typeof(UIStage3DOrbitController).Namespace,
                Is.EqualTo("CycloneGames.UIFramework.Samples.StagePreview"));
            Assert.That(
                typeof(UIStage3DOrbitController).Assembly.GetName().Name,
                Is.EqualTo("CycloneGames.UIFramework.Samples"));
            Assert.That(
                typeof(IUIStage3DPointerHandler).IsAssignableFrom(
                    typeof(UIStage3DOrbitController)),
                Is.True);

            AssemblyName[] stageReferences =
                typeof(UIEmbedded3DPanel).Assembly.GetReferencedAssemblies();
            for (int index = 0; index < stageReferences.Length; index++)
            {
                StringAssert.DoesNotStartWith(
                    "CycloneGames.UIFramework.Samples",
                    stageReferences[index].Name);
            }
        }

        [Test]
        public void Drag_RotatesOnlyExplicitTargetAndRequestsDirtyRedraw()
        {
            Rig rig = CreateRig("OrbitDrag", UI3DStageRefreshMode.DirtyFrame);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            Transform target = CreateCube("ExplicitTarget", rig.Panel.StageRoot, new Vector3(2f, 0f, 5f)).transform;
            Transform bystander = CreateCube("Bystander", rig.Panel.StageRoot, new Vector3(-2f, 0f, 5f)).transform;
            UIStage3DOrbitController orbit = rig.Panel.gameObject.AddComponent<UIStage3DOrbitController>();
            Assert.That(orbit.DragDegreesPerUnit, Is.EqualTo(180f));
            Assert.That(orbit.RotateOnClickTarget, Is.False);
            Assert.That(orbit.ClickRotationDegrees, Is.EqualTo(45f));
            Assert.That(orbit.Target, Is.Null);

            SetReference(orbit, "panel", rig.Panel);
            SetReference(orbit, "target", target);
            Assert.That(orbit.Target, Is.SameAs(target));

            Quaternion targetBefore = target.localRotation;
            Quaternion bystanderBefore = bystander.localRotation;
            Quaternion rootBefore = rig.Panel.StageRoot.localRotation;
            int redrawBefore = rig.Panel.RedrawRequestCount;

            orbit.OnStagePointer(new StagePointerEvent(
                7,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Drag,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                new Vector2(100f, 50f),
                new Vector2(50f, 0f)));

            Assert.That(
                Quaternion.Angle(targetBefore, target.localRotation),
                Is.EqualTo(90f).Within(0.1f));
            Assert.That(
                Quaternion.Angle(bystanderBefore, bystander.localRotation),
                Is.LessThan(0.001f));
            Assert.That(
                Quaternion.Angle(rootBefore, rig.Panel.StageRoot.localRotation),
                Is.LessThan(0.001f));
            Assert.That(rig.Panel.RedrawRequestCount, Is.EqualTo(redrawBefore + 1));

            Quaternion afterDrag = target.localRotation;
            orbit.OnStagePointer(CreateEvent(Stage3DPointerPhase.Down));
            orbit.OnStagePointer(CreateEvent(Stage3DPointerPhase.Up));
            orbit.OnStagePointer(CreateEvent(Stage3DPointerPhase.Scroll));
            Assert.That(Quaternion.Angle(afterDrag, target.localRotation), Is.LessThan(0.001f));
        }

        [Test]
        public void Click_RotatesOnlyWhenOptedInAndStageRaycastHits()
        {
            Rig rig = CreateRig("OrbitClick", UI3DStageRefreshMode.Continuous);
            rig.Panel.RenderCamera.cullingMask = 1 << 8;
            GameObject cube = CreateCube(
                "ClickCube",
                rig.Panel.StageRoot,
                new Vector3(0f, 0f, 5f),
                8);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            UIStage3DOrbitController orbit = rig.Panel.gameObject.AddComponent<UIStage3DOrbitController>();
            SetReference(orbit, "panel", rig.Panel);
            SetReference(orbit, "target", cube.transform);

            Quaternion before = cube.transform.localRotation;
            orbit.OnStagePointer(new StagePointerEvent(
                -1,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Click,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(50f, 50f),
                Vector2.zero));
            Assert.That(Quaternion.Angle(before, cube.transform.localRotation), Is.LessThan(0.001f));

            SetBool(orbit, "rotateOnClickTarget", true);
            SetFloat(orbit, "clickRotationDegrees", 30f);
            orbit.OnStagePointer(new StagePointerEvent(
                -1,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Click,
                new Vector2(0.02f, 0.98f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(2f, 98f),
                Vector2.zero));
            Assert.That(
                Quaternion.Angle(before, cube.transform.localRotation),
                Is.LessThan(0.001f),
                "Click that misses the stage must not rotate the target.");

            orbit.OnStagePointer(new StagePointerEvent(
                -1,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Click,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(50f, 50f),
                Vector2.zero));
            Assert.That(
                Quaternion.Angle(before, cube.transform.localRotation),
                Is.EqualTo(30f).Within(0.1f));

            orbit.enabled = false;
            Quaternion disabledBefore = cube.transform.localRotation;
            orbit.OnStagePointer(new StagePointerEvent(
                -1,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Drag,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.25f, 0f),
                Vector2.zero,
                new Vector2(50f, 50f),
                new Vector2(25f, 0f)));
            Assert.That(
                Quaternion.Angle(disabledBefore, cube.transform.localRotation),
                Is.LessThan(0.001f));
        }

        [Test]
        public void BridgeAndOrbit_IntegrateThroughInterfaceWithoutNullTargetFallback()
        {
            Rig rig = CreateRig("OrbitBridge", UI3DStageRefreshMode.Continuous);
            GameObject targetObject = CreateCube("BridgeTarget", rig.Panel.StageRoot, new Vector3(0f, 0f, 5f));
            Transform target = targetObject.transform;

            UIStage3DOrbitController orbit = rig.Panel.gameObject.AddComponent<UIStage3DOrbitController>();
            SetReference(orbit, "panel", rig.Panel);

            RawImage surface = rig.Panel.DisplaySurface;
            RectTransform area = surface.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            Canvas.ForceUpdateCanvases();

            var bridge = surface.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetReference(bridge, "panel", rig.Panel);
            SetReference(bridge, "displayArea", area);

            Quaternion rootBefore = rig.Panel.StageRoot.localRotation;
            bridge.OnDrag(new PointerEventData(null)
            {
                pointerId = -1,
                button = PointerEventData.InputButton.Left,
                position = ScreenAt(area, 0.5f),
                delta = new Vector2(50f, 0f),
            });
            Assert.That(
                Quaternion.Angle(rootBefore, rig.Panel.StageRoot.localRotation),
                Is.LessThan(0.001f),
                "Null explicit target must not fall back to rotating StageRoot.");

            SetReference(orbit, "target", target);
            bridge.SetPointerHandler(orbit);
            Assert.That(bridge.PointerHandler, Is.SameAs(orbit));

            Quaternion targetBefore = target.localRotation;
            bridge.OnDrag(new PointerEventData(null)
            {
                pointerId = -1,
                button = PointerEventData.InputButton.Left,
                position = ScreenAt(area, 0.5f),
                delta = new Vector2(50f, 0f),
            });
            Assert.That(
                Quaternion.Angle(targetBefore, target.localRotation),
                Is.EqualTo(45f).Within(0.1f),
                "50px delta on a 200px-wide surface is 0.25 normalized units -> 45 degrees.");

            bridge.SetPointerHandler(null);
            Quaternion unboundBefore = target.localRotation;
            bridge.OnDrag(new PointerEventData(null)
            {
                pointerId = -1,
                position = ScreenAt(area, 0.5f),
                delta = new Vector2(50f, 0f),
            });
            Assert.That(Quaternion.Angle(unboundBefore, target.localRotation), Is.LessThan(0.001f));
        }

        [Test]
        public void MoveThroughBridge_DoesNotRotateTargetOrStageRootOrRequestRedraw()
        {
            Rig rig = CreateRig("OrbitIgnoreMove", UI3DStageRefreshMode.DirtyFrame);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            Transform target = CreateCube("MoveTarget", rig.Panel.StageRoot, new Vector3(0f, 0f, 5f)).transform;
            UIStage3DOrbitController orbit = rig.Panel.gameObject.AddComponent<UIStage3DOrbitController>();
            SetReference(orbit, "panel", rig.Panel);
            SetReference(orbit, "target", target);

            RawImage surface = rig.Panel.DisplaySurface;
            RectTransform area = surface.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            Canvas.ForceUpdateCanvases();

            var bridge = surface.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetReference(bridge, "panel", rig.Panel);
            SetReference(bridge, "displayArea", area);
            bridge.SetPointerHandler(orbit);

            bridge.OnDrag(new PointerEventData(null)
            {
                pointerId = -1,
                button = PointerEventData.InputButton.Left,
                position = ScreenAt(area, 0.5f),
                delta = new Vector2(50f, 0f),
            });

            Quaternion afterDragTarget = target.localRotation;
            Quaternion rootBefore = rig.Panel.StageRoot.localRotation;
            int redrawAfterDrag = rig.Panel.RedrawRequestCount;
            Assert.That(Quaternion.Angle(target.localRotation, Quaternion.identity), Is.GreaterThan(1f));
            Assert.That(redrawAfterDrag, Is.GreaterThan(0));

            bridge.OnPointerMove(new PointerEventData(null)
            {
                pointerId = -1,
                button = PointerEventData.InputButton.Left,
                position = ScreenAt(area, 0.6f),
                delta = new Vector2(80f, 30f),
            });

            Assert.That(Quaternion.Angle(afterDragTarget, target.localRotation), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(rootBefore, rig.Panel.StageRoot.localRotation), Is.LessThan(0.001f));
            Assert.That(rig.Panel.RedrawRequestCount, Is.EqualTo(redrawAfterDrag));

            rig.Panel.Release();
        }

        private Rig CreateRig(string name, UI3DStageRefreshMode refreshMode)
        {
            var rootObject = new GameObject(name + "Root");
            cleanupObjects.Add(rootObject);
            UI3DStageHost host = rootObject.AddComponent<UI3DStageHost>();

            var panelObject = new GameObject(name + "Panel");
            panelObject.transform.SetParent(rootObject.transform, false);

            var subCanvasObject = new GameObject("SubCanvas", typeof(RectTransform));
            subCanvasObject.transform.SetParent(panelObject.transform, false);
            Canvas subCanvas = subCanvasObject.AddComponent<Canvas>();

            var displayObject = new GameObject("Surface", typeof(RectTransform));
            displayObject.transform.SetParent(subCanvasObject.transform, false);
            RawImage display = displayObject.AddComponent<RawImage>();
            display.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            display.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            display.rectTransform.sizeDelta = new Vector2(200f, 100f);

            var stageRootObject = new GameObject("StageRoot");
            stageRootObject.transform.SetParent(panelObject.transform, false);

            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(stageRootObject.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;

            UI3DStageConfig config = ScriptableObject.CreateInstance<UI3DStageConfig>();
            cleanupObjects.Add(config);
            var configSo = new SerializedObject(config);
            configSo.FindProperty("stageId").stringValue = "sample.orbit." + name.ToLowerInvariant();
            SerializedProperty tier = configSo.FindProperty("textureTiers").GetArrayElementAtIndex(0);
            tier.FindPropertyRelative("width").intValue = 64;
            tier.FindPropertyRelative("height").intValue = 36;
            tier.FindPropertyRelative("depth").intValue = 16;
            configSo.ApplyModifiedPropertiesWithoutUndo();
            SetField(config, "refreshMode", refreshMode);

            UIEmbedded3DPanel panel = panelObject.AddComponent<UIEmbedded3DPanel>();
            var panelSo = new SerializedObject(panel);
            panelSo.FindProperty("subCanvas").objectReferenceValue = subCanvas;
            panelSo.FindProperty("displaySurface").objectReferenceValue = display;
            panelSo.FindProperty("renderCamera").objectReferenceValue = camera;
            panelSo.FindProperty("stageRoot").objectReferenceValue = stageRootObject.transform;
            panelSo.FindProperty("stageConfig").objectReferenceValue = config;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            return new Rig
            {
                Host = host,
                Config = config,
                Panel = panel,
            };
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 localPosition, int layer = 0)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.layer = layer;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            return cube;
        }

        private static Vector2 ScreenAt(RectTransform area, float u)
        {
            Rect rect = area.rect;
            Vector2 local = new Vector2(rect.xMin + rect.width * u, rect.center.y);
            return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
        }

        private static StagePointerEvent CreateEvent(Stage3DPointerPhase phase)
        {
            return new StagePointerEvent(
                1,
                PointerEventData.InputButton.Left,
                phase,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(50f, 50f),
                Vector2.zero);
        }

        private static void SetReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(UnityEngine.Object target, string propertyName, bool value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(UnityEngine.Object target, string propertyName, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetField(
            UnityEngine.Object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private sealed class Rig
        {
            public UI3DStageHost Host;
            public UI3DStageConfig Config;
            public UIEmbedded3DPanel Panel;
        }
    }
}
