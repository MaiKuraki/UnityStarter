using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Stage3D;
using CycloneGames.UnityObjectIdentity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UIEmbedded3DPanelComponentTests
    {
        // Top-level Stage3D script count plus the package-local UnityObjectId compatibility shim.
        private const int ExpectedStage3DTopLevelScriptCount = 16;

        private readonly List<UnityEngine.Object> cleanupObjects =
            new List<UnityEngine.Object>();
        private readonly List<UI3DStagePool> cleanupPools =
            new List<UI3DStagePool>();
        private readonly List<UIEmbedded3DPanel> trackedPanels =
            new List<UIEmbedded3DPanel>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < trackedPanels.Count; index++)
            {
                if (trackedPanels[index] != null)
                {
                    trackedPanels[index].Release();
                }
            }

            trackedPanels.Clear();
            for (int index = cleanupObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object target = cleanupObjects[index];
                if (target != null)
                {
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }

            cleanupObjects.Clear();

            for (int index = 0; index < cleanupPools.Count; index++)
            {
                UI3DStagePool pool = cleanupPools[index];
                if (pool != null && !pool.IsDisposed)
                {
                    pool.ReleaseAll();
                }
            }

            cleanupPools.Clear();
        }

        [Test]
        public void Stage3DScripts_LiveInStage3DAssemblyAndKeepOriginalGuids()
        {
            System.Reflection.Assembly stageAssembly = typeof(UI3DStageConfig).Assembly;
            Assert.That(
                stageAssembly.GetName().Name,
                Is.EqualTo("CycloneGames.UIFramework.Stage3D"));
            Assert.That(typeof(UIEmbedded3DPanel).Assembly, Is.SameAs(stageAssembly));
            Assert.That(typeof(UIEmbedded3DInputBridge).Assembly, Is.SameAs(stageAssembly));
            Assert.That(typeof(IUIStage3DPointerHandler).Assembly, Is.SameAs(stageAssembly));
            Assert.That(typeof(StagePointerEvent).Assembly, Is.SameAs(stageAssembly));
            Assert.That(typeof(Stage3DPointerPhase).Assembly, Is.SameAs(stageAssembly));
            Assert.That(
                typeof(UIEmbedded3DPanel).Namespace,
                Is.EqualTo("CycloneGames.UIFramework.Stage3D"));
            Assert.That(
                typeof(UIEmbedded3DInputBridge).Namespace,
                Is.EqualTo("CycloneGames.UIFramework.Stage3D"));

            foreach (Type exportedType in stageAssembly.GetExportedTypes())
            {
                Assert.That(exportedType.Namespace, Is.Not.Null);
                StringAssert.StartsWith("CycloneGames.UIFramework.Stage3D", exportedType.Namespace);
            }

            string asmdefPath = CompilationPipeline
                .GetAssemblyDefinitionFilePathFromAssemblyName(
                    "CycloneGames.UIFramework.Stage3D")
                .Replace('\\', '/');
            string asmdefText = File.ReadAllText(asmdefPath);
            System.Text.RegularExpressions.Match referencesMatch =
                System.Text.RegularExpressions.Regex.Match(
                    asmdefText,
                    "\"references\"[ \\t\\r\\n]*:[ \\t\\r\\n]*\\[(?<body>[^\\]]*)\\]");
            Assert.That(referencesMatch.Success, Is.True);
            var stageReferences = new List<string>();
            foreach (System.Text.RegularExpressions.Match item in System.Text.RegularExpressions.Regex.Matches(
                referencesMatch.Groups["body"].Value,
                "\"([^\"]+)\""))
            {
                stageReferences.Add(item.Groups[1].Value);
            }

            CollectionAssert.AreEquivalent(
                new[] { "UniTask", "UnityEngine.UI", "CycloneGames.Logging.Core" },
                stageReferences);

            string stageDir = asmdefPath.Substring(0, asmdefPath.LastIndexOf('/'));
            Assert.That(
                Directory.GetFiles(stageDir, "*.cs", SearchOption.TopDirectoryOnly),
                Has.Length.EqualTo(ExpectedStage3DTopLevelScriptCount));
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/UIEmbedded3DPanel.cs"),
                Is.EqualTo("21b8c2df857925148bf72efb5b9aa24f"));
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/UIEmbedded3DInputBridge.cs"),
                Is.EqualTo("cfce9de4cd680c44f82d3eb881768e61"));
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/StagePointerEvent.cs"),
                Is.EqualTo("cdf8c63d10a94d6ea1ce97021d91ebc5"));
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/Stage3DPointerPhase.cs"),
                Is.EqualTo("3819ae4a1f4d44dc844999435e90e006"));
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/IUIStage3DPointerHandler.cs"),
                Is.Not.Empty);
            Assert.That(
                typeof(UnityObjectId).Assembly,
                Is.SameAs(stageAssembly));
            Assert.That(typeof(UnityObjectId).IsPublic, Is.False);
            Assert.That(
                AssetDatabase.AssetPathToGUID(stageDir + "/UnityEngineIdentityShim.cs"),
                Is.Not.Empty);

            TestRig rig = CreateRig("SerializedFieldsCheck", 1);
            var serialized = new SerializedObject(rig.Panel);
            var topLevelFields = new List<string>();
            SerializedProperty iterator = serialized.GetIterator();
            bool descend = true;
            while (iterator.NextVisible(descend))
            {
                descend = false;
                if (iterator.propertyPath != "m_Script" && !iterator.propertyPath.Contains("."))
                {
                    topLevelFields.Add(iterator.propertyPath);
                }
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "subCanvas", "displaySurface", "renderCamera", "stageRoot", "renderLayer",
                    "stageConfig", "keyLight", "stageVolumeBehaviour", "stageHost", "preferredTierIndex",
                },
                topLevelFields);
            Assert.That(rig.Panel.RenderLayer, Is.EqualTo(-1));
            Assert.That(
                typeof(IDragHandler).IsAssignableFrom(typeof(UIEmbedded3DInputBridge)),
                Is.True);
            Assert.That(
                typeof(IScrollHandler).IsAssignableFrom(typeof(UIEmbedded3DInputBridge)),
                Is.True);
        }

        [Test]
        public void ActivateAndRelease_ManageRenderTextureLifecycleAndPoolLease()
        {
            TestRig rig = CreateRig("Lifecycle", 2, 1);
            UI3DStageHost host = rig.Host;
            Assert.That(rig.Panel.IsActive, Is.False);
            Assert.That(rig.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Inactive));
            Assert.That(rig.Panel.TargetTexture, Is.Null);
            Assert.That(rig.Panel.TextureWidth, Is.EqualTo(128));
            Assert.That(rig.Panel.TextureHeight, Is.EqualTo(72));
            Assert.That(rig.Panel.TextureDepth, Is.EqualTo(24));

            Assert.That(
                rig.Panel.Activate(),
                Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.IsActive, Is.True);
            Assert.That(rig.Panel.StageHost, Is.SameAs(host));
            Assert.That(rig.Panel.StagePool, Is.SameAs(host.Pool));
            Assert.That(host.Pool.ActiveLeaseCount, Is.EqualTo(1));
            RenderTexture texture = rig.Panel.TargetTexture;
            Assert.That(texture, Is.Not.Null);
            Assert.That(texture.IsCreated(), Is.True);
            Assert.That(texture.width, Is.EqualTo(128));
            Assert.That(texture.height, Is.EqualTo(72));
            Assert.That(rig.Panel.RenderCamera.targetTexture, Is.SameAs(texture));
            Assert.That(rig.Panel.DisplaySurface.texture, Is.SameAs(texture));
            Assert.That(rig.Panel.RenderCamera.enabled, Is.True);
            Assert.That(rig.Panel.IsPaused, Is.False);

            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.TargetTexture, Is.SameAs(texture));
            Assert.That(host.Pool.ActiveLeaseCount, Is.EqualTo(1));

            rig.Panel.Release();
            Assert.That(rig.Panel.IsActive, Is.False);
            Assert.That(rig.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Inactive));
            Assert.That(rig.Panel.TargetTexture, Is.Null);
            Assert.That(rig.Panel.RenderCamera.targetTexture, Is.Null);
            Assert.That(rig.Panel.RenderCamera.enabled, Is.False);
            Assert.That(rig.Panel.DisplaySurface.texture, Is.Null);
            Assert.That(host.Pool.ActiveLeaseCount, Is.Zero);
            Assert.That(texture == null, Is.True);

            rig.Panel.Release();
            Assert.That(host.Pool.ActiveLeaseCount, Is.Zero);
        }

        [Test]
        public void RenderLayerNegativeOne_DoesNotAliasLayer31ForRaycastOrLayers()
        {
            TestRig rig = CreateRig("NegativeLayer", 1);
            GameObject layer31Object = CreateCube(
                "Layer31Blocker",
                rig.Panel.StageRoot,
                new Vector3(0f, 0f, 2f),
                31);
            GameObject layer8Object = CreateCube(
                "Layer8Target",
                rig.Panel.StageRoot,
                new Vector3(0f, 0f, 5f),
                8);
            int authoredLayer = rig.Panel.StageRoot.gameObject.layer;
            rig.Panel.RenderCamera.cullingMask = 1 << 8;
            Assert.That(rig.Panel.RenderLayer, Is.EqualTo(-1));

            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.StageRoot.gameObject.layer, Is.EqualTo(authoredLayer));
            Assert.That(rig.Panel.RenderCamera.cullingMask, Is.EqualTo(1 << 8));
            Assert.That(layer31Object.layer, Is.EqualTo(31));

            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit hit),
                Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(layer8Object));
        }

        [Test]
        public void ExplicitRenderLayer_AppliesCullingMaskAndRecursiveLayers()
        {
            TestRig rig = CreateRig("ExplicitLayer", 1);
            SetInt(rig.Panel, "renderLayer", 9);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            Assert.That(rig.Panel.RenderCamera.cullingMask, Is.EqualTo(1 << 9));
            Transform[] nodes = rig.Panel.StageRoot.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < nodes.Length; index++)
            {
                Assert.That(nodes[index].gameObject.layer, Is.EqualTo(9));
            }
        }

        [Test]
        public void AttachAndDetachVisual_DoNotRequireRoleOrDestroyExternalObjects()
        {
            TestRig rig = CreateRig("VisualMount", 1);
            rig.Panel.StageRoot.gameObject.layer = 7;
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            var outside = new GameObject("OutsideAnchor");
            cleanupObjects.Add(outside);
            var visual = new GameObject("PreviewMesh(Clone)");
            cleanupObjects.Add(visual);
            var child = new GameObject("ChildRenderer");
            child.transform.SetParent(visual.transform, false);
            child.layer = 5;

            Assert.That(rig.Panel.AttachVisual(visual, outside.transform), Is.True);
            Assert.That(visual.transform.parent, Is.SameAs(rig.Panel.StageRoot));
            Assert.That(visual.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(visual.transform.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(visual.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(visual.name, Is.EqualTo("PreviewMesh"));
            Assert.That(visual.layer, Is.EqualTo(7));
            Assert.That(child.layer, Is.EqualTo(7));
            Assert.That(rig.Panel.VisualCount, Is.EqualTo(1));
            Assert.That(rig.Panel.VisualAttachCount, Is.EqualTo(1));

            Assert.That(rig.Panel.AttachVisual(visual), Is.True);
            Assert.That(rig.Panel.VisualCount, Is.EqualTo(1));
            Assert.That(rig.Panel.VisualAttachCount, Is.EqualTo(2));

            Assert.That(rig.Panel.DetachVisual(visual), Is.True);
            Assert.That(rig.Panel.VisualCount, Is.Zero);
            Assert.That(rig.Panel.DetachVisual(visual), Is.False);
            Assert.That(visual, Is.Not.Null);

            Assert.That(rig.Panel.AttachVisual(visual), Is.True);
            rig.Panel.Release();
            Assert.That(visual, Is.Not.Null);
            Assert.That(rig.Panel.VisualCount, Is.Zero);
        }

        [Test]
        public void StageModelPrefab_IsInstantiatedOnActivateAndDestroyedOnRelease()
        {
            TestRig rig = CreateRig("OwnedModel", 1);
            GameObject modelPrefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            modelPrefab.name = "StageModelTemplate";
            cleanupObjects.Add(modelPrefab);
            modelPrefab.SetActive(false);
            SetObjectReference(rig.Config, "stageModelPrefab", modelPrefab);
            Assert.That(rig.Config.IsValid, Is.True);

            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
            GameObject owned = rig.Panel.OwnedModelInstance;
            Assert.That(owned, Is.Not.Null);
            Assert.That(owned.transform.parent, Is.SameAs(rig.Panel.StageRoot));
            Assert.That(owned.transform.localPosition, Is.EqualTo(Vector3.zero));

            rig.Panel.Release();
            Assert.That(rig.Panel.OwnedModelInstance, Is.Null);
            Assert.That(owned == null, Is.True);
            Assert.That(modelPrefab, Is.Not.Null);
        }

        [Test]
        public void VisibilityAndPause_ShareSingleSuppressionPath()
        {
            TestRig rig = CreateRig("Suppression", 1);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            rig.Panel.SetHostVisible(false);
            Assert.That(rig.Panel.IsHostVisible, Is.False);
            Assert.That(rig.Panel.IsPaused, Is.True);
            Assert.That(rig.Panel.RenderCamera.enabled, Is.False);
            Assert.That(rig.Panel.TargetTexture, Is.Not.Null);

            rig.Panel.SetHostVisible(true);
            Assert.That(rig.Panel.IsPaused, Is.False);
            Assert.That(rig.Panel.RenderCamera.enabled, Is.True);

            rig.Panel.SetPaused(true);
            Assert.That(rig.Panel.IsPaused, Is.True);
            Assert.That(rig.Panel.RenderCamera.enabled, Is.False);
            Assert.That(rig.Host.Pool.ActiveLeaseCount, Is.EqualTo(1));

            rig.Panel.SetPaused(false);
            Assert.That(rig.Panel.IsPaused, Is.False);
            Assert.That(rig.Panel.RenderCamera.enabled, Is.True);
        }

        [Test]
        public void DirtyFrameRefresh_RendersOnlyWhenDirtyAndRequestRedrawTriggersFrame()
        {
            TestRig rig = CreateRig("DirtyFrame", 1);
            SetField(rig.Config, "refreshMode", UI3DStageRefreshMode.DirtyFrame);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.RenderCamera.enabled, Is.False);
            Assert.That(rig.Panel.RefreshCount, Is.Zero);

            rig.Panel.TickRefresh();
            Assert.That(rig.Panel.RefreshCount, Is.EqualTo(1));
            rig.Panel.TickRefresh();
            Assert.That(rig.Panel.RefreshCount, Is.EqualTo(1));

            rig.Panel.RequestRedraw();
            Assert.That(rig.Panel.RedrawRequestCount, Is.EqualTo(1));
            rig.Panel.TickRefresh();
            Assert.That(rig.Panel.RefreshCount, Is.EqualTo(2));
            rig.Panel.TickRefresh();
            Assert.That(rig.Panel.RefreshCount, Is.EqualTo(2));

            SetField(rig.Config, "refreshMode", UI3DStageRefreshMode.Continuous);
            rig.Panel.RequestRedraw();
            Assert.That(rig.Panel.RedrawRequestCount, Is.EqualTo(1));
        }

        [Test]
        public void BudgetQuota_RejectsAndRecoversConcurrentPanelsWithoutLeasingLeaks()
        {
            TestRig rigA = CreateRig("BudgetA", 1);
            TestRig rigB = CreateRig("BudgetB", 1);
            UI3DStageConfig config = CreateConfig("budget.shared", 1);
            SetInt(config, "maxActiveInstances", 1);
            SetField(config, "overflowPolicy", UI3DStageOverflowPolicy.Reject);
            SetConfig(rigA, config);
            SetConfig(rigB, config);

            var pool = new UI3DStagePool();
            cleanupPools.Add(pool);

            Assert.That(rigA.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Rejected));
            Assert.That(rigB.Panel.IsActive, Is.False);
            Assert.That(rigA.Panel.IsActive, Is.True);
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            Assert.That(pool.RejectedCount, Is.EqualTo(1));

            rigA.Panel.Release();
            Assert.That(pool.ActiveLeaseCount, Is.Zero);
            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
        }

        [Test]
        public void Stage3DAssembly_ExposesRenderingAndPrimitivePointerContracts()
        {
            const BindingFlags pubInstanceDeclared =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
            const BindingFlags allInstanceDeclared =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            Type panelType = typeof(UIEmbedded3DPanel);
            var panelMethodNames = new List<string>();
            foreach (MethodInfo method in panelType.GetMethods(pubInstanceDeclared))
            {
                if (!method.IsSpecialName)
                {
                    panelMethodNames.Add(method.Name);
                }
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "Activate", "Activate", "AttachVisual", "DetachVisual", "Release",
                    "RequestRedraw", "SetHostVisible", "SetPaused",
                    "TryGetNormalizedViewportPosition", "TryRaycastStage", "TryValidateRig",
                },
                panelMethodNames);

            var panelPropertyNames = new List<string>();
            foreach (PropertyInfo property in panelType.GetProperties(pubInstanceDeclared))
            {
                panelPropertyNames.Add(property.Name);
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "IsActive", "IsPaused", "TargetTexture", "RenderCamera", "DisplaySurface",
                    "SubCanvas", "StageRoot", "StageConfig", "ActivationStatus", "StagePool",
                    "StageHost", "RefreshMode", "RefreshCount", "RedrawRequestCount",
                    "LastFailureReason", "IsHostVisible", "TextureWidth", "TextureHeight",
                    "TextureDepth", "RenderLayer", "VisualCount", "VisualAttachCount",
                    "OwnedModelInstance",
                },
                panelPropertyNames);
            Assert.That(
                panelType.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                Is.Empty);
            Assert.That(
                panelType.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                Is.Empty);

            foreach (FieldInfo staticField in panelType.GetFields(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                Assert.That(staticField.IsInitOnly || staticField.IsLiteral, Is.True, staticField.Name);
            }

            Type bridgeType = typeof(UIEmbedded3DInputBridge);
            var bridgeMethodNames = new List<string>();
            foreach (MethodInfo method in bridgeType.GetMethods(pubInstanceDeclared))
            {
                if (!method.IsSpecialName)
                {
                    bridgeMethodNames.Add(method.Name);
                }
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "SetPointerHandler", "OnPointerDown", "OnPointerUp", "OnPointerClick",
                    "OnDrag", "OnScroll", "OnPointerMove",
                },
                bridgeMethodNames);

            var bridgePropertyNames = new List<string>();
            foreach (PropertyInfo property in bridgeType.GetProperties(pubInstanceDeclared))
            {
                bridgePropertyNames.Add(property.Name);
            }

            CollectionAssert.AreEquivalent(
                new[] { "Panel", "DisplayArea", "PointerHandler" },
                bridgePropertyNames);

            var bridgeFieldNames = new List<string>();
            foreach (FieldInfo field in bridgeType.GetFields(allInstanceDeclared))
            {
                bridgeFieldNames.Add(field.Name);
            }

            CollectionAssert.AreEquivalent(
                new[] { "panel", "displayArea", "pointerHandler", "runtimeHandler", "localHandler" },
                bridgeFieldNames);

            Type eventType = typeof(StagePointerEvent);
            Assert.That(eventType.IsValueType, Is.True);
            Assert.That(
                eventType.GetCustomAttributes(
                    typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute),
                    false),
                Is.Not.Empty);
            Assert.That(eventType.GetFields(BindingFlags.Public | BindingFlags.Instance), Is.Empty);

            string[] expectedProperties =
            {
                "PointerId",
                "Button",
                "Phase",
                "NormalizedPosition",
                "NormalizedDelta",
                "ScrollDelta",
                "ScreenPosition",
                "ScreenDelta",
            };
            PropertyInfo[] properties = eventType.GetProperties(
                BindingFlags.Instance | BindingFlags.Public);
            var eventPropertyNames = new List<string>();
            for (int index = 0; index < properties.Length; index++)
            {
                eventPropertyNames.Add(properties[index].Name);
                Assert.That(properties[index].CanRead && !properties[index].CanWrite, Is.True);
            }

            CollectionAssert.AreEquivalent(expectedProperties, eventPropertyNames);

            ConstructorInfo[] ctors = eventType.GetConstructors();
            Assert.That(ctors.Length, Is.EqualTo(1));
            Assert.That(
                eventType.GetConstructor(new[]
                {
                    typeof(int),
                    typeof(PointerEventData.InputButton),
                    typeof(Stage3DPointerPhase),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Vector2),
                }),
                Is.Not.Null);

            MethodInfo handlerMethod = typeof(IUIStage3DPointerHandler).GetMethod("OnStagePointer");
            Assert.That(handlerMethod, Is.Not.Null);
            ParameterInfo[] handlerParams = handlerMethod.GetParameters();
            Assert.That(handlerParams.Length, Is.EqualTo(1));
            Assert.That(handlerParams[0].ParameterType, Is.EqualTo(typeof(StagePointerEvent).MakeByRefType()));
            Assert.That(
                typeof(IUIStage3DPointerHandler).GetMethods().Length,
                Is.EqualTo(1));

            System.Reflection.Assembly stageAssembly = typeof(UIEmbedded3DPanel).Assembly;
            foreach (Type exportedType in stageAssembly.GetExportedTypes())
            {
                Assert.That(exportedType.Namespace, Is.Not.Null);
                StringAssert.StartsWith("CycloneGames.UIFramework.Stage3D", exportedType.Namespace);
            }

            PackageInfo packageInfo = PackageInfo.FindForAssembly(stageAssembly);
            Assert.That(packageInfo, Is.Not.Null);
            string stageSourceDir = Path.Combine(packageInfo.resolvedPath, "Runtime", "Stage3D");
            string[] csFiles = Directory.GetFiles(stageSourceDir, "*.cs", SearchOption.TopDirectoryOnly);
            Assert.That(csFiles.Length, Is.EqualTo(ExpectedStage3DTopLevelScriptCount));
            for (int index = 0; index < csFiles.Length; index++)
            {
                string source = File.ReadAllText(csFiles[index]);
                StringAssert.DoesNotContain("Rotate(", source, csFiles[index]);
            }

            Assert.That(typeof(IPointerDownHandler).IsAssignableFrom(bridgeType), Is.True);
            Assert.That(typeof(IPointerUpHandler).IsAssignableFrom(bridgeType), Is.True);
            Assert.That(typeof(IPointerClickHandler).IsAssignableFrom(bridgeType), Is.True);
            Assert.That(typeof(IDragHandler).IsAssignableFrom(bridgeType), Is.True);
            Assert.That(typeof(IScrollHandler).IsAssignableFrom(bridgeType), Is.True);
            Assert.That(typeof(IPointerMoveHandler).IsAssignableFrom(bridgeType), Is.True);

            string bridgeSource = File.ReadAllText(Path.Combine(stageSourceDir, "UIEmbedded3DInputBridge.cs"));
            StringAssert.DoesNotContain("Raycast", bridgeSource);
            StringAssert.DoesNotContain("Physics", bridgeSource);
            StringAssert.DoesNotContain("Input.GetKey", bridgeSource);
            StringAssert.DoesNotContain("System.Linq", bridgeSource);
            StringAssert.DoesNotContain("Enum.IsDefined", bridgeSource);
        }

        [Test]
        public void InputBridge_WithoutBoundHandlerIsPureNoOp()
        {
            TestRig rig = CreateRig("UnboundBridge", 1);
            GameObject cube = CreateCube("UnboundCube", rig.Panel.StageRoot, new Vector3(0f, 0f, 5f));
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            RawImage image = rig.Panel.DisplaySurface;
            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", image.rectTransform);
            InvokeLifecycle(bridge, "OnEnable");
            Assert.That(bridge.PointerHandler, Is.Null);

            Quaternion rootBefore = rig.Panel.StageRoot.localRotation;
            Quaternion cubeBefore = cube.transform.localRotation;
            Vector2 screenPoint = ScreenForU(image.rectTransform.rect, 0.5f, image.rectTransform);

            for (int pass = 0; pass < 2; pass++)
            {
                bridge.OnPointerDown(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint));
                bridge.OnDrag(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint, new Vector2(60f, 20f)));
                bridge.OnPointerUp(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint));
                bridge.OnPointerClick(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint));
                bridge.OnScroll(CreateEventScroll(screenPoint, new Vector2(0f, 2f)));
                bridge.OnPointerMove(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint, new Vector2(15f, -5f)));
                bridge.OnPointerMove(null);

                bridge.SetPointerHandler(null);
                Assert.That(bridge.PointerHandler, Is.Null);
            }

            Assert.That(Quaternion.Angle(rootBefore, rig.Panel.StageRoot.localRotation), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(cubeBefore, cube.transform.localRotation), Is.LessThan(0.001f));
            Assert.That(rig.Panel.IsActive, Is.True);
        }

        [Test]
        public void InputBridge_ForwardsCoordinatesDeltasButtonsAndPhasesToPointerHandler()
        {
            TestRig rig = CreateRig("InputBridge", 1);
            GameObject cube = CreateCube("BridgeCube", rig.Panel.StageRoot, new Vector3(0f, 0f, 5f));
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            image.uvRect = new Rect(0.25f, 0.1f, 0.5f, 0.8f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);

            var serialized = new SerializedObject(bridge);
            Assert.That(serialized.FindProperty("pointerHandler"), Is.Not.Null);

            // Non-MonoBehaviour handler injected from code must also be supported.
            Quaternion rootBefore = rig.Panel.StageRoot.localRotation;
            Quaternion cubeBefore = cube.transform.localRotation;
            var recorder = new RecordingHandler();
            bridge.SetPointerHandler(recorder);
            Assert.That(bridge.PointerHandler, Is.SameAs(recorder));

            Rect rect = area.rect;
            Vector2 localQuarter = new Vector2(
                rect.xMin + rect.width * 0.5f,
                rect.yMin + rect.height * 0.25f);
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(
                null,
                area.TransformPoint(localQuarter));

            bridge.OnPointerClick(CreateEvent(-3, PointerEventData.InputButton.Right, screenPoint));
            Assert.That(recorder.Events.Count, Is.EqualTo(1));
            StagePointerEvent click = recorder.Events[0];
            Assert.That(click.PointerId, Is.EqualTo(-3));
            Assert.That(click.Button, Is.EqualTo(PointerEventData.InputButton.Right));
            Assert.That(click.Phase, Is.EqualTo(Stage3DPointerPhase.Click));
            Assert.That(click.NormalizedPosition.x, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(click.NormalizedPosition.y, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(click.NormalizedDelta, Is.EqualTo(Vector2.zero));

            Vector2 outsideLocal = new Vector2(rect.xMax + 80f, rect.center.y);
            Vector2 outsideScreen = RectTransformUtility.WorldToScreenPoint(
                null,
                area.TransformPoint(outsideLocal));
            bridge.OnPointerClick(CreateEvent(-2, PointerEventData.InputButton.Middle, outsideScreen));
            Assert.That(recorder.Events[1].NormalizedPosition.x, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(recorder.Events[1].NormalizedPosition.y, Is.EqualTo(0.5f).Within(0.001f));

            // OnDrag translates eventData.delta directly without requiring a prior pointer-down map entry.
            Vector2 dragScreen = ScreenForU(rect, 0.75f, area);
            bridge.OnDrag(CreateEvent(-1, PointerEventData.InputButton.Left, dragScreen, new Vector2(25f, -10f)));
            StagePointerEvent drag = recorder.Events[2];
            Assert.That(drag.Phase, Is.EqualTo(Stage3DPointerPhase.Drag));
            Assert.That(drag.PointerId, Is.EqualTo(-1));
            Assert.That(drag.Button, Is.EqualTo(PointerEventData.InputButton.Left));
            Assert.That(drag.NormalizedDelta.x, Is.EqualTo(0.125f).Within(0.001f));
            Assert.That(drag.NormalizedDelta.y, Is.EqualTo(-0.1f).Within(0.001f));

            bridge.OnPointerDown(CreateEvent(21, PointerEventData.InputButton.Left, screenPoint));
            bridge.OnPointerUp(CreateEvent(21, PointerEventData.InputButton.Left, screenPoint));
            bridge.OnScroll(CreateEventScroll(screenPoint, new Vector2(1f, -3f)));

            Assert.That(recorder.Events.Count, Is.EqualTo(6));
            Assert.That(recorder.Events[3].Phase, Is.EqualTo(Stage3DPointerPhase.Down));
            Assert.That(recorder.Events[3].PointerId, Is.EqualTo(21));
            Assert.That(recorder.Events[4].Phase, Is.EqualTo(Stage3DPointerPhase.Up));
            Assert.That(recorder.Events[5].Phase, Is.EqualTo(Stage3DPointerPhase.Scroll));
            Assert.That(recorder.Events[5].ScrollDelta, Is.EqualTo(new Vector2(1f, -3f)));

            Assert.That(Quaternion.Angle(rootBefore, rig.Panel.StageRoot.localRotation), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(cubeBefore, cube.transform.localRotation), Is.LessThan(0.001f));
        }

        [Test]
        public void InputBridge_OnEnableCachesSameObjectHandlerAndSerializedReferenceWins()
        {
            TestRig rig = CreateRig("LocalBridge", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);

            var localHandler = image.gameObject.AddComponent<RecordingHandlerBehaviour>();
            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);
            InvokeLifecycle(bridge, "OnEnable");
            Assert.That(bridge.PointerHandler, Is.SameAs(localHandler));

            Vector2 screenPoint = ScreenForU(area.rect, 0.5f, area);
            bridge.OnPointerClick(CreateEvent(-2, PointerEventData.InputButton.Middle, screenPoint));
            Assert.That(localHandler.Events.Count, Is.EqualTo(1));
            Assert.That(localHandler.Events[0].PointerId, Is.EqualTo(-2));

            // Serialized MonoBehaviour field reference overrides the same-object fallback.
            var otherGo = new GameObject("OtherHandler");
            cleanupObjects.Add(otherGo);
            var otherHandler = otherGo.AddComponent<RecordingHandlerBehaviour>();
            SetObjectReference(bridge, "pointerHandler", otherHandler);
            InvokeLifecycle(bridge, "OnEnable");
            Assert.That(bridge.PointerHandler, Is.SameAs(otherHandler));

            bridge.OnPointerDown(CreateEvent(5, PointerEventData.InputButton.Left, screenPoint));
            Assert.That(otherHandler.Events.Count, Is.EqualTo(1));
            Assert.That(localHandler.Events.Count, Is.EqualTo(1));

            // Explicit SetPointerHandler(null) unbinds and silences delivery.
            bridge.SetPointerHandler(null);
            Assert.That(bridge.PointerHandler, Is.Null);
            bridge.OnPointerDown(CreateEvent(5, PointerEventData.InputButton.Left, screenPoint));
            Assert.That(otherHandler.Events.Count, Is.EqualTo(1));
            Assert.That(localHandler.Events.Count, Is.EqualTo(1));

            // MonoBehaviour reference that does not implement the interface is a pure no-op.
            var nonHandlerGo = new GameObject("NonHandlerMb");
            cleanupObjects.Add(nonHandlerGo);
            MonoBehaviour plainBehaviour = nonHandlerGo.AddComponent<CanvasScaler>();
            SetObjectReference(bridge, "pointerHandler", plainBehaviour);
            InvokeLifecycle(bridge, "OnEnable");
            Assert.That(bridge.PointerHandler, Is.Null);
            bridge.OnPointerClick(CreateEvent(5, PointerEventData.InputButton.Left, screenPoint));
            Assert.That(localHandler.Events.Count, Is.EqualTo(1));
            Assert.That(otherHandler.Events.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryGetNormalizedViewportPosition_MapsUvRectClampsAndAllocatesZero()
        {
            TestRig rig = CreateRig("CoordinateQuery", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            image.uvRect = new Rect(0.25f, 0.1f, 0.5f, 0.8f);
            Canvas.ForceUpdateCanvases();

            Rect rect = area.rect;
            Vector2 centerScreen = WorldScreen(area, new Vector2(rect.center.x, rect.center.y));
            Assert.That(rig.Panel.TryGetNormalizedViewportPosition(centerScreen, null, out Vector2 centerNorm), Is.True);
            Assert.That(centerNorm.x, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(centerNorm.y, Is.EqualTo(0.5f).Within(0.001f));

            Vector2 quarterLocal = new Vector2(rect.xMin + rect.width * 0.25f, rect.yMin + rect.height * 0.75f);
            Vector2 quarterScreen = WorldScreen(area, quarterLocal);
            Assert.That(rig.Panel.TryGetNormalizedViewportPosition(quarterScreen, null, out Vector2 quarterNorm), Is.True);
            Assert.That(quarterNorm.x, Is.EqualTo(0.375f).Within(0.001f));
            Assert.That(quarterNorm.y, Is.EqualTo(0.7f).Within(0.001f));

            Vector2 outsideScreen = WorldScreen(area, new Vector2(rect.xMax + 500f, rect.yMin - 500f));
            Assert.That(rig.Panel.TryGetNormalizedViewportPosition(outsideScreen, null, out Vector2 clampedNorm), Is.True);
            Assert.That(clampedNorm.x, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(clampedNorm.y, Is.EqualTo(0.1f).Within(0.001f));

            for (int warmup = 0; warmup < 32; warmup++)
            {
                rig.Panel.TryGetNormalizedViewportPosition(centerScreen, null, out _);
            }

            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            bool allOk = true;
            for (int iteration = 0; iteration < 512; iteration++)
            {
                allOk &= rig.Panel.TryGetNormalizedViewportPosition(centerScreen, null, out _);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
            Assert.That(allOk, Is.True);
            Assert.That(allocated, Is.EqualTo(0), "Coordinate query must be zero-GC.");

            SetObjectReference(rig.Panel, "displaySurface", null);
            Assert.That(rig.Panel.TryGetNormalizedViewportPosition(centerScreen, null, out Vector2 fallback), Is.False);
            Assert.That(fallback, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void TryRaycastStage_IsOnDemandQueryOnly()
        {
            TestRig rig = CreateRig("RaycastQuery", 1);
            rig.Panel.RenderCamera.cullingMask = 1 << 8;
            GameObject cube = CreateCube("QueryCube", rig.Panel.StageRoot, new Vector3(0f, 0f, 5f), 8);

            // Inactive panel does not raycast.
            Assert.That(rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out _), Is.False);
            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit hit), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(cube));
            Assert.That(rig.Panel.TryRaycastStage(new Vector2(0.02f, 0.98f), out _), Is.False);
            Assert.That(cube.transform.localRotation, Is.EqualTo(Quaternion.identity));

            rig.Panel.Release();
            Assert.That(rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out _), Is.False);
        }

        [Test]
        public void FailurePaths_LogOnceKeepPoolCleanAndRecoverAfterFix()
        {
            TestRig rig = CreateRig("FailureRecovery", 1, 0, assignConfig: false);
            var pool = new UI3DStagePool();
            cleanupPools.Add(pool);

            const string expectedDetail =
                "UIEmbedded3DPanel requires a valid UI3DStageConfig.";
            var recorder = new RecordingStageLogWriter();
            ILogWriter previousWriter = LogRuntime.Writer;
            try
            {
                Assert.That(LogRuntime.TryReplaceWriter(previousWriter, recorder), Is.True);
                Assert.That(rig.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Failed));
                Assert.That(rig.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Failed));
                Assert.That(rig.Panel.IsActive, Is.False);
                Assert.That(rig.Panel.LastFailureReason, Is.EqualTo(expectedDetail));
                Assert.That(pool.ActiveLeaseCount, Is.Zero);

                Assert.That(rig.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Failed));
                Assert.That(pool.ActiveLeaseCount, Is.Zero);
                Assert.That(recorder.Errors.Count, Is.EqualTo(1));
                Assert.That(recorder.Errors[0].Key, Is.EqualTo(LogSeverity.Error));
                Assert.That(recorder.Errors[0].Value, Is.EqualTo(expectedDetail));
                Assert.That(recorder.LastCategory, Is.EqualTo("CycloneGames.UIFramework.Stage3D"));
            }
            finally
            {
                LogRuntime.TryReplaceWriter(recorder, previousWriter);
            }

            rig.Panel.Release();
            SetConfig(rig, rig.Config);
            Assert.That(rig.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rig.Panel.LastFailureReason, Is.Empty);
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
        }

        [Test]
        public void Stage3DLogging_UsesAssemblyFacadeWithoutDirectDebugOrChannelCalls()
        {
            Assert.That(Stage3DLog.Category, Is.EqualTo("CycloneGames.UIFramework.Stage3D"));
            Assert.That(Stage3DLog.Channel.Category, Is.EqualTo(Stage3DLog.Category));

            var writer = new RecordingStageLogWriter();
            LogChannel customChannel = Stage3DLog.Create(writer);
            Assert.That(customChannel.Category, Is.EqualTo(Stage3DLog.Category));
            Assert.That(customChannel.IsEnabled(LogSeverity.Error), Is.True);
            customChannel.Error("facade-probe");
            Assert.That(writer.Errors.Count, Is.EqualTo(1));
            Assert.That(writer.Errors[0].Key, Is.EqualTo(LogSeverity.Error));
            Assert.That(writer.Errors[0].Value, Is.EqualTo("facade-probe"));
            Assert.Throws<ArgumentNullException>(() => Stage3DLog.Create(null));

            string asmdefPath = CompilationPipeline
                .GetAssemblyDefinitionFilePathFromAssemblyName("CycloneGames.UIFramework.Stage3D")
                .Replace('\\', '/');
            string stageDir = Path.GetDirectoryName(asmdefPath).Replace('\\', '/');
            string panelSource = File.ReadAllText(Path.Combine(stageDir, "UIEmbedded3DPanel.cs"));
            StringAssert.DoesNotContain("Debug.Log", panelSource);
            StringAssert.DoesNotContain("Console.Write", panelSource);
            StringAssert.DoesNotContain("LogChannel.Create(", panelSource);

            string facadePath = Path.Combine(stageDir, "Diagnostics", "Stage3DLog.cs");
            Assert.That(File.Exists(facadePath), Is.True);
            string facadeSource = File.ReadAllText(facadePath);
            StringAssert.Contains("LogChannel.Create(", facadeSource);
        }

        [Test]
        public void Stage3DPointerPhase_ContainsExactlySevenRawPhasesWithoutFlags()
        {
            Type phaseType = typeof(Stage3DPointerPhase);
            Assert.That(phaseType.IsEnum, Is.True);
            Assert.That(
                phaseType.GetCustomAttributes(typeof(FlagsAttribute), false).Length,
                Is.EqualTo(0),
                "Stage3DPointerPhase phases are mutually exclusive and must not be marked Flags.");

            string[] names = Enum.GetNames(phaseType);
            string[] expectedNames =
            {
                "Down",
                "Up",
                "Click",
                "Drag",
                "Scroll",
                "Cancel",
                "Move",
            };
            Assert.That(names.Length, Is.EqualTo(7));
            for (int index = 0; index < expectedNames.Length; index++)
            {
                Assert.That(names[index], Is.EqualTo(expectedNames[index]), "name index " + index);
            }

            Array values = Enum.GetValues(phaseType);
            Assert.That(values.Length, Is.EqualTo(7));
            for (int index = 0; index < values.Length; index++)
            {
                Assert.That(
                    (int)(Stage3DPointerPhase)values.GetValue(index),
                    Is.EqualTo(index),
                    "value index " + index);
            }
        }

        [Test]
        public void StagePointerEvent_IsImmutableValueTypeAndStoresExplicitCoordinates()
        {
            Type eventType = typeof(StagePointerEvent);
            Assert.That(eventType.IsValueType, Is.True);
            Assert.That(eventType.GetConstructors().Length, Is.EqualTo(1));
            Assert.That(
                eventType.GetFields(BindingFlags.Instance | BindingFlags.Public).Length,
                Is.EqualTo(0));
            PropertyInfo[] properties = eventType.GetProperties(BindingFlags.Instance | BindingFlags.Public);
            Assert.That(properties.Length, Is.EqualTo(8));
            for (int index = 0; index < properties.Length; index++)
            {
                Assert.That(properties[index].CanWrite, Is.False, properties[index].Name);
            }
            Assert.That(eventType.GetProperty("Modifiers"), Is.Null);
            Assert.That(
                System.Runtime.InteropServices.Marshal.SizeOf(eventType),
                Is.EqualTo(52));

            var pointerEvent = new StagePointerEvent(
                12,
                PointerEventData.InputButton.Right,
                Stage3DPointerPhase.Drag,
                new Vector2(0.5f, 0.25f),
                new Vector2(0.2f, 0.1f),
                Vector2.zero,
                new Vector2(640f, 360f),
                new Vector2(64f, 18f));
            Assert.That(pointerEvent.PointerId, Is.EqualTo(12));
            Assert.That(pointerEvent.Button, Is.EqualTo(PointerEventData.InputButton.Right));
            Assert.That(pointerEvent.Phase, Is.EqualTo(Stage3DPointerPhase.Drag));
            Assert.That(pointerEvent.NormalizedPosition, Is.EqualTo(new Vector2(0.5f, 0.25f)));
            Assert.That(pointerEvent.NormalizedDelta, Is.EqualTo(new Vector2(0.2f, 0.1f)));
            Assert.That(pointerEvent.ScrollDelta, Is.EqualTo(Vector2.zero));
            Assert.That(pointerEvent.ScreenPosition, Is.EqualTo(new Vector2(640f, 360f)));
            Assert.That(pointerEvent.ScreenDelta, Is.EqualTo(new Vector2(64f, 18f)));
        }

        [Test]
        public void PanelAndBridge_KeepInputDecoupledAndBridgeFreeOfCrossCallbackTouchState()
        {
            Type bridgeType = typeof(UIEmbedded3DInputBridge);
            Type handlerInterface = typeof(IUIStage3DPointerHandler);
            const BindingFlags instanceAll =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            FieldInfo[] panelFields = typeof(UIEmbedded3DPanel).GetFields(instanceAll);
            for (int index = 0; index < panelFields.Length; index++)
            {
                Assert.That(panelFields[index].FieldType, Is.Not.EqualTo(bridgeType), panelFields[index].Name);
                Assert.That(
                    handlerInterface.IsAssignableFrom(panelFields[index].FieldType),
                    Is.False,
                    panelFields[index].Name);
            }

            PropertyInfo[] panelProperties = typeof(UIEmbedded3DPanel).GetProperties(instanceAll);
            for (int index = 0; index < panelProperties.Length; index++)
            {
                Assert.That(panelProperties[index].PropertyType, Is.Not.EqualTo(bridgeType), panelProperties[index].Name);
                Assert.That(
                    handlerInterface.IsAssignableFrom(panelProperties[index].PropertyType),
                    Is.False,
                    panelProperties[index].Name);
            }

            PackageInfo packageInfo = PackageInfo.FindForAssembly(typeof(UIEmbedded3DPanel).Assembly);
            string stageDir = Path.Combine(packageInfo.resolvedPath, "Runtime", "Stage3D");
            string panelSource = File.ReadAllText(Path.Combine(stageDir, "UIEmbedded3DPanel.cs"));
            StringAssert.DoesNotContain("UIEmbedded3DInputBridge", panelSource);
            StringAssert.DoesNotContain("IUIStage3DPointerHandler", panelSource);
            StringAssert.DoesNotContain("StagePointerEvent", panelSource);

            FieldInfo[] bridgeFields = bridgeType.GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            string[] expectedBridgeFields =
            {
                "panel",
                "displayArea",
                "pointerHandler",
                "runtimeHandler",
                "localHandler",
            };
            Assert.That(bridgeFields.Length, Is.EqualTo(expectedBridgeFields.Length));
            for (int index = 0; index < expectedBridgeFields.Length; index++)
            {
                FieldInfo field = bridgeType.GetField(
                    expectedBridgeFields[index],
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null, expectedBridgeFields[index]);
            }
            for (int index = 0; index < bridgeFields.Length; index++)
            {
                Type fieldType = bridgeFields[index].FieldType;
                bool allowedReference =
                    fieldType == typeof(UIEmbedded3DPanel)
                    || fieldType == typeof(RectTransform)
                    || fieldType == typeof(MonoBehaviour)
                    || fieldType == typeof(IUIStage3DPointerHandler);
                Assert.That(allowedReference, Is.True, "Unexpected bridge state field: " + bridgeFields[index].Name);
                Assert.That(fieldType.IsArray, Is.False);
                Assert.That(typeof(System.Collections.IDictionary).IsAssignableFrom(fieldType), Is.False);
                Assert.That(typeof(System.Collections.IList).IsAssignableFrom(fieldType), Is.False);
            }

            Assert.That(bridgeType.GetMethod("OnEndDrag"), Is.Null);
            Assert.That(bridgeType.GetProperty("ClickCount"), Is.Null);
            Assert.That(bridgeType.GetProperty("PressCount"), Is.Null);
        }

        [Test]
        public void InputBridge_OnPointerMove_ForwardsHoverDeltaScreenFactsAndNegativePointerIds()
        {
            TestRig rig = CreateRig("HoverMove", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);

            var recorder = new RecordingHandler();
            bridge.SetPointerHandler(recorder);

            Rect rect = area.rect;
            Vector2 localPoint = new Vector2(rect.xMin + rect.width * 0.25f, rect.yMin + rect.height * 0.25f);
            Vector2 screenPoint = WorldScreen(area, localPoint);

            PointerEventData moveA = CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint, new Vector2(40f, 20f));
            bridge.OnPointerMove(moveA);
            Assert.That(recorder.Events.Count, Is.EqualTo(1));
            StagePointerEvent first = recorder.Events[0];
            Assert.That(first.Phase, Is.EqualTo(Stage3DPointerPhase.Move));
            Assert.That(first.PointerId, Is.EqualTo(-1));
            Assert.That(first.Button, Is.EqualTo(PointerEventData.InputButton.Left));
            Assert.That(first.ScreenPosition, Is.EqualTo(moveA.position));
            Assert.That(first.ScreenDelta, Is.EqualTo(new Vector2(40f, 20f)));
            Assert.That(first.NormalizedPosition.x, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(first.NormalizedPosition.y, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(first.NormalizedDelta.x, Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(first.NormalizedDelta.y, Is.EqualTo(0.2f).Within(0.0001f));

            PointerEventData moveB = CreateEvent(-7, PointerEventData.InputButton.Middle, screenPoint, new Vector2(-60f, 50f));
            bridge.OnPointerMove(moveB);
            Assert.That(recorder.Events.Count, Is.EqualTo(2));
            StagePointerEvent second = recorder.Events[1];
            Assert.That(second.Phase, Is.EqualTo(Stage3DPointerPhase.Move));
            Assert.That(second.PointerId, Is.EqualTo(-7));
            Assert.That(second.Button, Is.EqualTo(PointerEventData.InputButton.Middle));
            Assert.That(second.ScreenDelta, Is.EqualTo(new Vector2(-60f, 50f)));
            Assert.That(second.NormalizedDelta.x, Is.EqualTo(-0.3f).Within(0.0001f));
            Assert.That(second.NormalizedDelta.y, Is.EqualTo(0.5f).Within(0.0001f));

            bridge.OnPointerMove(null);
            Assert.That(recorder.Events.Count, Is.EqualTo(2));

            bridge.SetPointerHandler(null);
            Assert.That(bridge.PointerHandler, Is.Null);
            bridge.OnPointerMove(CreateEvent(-1, PointerEventData.InputButton.Left, screenPoint, new Vector2(10f, 10f)));
            Assert.That(recorder.Events.Count, Is.EqualTo(2));
        }

        [Test]
        public void InputBridge_ScreenDeltaPreservesTrueAngleAndNormalizedDeltaScalesByAxis()
        {
            TestRig rig = CreateRig("AspectDelta", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(320f, 180f);
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);
            var recorder = new RecordingHandler();
            bridge.SetPointerHandler(recorder);

            Vector2 centerScreen = WorldScreen(area, area.rect.center);
            bridge.OnDrag(CreateEvent(-1, PointerEventData.InputButton.Left, centerScreen, new Vector2(64f, 64f)));
            bridge.OnPointerMove(CreateEvent(-1, PointerEventData.InputButton.Left, centerScreen, new Vector2(64f, 64f)));

            Assert.That(recorder.Events.Count, Is.EqualTo(2));
            for (int index = 0; index < 2; index++)
            {
                StagePointerEvent e = recorder.Events[index];
                Assert.That(e.ScreenDelta, Is.EqualTo(new Vector2(64f, 64f)));
                float screenAngle = Mathf.Atan2(e.ScreenDelta.y, e.ScreenDelta.x) * Mathf.Rad2Deg;
                Assert.That(screenAngle, Is.EqualTo(45f).Within(0.01f));
                Assert.That(e.NormalizedDelta.x, Is.EqualTo(64f / 320f).Within(0.0001f));
                Assert.That(e.NormalizedDelta.y, Is.EqualTo(64f / 180f).Within(0.0001f));
            }
            Assert.That(recorder.Events[0].Phase, Is.EqualTo(Stage3DPointerPhase.Drag));
            Assert.That(recorder.Events[1].Phase, Is.EqualTo(Stage3DPointerPhase.Move));
        }

        [Test]
        public void InputBridge_MoveThenDragForwardsBothPhasesWithoutDeduplication()
        {
            TestRig rig = CreateRig("MoveDragOrder", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);
            var recorder = new RecordingHandler();
            bridge.SetPointerHandler(recorder);

            PointerEventData shared = CreateEvent(
                -3,
                PointerEventData.InputButton.Right,
                WorldScreen(area, area.rect.center),
                new Vector2(40f, 10f));
            bridge.OnPointerMove(shared);
            bridge.OnDrag(shared);

            Assert.That(recorder.Events.Count, Is.EqualTo(2));
            Assert.That(recorder.Events[0].Phase, Is.EqualTo(Stage3DPointerPhase.Move));
            Assert.That(recorder.Events[1].Phase, Is.EqualTo(Stage3DPointerPhase.Drag));
            for (int index = 0; index < 2; index++)
            {
                Assert.That(recorder.Events[index].PointerId, Is.EqualTo(-3));
                Assert.That(recorder.Events[index].Button, Is.EqualTo(PointerEventData.InputButton.Right));
                Assert.That(recorder.Events[index].ScreenDelta, Is.EqualTo(new Vector2(40f, 10f)));
                Assert.That(recorder.Events[index].NormalizedDelta.x, Is.EqualTo(0.2f).Within(0.0001f));
                Assert.That(recorder.Events[index].NormalizedDelta.y, Is.EqualTo(0.1f).Within(0.0001f));
            }
        }

        [Test]
        public void InputBridge_NormalDownDragUpSequenceEmitsOnlyMatchingPhasesWithoutCancel()
        {
            TestRig rig = CreateRig("NoFakeCancel", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);
            var recorder = new RecordingHandler();
            bridge.SetPointerHandler(recorder);

            Vector2 start = WorldScreen(area, area.rect.center);
            bridge.OnPointerDown(CreateEvent(5, PointerEventData.InputButton.Left, start));
            bridge.OnDrag(CreateEvent(5, PointerEventData.InputButton.Left, start + new Vector2(20f, 0f), new Vector2(20f, 0f)));
            bridge.OnPointerUp(CreateEvent(5, PointerEventData.InputButton.Left, start + new Vector2(20f, 0f)));

            Stage3DPointerPhase[] expected =
            {
                Stage3DPointerPhase.Down,
                Stage3DPointerPhase.Drag,
                Stage3DPointerPhase.Up,
            };
            Assert.That(recorder.Events.Count, Is.EqualTo(expected.Length));
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.That(recorder.Events[index].Phase, Is.EqualTo(expected[index]));
                Assert.That(recorder.Events[index].Phase, Is.Not.EqualTo(Stage3DPointerPhase.Cancel));
            }
        }

        [Test]
        public void OpenInputAccess_ExternalSourceBypassesBridgeAndCompositeStaysAtUpperLayer()
        {
            var pinch = new PinchGestureHandler();
            var downFirst = new StagePointerEvent(
                101,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Down,
                new Vector2(0.1f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(100f, 100f),
                Vector2.zero);
            var downSecond = new StagePointerEvent(
                202,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Down,
                new Vector2(0.3f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(300f, 100f),
                Vector2.zero);
            pinch.OnStagePointer(in downFirst);
            pinch.OnStagePointer(in downSecond);
            Assert.That(pinch.LastScaleRatio, Is.EqualTo(1f).Within(0.001f));

            var spread = new StagePointerEvent(
                202,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Move,
                new Vector2(0.4f, 0.5f),
                new Vector2(0.2f, 0f),
                Vector2.zero,
                new Vector2(400f, 100f),
                new Vector2(100f, 0f));
            pinch.OnStagePointer(in spread);
            Assert.That(pinch.LastScaleRatio, Is.EqualTo(1.5f).Within(0.001f));

            var cancelSecond = new StagePointerEvent(
                202,
                PointerEventData.InputButton.Left,
                Stage3DPointerPhase.Cancel,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                new Vector2(400f, 100f),
                Vector2.zero);
            pinch.OnStagePointer(in cancelSecond);
            Assert.That(pinch.LastScaleRatio, Is.EqualTo(1f).Within(0.001f));

            TestRig rig = CreateRig("CompositeBridge", 1);
            RawImage image = rig.Panel.DisplaySurface;
            RectTransform area = image.rectTransform;
            area.sizeDelta = new Vector2(200f, 100f);
            Canvas.ForceUpdateCanvases();

            var bridge = image.gameObject.AddComponent<UIEmbedded3DInputBridge>();
            SetObjectReference(bridge, "panel", rig.Panel);
            SetObjectReference(bridge, "displayArea", area);
            var first = new RecordingHandler();
            var second = new RecordingHandler();
            var composite = new CompositeHandler(first, second);
            bridge.SetPointerHandler(composite);
            Assert.That(bridge.PointerHandler, Is.SameAs(composite));

            Vector2 center = WorldScreen(area, area.rect.center);
            bridge.OnPointerMove(CreateEvent(-4, PointerEventData.InputButton.Middle, center, new Vector2(20f, 0f)));
            Assert.That(first.Events.Count, Is.EqualTo(1));
            Assert.That(second.Events.Count, Is.EqualTo(1));
            Assert.That(first.Events[0].Phase, Is.EqualTo(Stage3DPointerPhase.Move));
            Assert.That(second.Events[0].ScreenDelta, Is.EqualTo(new Vector2(20f, 0f)));
        }

        [Test]
        public void PanelQueueAdmission_CancelsOnReleaseAndAutoActivatesOnBudgetRelease()
        {
            TestRig rigA = CreateRig("QueuePanelA", 1);
            TestRig rigB = CreateRig("QueuePanelB", 1);
            UI3DStageConfig sharedConfig = CreateConfig("queue.shared", 1);
            SetInt(sharedConfig, "maxActiveInstances", 1);
            SetField(sharedConfig, "overflowPolicy", UI3DStageOverflowPolicy.Queue);
            SetConfig(rigA, sharedConfig);
            SetConfig(rigB, sharedConfig);

            var pool = new UI3DStagePool();
            cleanupPools.Add(pool);

            Assert.That(rigA.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(rigB.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(rigB.Panel.IsActive, Is.False);
            Assert.That(rigB.Panel.TargetTexture, Is.Null);
            Assert.That(pool.PendingCount, Is.EqualTo(1));
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));

            // Repeated Activate while queued is idempotent and never duplicates queue entries.
            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(1));

            // Release on a queued panel cancels pending without touching the active holder lease.
            rigB.Panel.Release();
            Assert.That(rigB.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Inactive));
            Assert.That(pool.PendingCount, Is.Zero);
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            Assert.That(rigA.Panel.IsActive, Is.True);

            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(1));

            rigA.Panel.Release();
            Assert.That(rigB.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rigB.Panel.IsActive, Is.True);
            Assert.That(rigB.Panel.TargetTexture, Is.Not.Null);
            Assert.That(rigB.Panel.DisplaySurface.texture, Is.SameAs(rigB.Panel.TargetTexture));
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            Assert.That(pool.PendingCount, Is.Zero);
            Assert.That(pool.GrantedFromQueueCount, Is.EqualTo(1));

            rigB.Panel.Release();
            rigB.Panel.Release();
            Assert.That(pool.ActiveLeaseCount, Is.Zero);
        }

        [Test]
        public void PanelQueuedCancellation_DoesNotConsumeLaterBudgetGrant()
        {
            TestRig rigA = CreateRig("QueueCancelA", 1);
            TestRig rigB = CreateRig("QueueCancelB", 1);
            TestRig rigC = CreateRig("QueueCancelC", 1);
            UI3DStageConfig sharedConfig = CreateConfig("queue.cancel", 1);
            SetInt(sharedConfig, "maxActiveInstances", 1);
            SetField(sharedConfig, "overflowPolicy", UI3DStageOverflowPolicy.Queue);
            SetConfig(rigA, sharedConfig);
            SetConfig(rigB, sharedConfig);
            SetConfig(rigC, sharedConfig);

            var pool = new UI3DStagePool();
            cleanupPools.Add(pool);

            Assert.That(rigA.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(rigB.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
            rigB.Panel.Release();
            Assert.That(pool.PendingCount, Is.Zero);

            // Later requester queues behind the cancelled one and is the sole grant candidate.
            Assert.That(rigC.Panel.Activate(pool), Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(1));

            rigA.Panel.Release();
            Assert.That(rigC.Panel.IsActive, Is.True);
            Assert.That(rigC.Panel.TargetTexture, Is.Not.Null);
            Assert.That(rigB.Panel.ActivationStatus, Is.EqualTo(UI3DStageActivationStatus.Inactive));
            Assert.That(rigB.Panel.TargetTexture, Is.Null);
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            Assert.That(pool.GrantedFromQueueCount, Is.EqualTo(1));
        }

        [Test]
        public void TryRaycastStage_IgnoresExternalOccludersAndHonorsRenderLayerOverride()
        {
            TestRig rig = CreateRig("RaycastBoundaries", 1);
            rig.Panel.RenderCamera.cullingMask = (1 << 8) | (1 << 9);
            GameObject innerCube = CreateCube(
                "InnerStageCube",
                rig.Panel.StageRoot,
                new Vector3(0f, 0f, 5f),
                8);

            Assert.That(rig.Panel.Activate(), Is.EqualTo(UI3DStageActivationStatus.Active));

            GameObject occluder = CreateCube(
                "ExternalOccluder",
                rig.Root.transform,
                Vector3.zero,
                8);
            occluder.transform.position =
                rig.Panel.RenderCamera.transform.position
                + rig.Panel.RenderCamera.transform.forward * 2f;
            occluder.transform.rotation = rig.Panel.RenderCamera.transform.rotation;
            occluder.transform.localScale = new Vector3(6f, 6f, 0.5f);
            var occluderCollider = (BoxCollider)occluder.GetComponent<Collider>();
            Assert.That(occluderCollider, Is.Not.Null);

            // Closest hit outside stageRoot is reported as a miss with a cleared RaycastHit.
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit blockedHit),
                Is.False);
            Assert.That(blockedHit.collider, Is.Null);

            // Trigger colliders are excluded by the stage raycast query.
            occluderCollider.isTrigger = true;
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit triggerBypassHit),
                Is.True);
            Assert.That(triggerBypassHit.collider.gameObject, Is.SameAs(innerCube));

            occluderCollider.isTrigger = false;
            occluder.transform.position += rig.Panel.RenderCamera.transform.right * 100f;
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit clearHit),
                Is.True);
            Assert.That(clearHit.collider.gameObject, Is.SameAs(innerCube));

            // Explicit renderLayer >= 0 branch uses 1 << renderLayer rather than camera cullingMask.
            rig.Panel.RenderCamera.cullingMask = 1 << 9;
            SetInt(rig.Panel, "renderLayer", 8);
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit overrideHit),
                Is.True);
            Assert.That(overrideHit.collider.gameObject, Is.SameAs(innerCube));

            SetInt(rig.Panel, "renderLayer", 9);
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out RaycastHit maskMissHit),
                Is.False);
            Assert.That(maskMissHit.collider, Is.Null);

            SetInt(rig.Panel, "renderLayer", -1);
            Assert.That(
                rig.Panel.TryRaycastStage(new Vector2(0.5f, 0.5f), out _),
                Is.False);
        }

        [Test]
        public void UnityObjectIdShim_IdentityTokenMatchesPanelOwnerTextureKey()
        {
            Assert.That(UnityObjectId.Of(null), Is.EqualTo(UnityObjectId.None));

            var otherObject = new GameObject("IdentityProbeOther");
            try
            {
                ulong firstId = UnityObjectId.Of(otherObject);
                Assert.That(firstId, Is.Not.EqualTo(UnityObjectId.None));
                for (int i = 0; i < 100; i++)
                {
                    Assert.That(UnityObjectId.Of(otherObject), Is.EqualTo(firstId));
                }

                TestRig rig = CreateRig("OwnerIdentity", 1);
                Assert.That(
                    UnityObjectId.Of(rig.Panel.gameObject),
                    Is.Not.EqualTo(firstId));
                Assert.That(
                    rig.Panel.Activate(),
                    Is.EqualTo(UI3DStageActivationStatus.Active));

                RenderTexture acquired = rig.Panel.TargetTexture;
                Assert.That(acquired, Is.Not.Null);
                Assert.That(acquired.IsCreated(), Is.True);
                string expectedName =
                    "UIEmbedded3D_" + unchecked((int)UnityObjectId.Of(rig.Panel.gameObject));
                Assert.That(acquired.name, Is.EqualTo(expectedName));

                rig.Panel.Release();
                Assert.That(rig.Panel.TargetTexture, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(otherObject);
            }
        }

        private TestRig CreateRig(
            string name,
            int tierCount,
            int preferredTierIndex = 0,
            bool assignConfig = true)
        {
            var rootObject = new GameObject(name + "Root");
            cleanupObjects.Add(rootObject);
            UI3DStageHost host = rootObject.AddComponent<UI3DStageHost>();

            var panelObject = new GameObject(name + "Window");
            panelObject.transform.SetParent(rootObject.transform, false);

            var subCanvasObject = new GameObject("SubCanvas", typeof(RectTransform));
            subCanvasObject.transform.SetParent(panelObject.transform, false);
            Canvas subCanvas = subCanvasObject.AddComponent<Canvas>();
            subCanvas.overrideSorting = false;

            var displayObject = new GameObject("Surface", typeof(RectTransform));
            displayObject.transform.SetParent(subCanvasObject.transform, false);
            RawImage display = displayObject.AddComponent<RawImage>();
            display.raycastTarget = true;
            RectTransform displayRect = display.rectTransform;
            displayRect.anchorMin = new Vector2(0.5f, 0.5f);
            displayRect.anchorMax = new Vector2(0.5f, 0.5f);
            displayRect.sizeDelta = new Vector2(200f, 100f);

            var stageRootObject = new GameObject("StageRoot");
            stageRootObject.transform.SetParent(panelObject.transform, false);
            Transform stageRoot = stageRootObject.transform;

            var cameraObject = new GameObject("RenderCamera");
            cameraObject.transform.SetParent(stageRoot, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;

            UI3DStageConfig config = CreateConfig(name + ".stage", tierCount);
            UIEmbedded3DPanel panel = panelObject.AddComponent<UIEmbedded3DPanel>();
            trackedPanels.Add(panel);
            var serialized = new SerializedObject(panel);
            serialized.FindProperty("subCanvas").objectReferenceValue = subCanvas;
            serialized.FindProperty("displaySurface").objectReferenceValue = display;
            serialized.FindProperty("renderCamera").objectReferenceValue = camera;
            serialized.FindProperty("stageRoot").objectReferenceValue = stageRoot;
            if (assignConfig)
            {
                serialized.FindProperty("stageConfig").objectReferenceValue = config;
            }

            serialized.FindProperty("preferredTierIndex").intValue = preferredTierIndex;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return new TestRig
            {
                Root = rootObject,
                Host = host,
                Config = config,
                Panel = panel,
            };
        }

        private UI3DStageConfig CreateConfig(string stageId, int tierCount)
        {
            UI3DStageConfig config = ScriptableObject.CreateInstance<UI3DStageConfig>();
            cleanupObjects.Add(config);
            var serialized = new SerializedObject(config);
            serialized.FindProperty("stageId").stringValue = stageId;
            SerializedProperty tiers = serialized.FindProperty("textureTiers");
            tiers.arraySize = tierCount;
            for (int index = 0; index < tierCount; index++)
            {
                SerializedProperty tier = tiers.GetArrayElementAtIndex(index);
                tier.FindPropertyRelative("width").intValue = 64 * (index + 1);
                tier.FindPropertyRelative("height").intValue = 36 * (index + 1);
                tier.FindPropertyRelative("depth").intValue = index == 0 ? 16 : 24;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static GameObject CreateCube(
            string name,
            Transform parent,
            Vector3 localPosition,
            int layer = 0)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.layer = layer;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            return cube;
        }

        private static Vector2 WorldScreen(RectTransform area, Vector2 local)
        {
            return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
        }

        private static Vector2 ScreenForU(Rect rect, float u, RectTransform area)
        {
            Vector2 local = new Vector2(rect.xMin + rect.width * u, rect.center.y);
            return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
        }

        private static PointerEventData CreateEvent(
            int pointerId,
            PointerEventData.InputButton button,
            Vector2 position)
        {
            return CreateEvent(pointerId, button, position, Vector2.zero);
        }

        private static PointerEventData CreateEvent(
            int pointerId,
            PointerEventData.InputButton button,
            Vector2 position,
            Vector2 delta)
        {
            return new PointerEventData(null)
            {
                pointerId = pointerId,
                button = button,
                position = position,
                delta = delta,
            };
        }

        private static PointerEventData CreateEventScroll(Vector2 position, Vector2 scrollDelta)
        {
            return new PointerEventData(null)
            {
                position = position,
                scrollDelta = scrollDelta,
            };
        }

        private static void SetConfig(TestRig rig, UI3DStageConfig config)
        {
            SetObjectReference(rig.Panel, "stageConfig", config);
        }

        private static void InvokeLifecycle(
            UnityEngine.Object target,
            string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, null);
        }

        private static void SetInt(
            UnityEngine.Object target,
            string property,
            int value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectReference(
            UnityEngine.Object target,
            string property,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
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

        private sealed class TestRig
        {
            public GameObject Root;
            public UI3DStageHost Host;
            public UI3DStageConfig Config;
            public UIEmbedded3DPanel Panel;
        }

        private sealed class CompositeHandler : IUIStage3DPointerHandler
        {
            private readonly IUIStage3DPointerHandler first;
            private readonly IUIStage3DPointerHandler second;

            public CompositeHandler(IUIStage3DPointerHandler first, IUIStage3DPointerHandler second)
            {
                this.first = first;
                this.second = second;
            }

            public void OnStagePointer(in StagePointerEvent pointerEvent)
            {
                first.OnStagePointer(in pointerEvent);
                second.OnStagePointer(in pointerEvent);
            }
        }

        private sealed class PinchGestureHandler : IUIStage3DPointerHandler
        {
            private int firstPointerId = int.MinValue;
            private int secondPointerId = int.MinValue;
            private Vector2 firstScreenPosition;
            private Vector2 secondScreenPosition;
            private float initialSpan;

            public float LastScaleRatio { get; private set; }

            public void OnStagePointer(in StagePointerEvent pointerEvent)
            {
                if (pointerEvent.Phase == Stage3DPointerPhase.Down)
                {
                    if (pointerEvent.PointerId == firstPointerId)
                    {
                        firstScreenPosition = pointerEvent.ScreenPosition;
                        return;
                    }

                    if (pointerEvent.PointerId == secondPointerId)
                    {
                        secondScreenPosition = pointerEvent.ScreenPosition;
                        return;
                    }

                    if (firstPointerId == int.MinValue)
                    {
                        firstPointerId = pointerEvent.PointerId;
                        firstScreenPosition = pointerEvent.ScreenPosition;
                    }
                    else if (secondPointerId == int.MinValue)
                    {
                        secondPointerId = pointerEvent.PointerId;
                        secondScreenPosition = pointerEvent.ScreenPosition;
                        float span = Vector2.Distance(firstScreenPosition, secondScreenPosition);
                        if (span > 0.001f)
                        {
                            initialSpan = span;
                            LastScaleRatio = 1f;
                        }
                    }

                    return;
                }

                if (pointerEvent.Phase == Stage3DPointerPhase.Up
                    || pointerEvent.Phase == Stage3DPointerPhase.Cancel)
                {
                    if (pointerEvent.PointerId == firstPointerId)
                    {
                        firstPointerId = secondPointerId;
                        firstScreenPosition = secondScreenPosition;
                        secondPointerId = int.MinValue;
                        initialSpan = 0f;
                        LastScaleRatio = 1f;
                    }
                    else if (pointerEvent.PointerId == secondPointerId)
                    {
                        secondPointerId = int.MinValue;
                        initialSpan = 0f;
                        LastScaleRatio = 1f;
                    }

                    return;
                }

                if (pointerEvent.Phase != Stage3DPointerPhase.Move
                    && pointerEvent.Phase != Stage3DPointerPhase.Drag)
                {
                    return;
                }

                if (initialSpan <= 0.001f)
                {
                    return;
                }

                if (pointerEvent.PointerId == firstPointerId)
                {
                    firstScreenPosition = pointerEvent.ScreenPosition;
                }
                else if (pointerEvent.PointerId == secondPointerId)
                {
                    secondScreenPosition = pointerEvent.ScreenPosition;
                }
                else
                {
                    return;
                }

                LastScaleRatio = Vector2.Distance(firstScreenPosition, secondScreenPosition) / initialSpan;
            }
        }

        private sealed class RecordingHandler : IUIStage3DPointerHandler
        {
            public readonly List<StagePointerEvent> Events = new List<StagePointerEvent>();

            public void OnStagePointer(in StagePointerEvent pointerEvent)
            {
                Events.Add(pointerEvent);
            }
        }

        private sealed class RecordingHandlerBehaviour : MonoBehaviour, IUIStage3DPointerHandler
        {
            public readonly List<StagePointerEvent> Events = new List<StagePointerEvent>();

            public void OnStagePointer(in StagePointerEvent pointerEvent)
            {
                Events.Add(pointerEvent);
            }
        }

        private sealed class RecordingStageLogWriter : ILogWriter
        {
            public readonly List<KeyValuePair<LogSeverity, string>> Errors =
                new List<KeyValuePair<LogSeverity, string>>();
            public string LastCategory;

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
                LastCategory = category;
                Errors.Add(new KeyValuePair<LogSeverity, string>(severity, message));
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
        }
    }
}
