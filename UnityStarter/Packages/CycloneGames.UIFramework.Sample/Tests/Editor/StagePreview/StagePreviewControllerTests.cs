using System.Collections.Generic;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples.StagePreview;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class StagePreviewControllerTests
    {
        [Test]
        public void Controller_ActivatesOwnedModelBindsOrbitAndReleasesIdempotently()
        {
            Scene scene = OpenPreviewScene(out StagePreviewSampleController controller);
            try
            {
                UIEmbedded3DPanel panel = controller.Panel;
                UI3DStageHost host = controller.StageHost;
                Assert.IsNotNull(panel);
                Assert.IsNotNull(host);
                Assert.IsFalse(controller.IsReady);
                Assert.IsNull(panel.TargetTexture);

                UI3DStageActivationStatus status = controller.Activate();
                Assert.AreEqual(
                    UI3DStageActivationStatus.Active,
                    status,
                    panel.LastFailureReason);
                Assert.IsTrue(controller.IsReady);
                Assert.IsTrue(panel.IsActive);
                Assert.IsNotNull(panel.TargetTexture);
                Assert.AreEqual(panel.TextureWidth, panel.TargetTexture.width);
                Assert.AreEqual(panel.TextureHeight, panel.TargetTexture.height);
                Assert.AreSame(panel.TargetTexture, panel.DisplaySurface.texture);
                Assert.AreSame(panel.TargetTexture, panel.RenderCamera.targetTexture);
                Assert.IsNotNull(panel.OwnedModelInstance);
                Assert.AreEqual(
                    panel.OwnedModelInstance.transform,
                    controller.OrbitController.Target);
                Assert.AreSame(controller.OrbitController, controller.InputBridge.PointerHandler);
                Assert.AreEqual(1, host.Pool.ActiveLeaseCount);

                GameObject firstOwnedModel = panel.OwnedModelInstance;
                Assert.AreEqual(UI3DStageActivationStatus.Active, controller.Activate());
                Assert.AreSame(firstOwnedModel, panel.OwnedModelInstance);

                controller.Release();
                Assert.IsFalse(controller.IsReady);
                Assert.IsFalse(panel.IsActive);
                Assert.IsNull(panel.TargetTexture);
                Assert.IsNull(panel.RenderCamera.targetTexture);
                Assert.IsNull(panel.DisplaySurface.texture);
                Assert.IsNull(panel.OwnedModelInstance);
                Assert.IsNull(controller.OrbitController.Target);
                Assert.AreEqual(0, host.Pool.ActiveLeaseCount);

                controller.Release();
                Assert.IsFalse(panel.IsActive);
            }
            finally
            {
                CloseScene(scene, controller);
            }
        }

        [Test]
        public void Controller_VisibilityPauseRaycastAndBridgePointerDriveSampleOrbit()
        {
            Scene scene = OpenPreviewScene(out StagePreviewSampleController controller);
            try
            {
                Assert.AreEqual(UI3DStageActivationStatus.Active, controller.Activate());
                UIEmbedded3DPanel panel = controller.Panel;
                UIEmbedded3DInputBridge bridge = controller.InputBridge;
                Transform model = panel.OwnedModelInstance.transform;

                controller.SetHostVisible(false);
                Assert.IsFalse(panel.IsHostVisible);
                Assert.IsFalse(panel.RenderCamera.enabled);
                controller.SetHostVisible(true);
                Assert.IsTrue(panel.IsHostVisible);

                controller.SetPaused(true);
                Assert.IsTrue(panel.IsPaused);
                Assert.IsFalse(panel.RenderCamera.enabled);
                controller.SetPaused(false);
                Assert.IsFalse(panel.IsPaused);

                Assert.IsTrue(
                    panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit hit),
                    "Center ray should hit the spawned StagePreviewVisual collider.");
                Assert.IsTrue(hit.transform.IsChildOf(panel.StageRoot));

                Canvas.ForceUpdateCanvases();
                RectTransform area = panel.DisplaySurface.rectTransform;
                Assert.Greater(area.rect.width, 0f);

                Quaternion modelBefore = model.localRotation;
                Quaternion rootBefore = panel.StageRoot.localRotation;
                int redrawBefore = panel.RedrawRequestCount;
                bridge.OnDrag(new PointerEventData(null)
                {
                    pointerId = -1,
                    button = PointerEventData.InputButton.Left,
                    position = ScreenAt(area, 0.5f, 0.5f),
                    delta = new Vector2(20f, 0f),
                });

                Assert.Greater(
                    Quaternion.Angle(modelBefore, model.localRotation),
                    1f,
                    "Drag through bridge and Orbit must rotate the bound model.");
                Assert.Less(
                    Quaternion.Angle(rootBefore, panel.StageRoot.localRotation),
                    0.001f,
                    "Sample interaction must not rotate the stage root.");
                Assert.Greater(panel.RedrawRequestCount, redrawBefore);

                controller.RequestRedraw();
                Assert.GreaterOrEqual(panel.RedrawRequestCount, redrawBefore + 2);
            }
            finally
            {
                CloseScene(scene, controller);
            }
        }

        [Test]
        public void Controller_MissingPanelOrConfigFailsWithoutLeaksAndRecoversAfterFix()
        {
            Scene scene = OpenPreviewScene(out StagePreviewSampleController controller);
            try
            {
                UIEmbedded3DPanel panel = controller.Panel;
                UI3DStageHost host = controller.StageHost;
                int initialLeases = host.Pool.ActiveLeaseCount;

                SerializedObject controllerSo = new SerializedObject(controller);
                SerializedProperty panelProp = controllerSo.FindProperty("panel");
                UnityEngine.Object savedPanel = panelProp.objectReferenceValue;
                panelProp.objectReferenceValue = null;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

                var logWriter = new RecordingSampleLogWriter();
                ILogWriter previousWriter = LogRuntime.Writer;
                SerializedObject panelSo = new SerializedObject(panel);
                try
                {
                    Assert.IsTrue(LogRuntime.TryReplaceWriter(previousWriter, logWriter));
                    Assert.AreEqual(UI3DStageActivationStatus.Failed, controller.Activate());
                    Assert.IsFalse(controller.IsReady);
                    controller.Release();

                    controllerSo.FindProperty("panel").objectReferenceValue = savedPanel;
                    controllerSo.ApplyModifiedPropertiesWithoutUndo();

                    panelSo.FindProperty("stageConfig").objectReferenceValue = null;
                    panelSo.ApplyModifiedPropertiesWithoutUndo();
                    Assert.AreEqual(UI3DStageActivationStatus.Failed, panel.Activate());
                    Assert.IsFalse(panel.IsActive);
                }
                finally
                {
                    LogRuntime.TryReplaceWriter(logWriter, previousWriter);
                }

                Assert.AreEqual(2, logWriter.Errors.Count);
                Assert.AreEqual(LogSeverity.Error, logWriter.Errors[0].Severity);
                Assert.AreEqual(
                    "StagePreviewSampleController requires a UIEmbedded3DPanel reference.",
                    logWriter.Errors[0].Message);
                Assert.AreEqual("CycloneGames.UIFramework", logWriter.Errors[0].Category);
                Assert.AreEqual(LogSeverity.Error, logWriter.Errors[1].Severity);
                Assert.AreEqual(
                    "UIEmbedded3DPanel requires a valid UI3DStageConfig.",
                    logWriter.Errors[1].Message);
                Assert.AreEqual("CycloneGames.UIFramework.Stage3D", logWriter.Errors[1].Category);
                Assert.IsNull(panel.TargetTexture);
                Assert.AreEqual(initialLeases, host.Pool.ActiveLeaseCount);

                UI3DStageConfig config = AssetDatabase.LoadAssetAtPath<UI3DStageConfig>(
                    SampleTestPaths.ResolvePackageRoot()
                    + "/Samples/StagePreview/Config/StagePreviewStageConfig.asset");
                panelSo.FindProperty("stageConfig").objectReferenceValue = config;
                panelSo.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual(UI3DStageActivationStatus.Active, controller.Activate());
                Assert.IsTrue(controller.IsReady);
            }
            finally
            {
                CloseScene(scene, controller);
            }
        }

        private static Scene OpenPreviewScene(out StagePreviewSampleController controller)
        {
            Scene scene = EditorSceneManager.OpenScene(
                SampleTestPaths.ResolvePackageRoot()
                + "/Samples/StagePreview/Scenes/StagePreviewSample.unity",
                OpenSceneMode.Additive);
            controller = SampleTestPaths.FindSceneComponent<StagePreviewSampleController>(scene);
            Assert.IsNotNull(controller);
            return scene;
        }

        private static void CloseScene(Scene scene, StagePreviewSampleController controller)
        {
            if (controller != null)
            {
                controller.Release();
            }

            if (scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Vector2 ScreenAt(RectTransform area, float u, float v)
        {
            Rect rect = area.rect;
            Vector2 local = new Vector2(
                rect.xMin + rect.width * u,
                rect.yMin + rect.height * v);
            return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
        }
        private sealed class RecordingSampleLogWriter : ILogWriter
        {
            public readonly List<Entry> Errors = new List<Entry>();

            public bool IsEnabled(LogSeverity severity, string category)
            {
                return true;
            }

            public void Write(
                LogSeverity severity,
                string category,
                string message,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Errors.Add(new Entry { Severity = severity, Category = category, Message = message });
            }

            public void Write(
                LogSeverity severity,
                string category,
                System.Action<System.Text.StringBuilder> messageBuilder,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                var builder = new System.Text.StringBuilder();
                messageBuilder(builder);
                Write(severity, category, builder.ToString(), filePath, lineNumber, memberName);
            }

            public void Write<TState>(
                LogSeverity severity,
                string category,
                TState state,
                System.Action<TState, System.Text.StringBuilder> messageBuilder,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                var builder = new System.Text.StringBuilder();
                messageBuilder(state, builder);
                Write(severity, category, builder.ToString(), filePath, lineNumber, memberName);
            }

            public void WriteException(
                LogSeverity severity,
                string category,
                System.Exception exception,
                string message = null,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Write(severity, category, message, filePath, lineNumber, memberName);
            }

            public struct Entry
            {
                public LogSeverity Severity;
                public string Category;
                public string Message;
            }
        }
    }
}
