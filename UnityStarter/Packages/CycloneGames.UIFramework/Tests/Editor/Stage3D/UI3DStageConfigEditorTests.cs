using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.TestTools;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UI3DStageConfigEditorTests
    {
        private static readonly string[] ExpectedBoundPropertyPaths =
        {
            "stageId",
            "stageModelPrefab",
            "fieldOfView",
            "nearClipPlane",
            "farClipPlane",
            "clearFlags",
            "backgroundColor",
            "lighting.applyToKeyLight",
            "lighting.keyLightColor",
            "lighting.keyLightIntensity",
            "lighting.keyLightEulerAngles",
            "lighting.keyLightShadows",
            "volume.enabled",
            "volume.weight",
            "volume.priority",
            "textureTiers",
            "antiAliasing",
            "useHdrFormat",
            "refreshMode",
            "refreshIntervalFrames",
            "maxActiveInstances",
            "overflowPolicy",
            "idleTextureRetentionPerTier",
        };

        private readonly List<UnityEngine.Object> _ownedObjects = new List<UnityEngine.Object>(32);
        private readonly List<EditorWindow> _ownedWindows = new List<EditorWindow>(8);

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < _ownedWindows.Count; index++)
            {
                if (_ownedWindows[index] != null)
                {
                    _ownedWindows[index].Close();
                }
            }

            _ownedWindows.Clear();

            for (int index = _ownedObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object obj = _ownedObjects[index];
                if (obj == null)
                {
                    continue;
                }

                if (obj is EditorWindow window)
                {
                    window.Close();
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(obj);
            }

            _ownedObjects.Clear();
        }

        [Test]
        public void CreateEditor_SingleAndMulti_ReturnsCustomEditorWithAllPropertiesBound()
        {
            UI3DStageConfig first = Track(CreateValidConfig("First"));
            UI3DStageConfig second = Track(CreateValidConfig("Second"));

            UI3DStageConfigEditor singleEditor = Track(UnityEditor.Editor.CreateEditor(first) as UI3DStageConfigEditor);
            Assert.That(singleEditor, Is.Not.Null);
            Assert.That(singleEditor.serializedObject, Is.Not.Null);

            UI3DStageConfigEditor multiEditor = Track(
                UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { first, second }) as UI3DStageConfigEditor);
            Assert.That(multiEditor, Is.Not.Null);
            Assert.That(multiEditor.serializedObject.isEditingMultipleObjects, Is.True);

            AssertBoundProperties(singleEditor);
            AssertBoundProperties(multiEditor);
        }

        [Test]
        public void SerializedPropertyPaths_MatchEverySerializedFieldIncludingNestedGroups()
        {
            UI3DStageConfig config = Track(CreateValidConfig("Paths"));
            var serialized = new SerializedObject(config);
            for (int index = 0; index < ExpectedBoundPropertyPaths.Length; index++)
            {
                Assert.That(
                    serialized.FindProperty(ExpectedBoundPropertyPaths[index]),
                    Is.Not.Null,
                    ExpectedBoundPropertyPaths[index]);
            }

            Assert.That(serialized.FindProperty("lighting"), Is.Not.Null);
            Assert.That(serialized.FindProperty("volume"), Is.Not.Null);

            int serializedFieldCount = 0;
            foreach (FieldInfo fieldInfo in typeof(UI3DStageConfig).GetFields(
                BindingFlags.Instance | BindingFlags.NonPublic))
            {
                if (fieldInfo.GetCustomAttribute<SerializeField>() != null)
                {
                    serializedFieldCount++;
                }
            }

            Assert.That(serializedFieldCount, Is.EqualTo(17));
            Assert.That(ExpectedBoundPropertyPaths.Length, Is.EqualTo(23));
        }

        [Test]
        public void EditorSource_UsesAllowedApisAndEnglishText()
        {
            string editorAsmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(
                "CycloneGames.UIFramework.Editor");
            string editorSourcePath = Path.Combine(
                Path.GetDirectoryName(editorAsmdef),
                "InspectorDrawer",
                "UI3DStageConfigEditor.cs");
            Assert.That(File.Exists(editorSourcePath), Is.True, editorSourcePath);
            string source = File.ReadAllText(editorSourcePath);

            string[] forbiddenTokens =
            {
                "System.Linq",
                "Enum.IsDefined",
                "async void",
                "public const",
                "using static",
                "TODO",
            };
            for (int index = 0; index < forbiddenTokens.Length; index++)
            {
                StringAssert.DoesNotContain(forbiddenTokens[index], source);
            }

            Assert.That(Regex.IsMatch(source, @"[A-Za-z]:[\\/]"), Is.False);
            Assert.That(Regex.IsMatch(source, "[\\u4e00-\\u9fff]"), Is.False);
        }

        [Test]
        public void OptionIndexMaps_RoundTripValidValuesAndRejectUnknown()
        {
            Assert.AreEqual(0, UI3DStageConfigEditor.MapClearFlagsToOptionIndex((int)CameraClearFlags.SolidColor));
            Assert.AreEqual(1, UI3DStageConfigEditor.MapClearFlagsToOptionIndex((int)CameraClearFlags.Depth));
            Assert.AreEqual(2, UI3DStageConfigEditor.MapClearFlagsToOptionIndex((int)CameraClearFlags.Nothing));
            Assert.AreEqual(-1, UI3DStageConfigEditor.MapClearFlagsToOptionIndex((int)CameraClearFlags.Skybox));
            Assert.AreEqual(-1, UI3DStageConfigEditor.MapClearFlagsToOptionIndex(99));

            Assert.AreEqual(0, UI3DStageConfigEditor.MapDepthToOptionIndex(0));
            Assert.AreEqual(1, UI3DStageConfigEditor.MapDepthToOptionIndex(16));
            Assert.AreEqual(2, UI3DStageConfigEditor.MapDepthToOptionIndex(24));
            Assert.AreEqual(-1, UI3DStageConfigEditor.MapDepthToOptionIndex(32));

            Assert.AreEqual(0, UI3DStageConfigEditor.MapAntiAliasingToOptionIndex(1));
            Assert.AreEqual(1, UI3DStageConfigEditor.MapAntiAliasingToOptionIndex(2));
            Assert.AreEqual(2, UI3DStageConfigEditor.MapAntiAliasingToOptionIndex(4));
            Assert.AreEqual(3, UI3DStageConfigEditor.MapAntiAliasingToOptionIndex(8));
            Assert.AreEqual(-1, UI3DStageConfigEditor.MapAntiAliasingToOptionIndex(3));
        }

        [Test]
        public void EstimateHelpers_ComputeExactMemoryAspectAndClampInvalidInputs()
        {
            Assert.AreEqual(512L * 288L * 7L, UI3DStageConfigEditor.EstimateSingleSampleBytes(512, 288, 24, false));
            Assert.AreEqual(512L * 288L * 11L, UI3DStageConfigEditor.EstimateSingleSampleBytes(512, 288, 24, true));
            Assert.AreEqual(512L * 288L * 4L, UI3DStageConfigEditor.EstimateSingleSampleBytes(512, 288, 0, false));
            Assert.AreEqual(0L, UI3DStageConfigEditor.EstimateSingleSampleBytes(0, 288, 24, false));
            Assert.AreEqual(
                4L * 512L * 288L * 11L,
                UI3DStageConfigEditor.EstimateTierBytes(512, 288, 24, 4, true));
            Assert.AreEqual(
                UI3DStageConfigEditor.EstimateTierBytes(512, 288, 24, 1, false),
                UI3DStageConfigEditor.EstimateTierBytes(512, 288, 24, 3, false));

            Assert.AreEqual(32, UI3DStageConfigEditor.ComputeGcd(512, 288));
            Assert.AreEqual(120, UI3DStageConfigEditor.ComputeGcd(1920, 1080));
            Assert.AreEqual(16, UI3DStageConfigEditor.ComputeGcd(0, 16));
        }

        [Test]
        public void ApplyPreset_AllPresetsProduceExpectedTiersAndPassValidation()
        {
            UI3DStageConfig config = Track(CreateValidConfig("PresetHost"));
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.P360p);
            AssertTier(config, 0, 640, 360, 24);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));
            Assert.That(config.IsValid, Is.True);

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.P540p);
            AssertTier(config, 0, 960, 540, 24);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.P720p);
            AssertTier(config, 0, 1280, 720, 24);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.P1080p);
            AssertTier(config, 0, 1920, 1080, 24);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.Default16To9);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(3));
            AssertTier(config, 0, 512, 288, 24);
            AssertTier(config, 1, 768, 432, 24);
            AssertTier(config, 2, 1024, 576, 24);
            Assert.That(config.IsValid, Is.True);
        }

        [Test]
        public void ApplyPreset_MultiObject_SingleUndoAndRedoRestoreAllTargets()
        {
            UI3DStageConfig first = Track(CreateValidConfig("MultiA"));
            UI3DStageConfig second = Track(CreateValidConfig("MultiB"));
            SetTiersWithoutUndo(first, new[] { new UI3DStageTextureTier(320, 180, 16) });
            SetTiersWithoutUndo(second, new[]
            {
                new UI3DStageTextureTier(512, 288, 24),
                new UI3DStageTextureTier(640, 360, 0),
            });

            UI3DStageConfigEditor editor = Track(
                UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { first, second }) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            editor.ApplyPreset(UI3DStageConfigEditor.StageTierPreset.P1080p);
            AssertTier(first, 0, 1920, 1080, 24);
            AssertTier(second, 0, 1920, 1080, 24);
            Assert.That(first.TextureTiers.Length, Is.EqualTo(1));
            Assert.That(second.TextureTiers.Length, Is.EqualTo(1));

            Undo.PerformUndo();
            Assert.That(first.TextureTiers.Length, Is.EqualTo(1));
            AssertTier(first, 0, 320, 180, 16);
            Assert.That(second.TextureTiers.Length, Is.EqualTo(2));
            AssertTier(second, 0, 512, 288, 24);
            AssertTier(second, 1, 640, 360, 0);

            Undo.PerformRedo();
            AssertTier(first, 0, 1920, 1080, 24);
            AssertTier(second, 0, 1920, 1080, 24);
            Assert.That(second.TextureTiers.Length, Is.EqualTo(1));
        }

        [Test]
        public void AddTier_AppendsNonDuplicateValidTierAndSeparatesUndoGroups()
        {
            UI3DStageConfig config = Track(CreateValidConfig("AddHost"));
            SetTiersWithoutUndo(config, new[] { new UI3DStageTextureTier(512, 288, 24) });
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            editor.AddTier();
            editor.AddTier();
            Assert.That(config.TextureTiers.Length, Is.EqualTo(3));
            Assert.That(config.IsValid, Is.True);

            Undo.PerformUndo();
            Assert.That(config.TextureTiers.Length, Is.EqualTo(2));
            Undo.PerformUndo();
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));

            SetTiersWithoutUndo(config, Array.Empty<UI3DStageTextureTier>());
            Assert.That(config.IsValid, Is.False);
            editor.AddTier();
            Assert.That(config.TextureTiers.Length, Is.EqualTo(1));
            Assert.That(config.IsValid, Is.True);
        }

        [Test]
        public void RemoveTierAt_ProtectsLastTierPerTargetAndUndoRestores()
        {
            UI3DStageConfig single = Track(CreateValidConfig("SingleRemove"));
            SetTiersWithoutUndo(single, new[]
            {
                new UI3DStageTextureTier(512, 288, 24),
                new UI3DStageTextureTier(640, 360, 16),
            });
            UI3DStageConfigEditor singleEditor = Track(UnityEditor.Editor.CreateEditor(single) as UI3DStageConfigEditor);
            Assert.That(singleEditor, Is.Not.Null);

            singleEditor.RemoveTierAt(0);
            Assert.That(single.TextureTiers.Length, Is.EqualTo(1));
            AssertTier(single, 0, 640, 360, 16);
            singleEditor.RemoveTierAt(0);
            Assert.That(single.TextureTiers.Length, Is.EqualTo(1));
            Undo.PerformUndo();
            Assert.That(single.TextureTiers.Length, Is.EqualTo(2));
            Undo.PerformUndo();
            Assert.That(single.TextureTiers.Length, Is.EqualTo(2));

            UI3DStageConfig oneTier = Track(CreateValidConfig("OneTier"));
            UI3DStageConfig threeTiers = Track(CreateValidConfig("ThreeTiers"));
            SetTiersWithoutUndo(oneTier, new[] { new UI3DStageTextureTier(128, 72, 0) });
            SetTiersWithoutUndo(threeTiers, new[]
            {
                new UI3DStageTextureTier(512, 288, 24),
                new UI3DStageTextureTier(640, 360, 24),
                new UI3DStageTextureTier(1024, 576, 24),
            });
            UI3DStageConfigEditor multiEditor = Track(
                UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { oneTier, threeTiers }) as UI3DStageConfigEditor);
            Assert.That(multiEditor, Is.Not.Null);

            multiEditor.RemoveTierAt(0);
            Assert.That(oneTier.TextureTiers.Length, Is.EqualTo(1));
            AssertTier(oneTier, 0, 128, 72, 0);
            Assert.That(threeTiers.TextureTiers.Length, Is.EqualTo(2));
            AssertTier(threeTiers, 0, 640, 360, 24);

            Undo.PerformUndo();
            Assert.That(oneTier.TextureTiers.Length, Is.EqualTo(1));
            Assert.That(threeTiers.TextureTiers.Length, Is.EqualTo(3));
        }

        [Test]
        public void RemoveDuplicates_KeepsFirstOccurrenceOrderAndUndoRestores()
        {
            UI3DStageConfig config = Track(CreateValidConfig("Dedup"));
            SetTiersWithoutUndo(config, new[]
            {
                new UI3DStageTextureTier(512, 288, 24),
                new UI3DStageTextureTier(640, 360, 16),
                new UI3DStageTextureTier(512, 288, 24),
                new UI3DStageTextureTier(640, 360, 16),
                new UI3DStageTextureTier(1024, 576, 24),
            });
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            Assert.That(editor.HasDuplicateTiers, Is.True);
            Assert.AreEqual("Duplicate of tier #1", editor.GetTierDuplicateText(2));
            Assert.AreEqual("Duplicate of tier #2", editor.GetTierDuplicateText(3));
            Assert.AreEqual(string.Empty, editor.GetTierDuplicateText(1));

            editor.RemoveDuplicates();
            Assert.That(editor.HasDuplicateTiers, Is.False);
            Assert.That(config.TextureTiers.Length, Is.EqualTo(3));
            AssertTier(config, 0, 512, 288, 24);
            AssertTier(config, 1, 640, 360, 16);
            AssertTier(config, 2, 1024, 576, 24);
            Assert.That(config.IsValid, Is.True);

            Undo.PerformUndo();
            Assert.That(config.TextureTiers.Length, Is.EqualTo(5));
            Assert.That(editor.HasDuplicateTiers, Is.True);
        }

        [Test]
        public void PopupApplyMethods_ValidateInputsAndUndoAcrossMultipleTargets()
        {
            UI3DStageConfig first = Track(CreateValidConfig("PopupA"));
            UI3DStageConfig second = Track(CreateValidConfig("PopupB"));
            UI3DStageConfigEditor editor = Track(
                UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { first, second }) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            Assert.IsFalse(editor.ApplyClearFlags((int)CameraClearFlags.Skybox));
            Assert.That(first.ClearFlags, Is.EqualTo(CameraClearFlags.SolidColor));

            Assert.IsTrue(editor.ApplyClearFlags((int)CameraClearFlags.Depth));
            Assert.AreEqual(CameraClearFlags.Depth, first.ClearFlags);
            Assert.AreEqual(CameraClearFlags.Depth, second.ClearFlags);
            Undo.PerformUndo();
            Assert.AreEqual(CameraClearFlags.SolidColor, first.ClearFlags);
            Assert.AreEqual(CameraClearFlags.SolidColor, second.ClearFlags);

            Assert.IsFalse(editor.ApplyAntiAliasing(3));
            Assert.IsTrue(editor.ApplyAntiAliasing(4));
            Assert.AreEqual(4, first.AntiAliasing);
            Assert.AreEqual(4, second.AntiAliasing);
            Undo.PerformUndo();
            Assert.AreEqual(1, first.AntiAliasing);
            Assert.AreEqual(1, second.AntiAliasing);

            Assert.IsFalse(editor.ApplyTierDepth(0, 32));
            Assert.IsFalse(editor.ApplyTierDepth(99, 16));
            Assert.IsTrue(editor.ApplyTierDepth(0, 16));
            Assert.AreEqual(16, first.TextureTiers[0].depth);
            Assert.AreEqual(16, second.TextureTiers[0].depth);
            Undo.PerformUndo();
            Assert.AreEqual(24, first.TextureTiers[0].depth);
            Assert.AreEqual(24, second.TextureTiers[0].depth);
        }

        [Test]
        public void DerivedTierSummary_IncludesAspectRatioMemoryHdrAndMsaa()
        {
            UI3DStageConfig config = Track(CreateValidConfig("Summary"));
            config = SetTierDataForSummary(config);
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            StringAssert.Contains("16:9", editor.GetTierSummaryText(0));
            StringAssert.Contains("MB", editor.GetTierSummaryText(0));
            StringAssert.Contains("MSAA 4x", editor.GetTierSummaryText(0));
            StringAssert.Contains("HDR", editor.GetTierSummaryText(0));
        }

        [Test]
        public void UiWindowConfigurationAndEditor_HygieneChecksPassTogether()
        {
            Assert.That(typeof(UI3DStageConfigEditor).GetCustomAttributes(typeof(CustomEditor), false).Length,
                Is.EqualTo(1));
            Assert.That(typeof(UI3DStageConfigEditor).GetCustomAttributes(typeof(CanEditMultipleObjects), false).Length,
                Is.EqualTo(1));
            Assert.That(typeof(UI3DStageConfigEditor).IsSealed, Is.True);
        }

        [UnityTest]
        public IEnumerator OnInspectorGUI_ValidConfig_CompletesRealLayoutAndRepaint()
        {
            UI3DStageConfig config = Track(CreateValidConfig("GuiValid"));
            GameObject model = Track(new GameObject("StageModelPrefabFixture", typeof(MeshRenderer)));
            model.hideFlags = HideFlags.HideAndDontSave;
            config = SetModelPrefabWithoutUndo(config, model);
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            yield return PumpWindow(editor, 440f);

            Assert.AreEqual(0, editor.ValidationErrorCount);
            Assert.IsTrue(editor.LastDrawCompleted);
            yield return CloseOwnedWindowsAndSettle();
        }

        [UnityTest]
        public IEnumerator OnInspectorGUI_InvalidConfig_AggregatesAllErrorsAndDuplicatesInRealGui()
        {
            UI3DStageConfig config = Track(CreateValidConfig("GuiInvalid"));
            SetInvalidFieldsWithoutUndo(config);
            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            yield return PumpWindow(editor, 440f);

            var expectedErrors = new List<string>();
            config.Validate(expectedErrors);
            Assert.That(expectedErrors.Count, Is.GreaterThanOrEqualTo(10));
            Assert.AreEqual(expectedErrors.Count, editor.ValidationErrorCount);
            IReadOnlyList<string> reported = editor.ValidationErrors;
            foreach (string expected in expectedErrors)
            {
                bool found = false;
                for (int index = 0; index < reported.Count; index++)
                {
                    if (string.Equals(reported[index], expected, StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }

                Assert.That(found, Is.True, expected);
            }

            Assert.That(editor.HasDuplicateTiers, Is.True);
            StringAssert.Contains("Duplicate of tier #1", editor.GetTierDuplicateText(1));
            Assert.IsTrue(editor.LastDrawCompleted);
            yield return CloseOwnedWindowsAndSettle();
        }

        [UnityTest]
        public IEnumerator OnInspectorGUI_MultiObjectMixedValues_CompletesRealLayoutAndRepaint()
        {
            UI3DStageConfig first = Track(CreateValidConfig("MixedA"));
            UI3DStageConfig second = Track(CreateValidConfig("MixedB"));
            SetMixedValuesWithoutUndo(first, second);

            UI3DStageConfigEditor editor = Track(
                UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { first, second }) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            yield return PumpWindow(editor, 380f);

            Assert.IsTrue(editor.LastDrawCompleted);
            yield return CloseOwnedWindowsAndSettle();
        }

        [UnityTest]
        public IEnumerator OnInspectorGUI_NarrowWidthAndDisabledBranches_CompleteRealLayoutAndRepaint()
        {
            UI3DStageConfig config = Track(CreateValidConfig("Narrow"));

            SetFieldWithoutUndo(config, "clearFlags", CameraClearFlags.Depth);
            SetFieldWithoutUndo(config, "antiAliasing", 8);
            SetFieldWithoutUndo(config, "useHdrFormat", true);
            var lighting = config.Lighting;
            lighting.applyToKeyLight = false;
            SetFieldWithoutUndo(config, "lighting", lighting);
            var volume = config.Volume;
            volume.enabled = false;
            SetFieldWithoutUndo(config, "volume", volume);
            SetFieldWithoutUndo(config, "refreshMode", UI3DStageRefreshMode.Continuous);

            UI3DStageConfigEditor editor = Track(UnityEditor.Editor.CreateEditor(config) as UI3DStageConfigEditor);
            Assert.That(editor, Is.Not.Null);

            yield return PumpWindow(editor, 280f);
            Assert.IsTrue(editor.LastDrawCompleted);

            SetFieldWithoutUndo(config, "refreshMode", UI3DStageRefreshMode.FrameLimited);
            SetFieldWithoutUndo(config, "overflowPolicy", UI3DStageOverflowPolicy.Queue);
            yield return PumpWindow(editor, 320f);
            Assert.IsTrue(editor.LastDrawCompleted);
            yield return CloseOwnedWindowsAndSettle();
        }

        private IEnumerator PumpWindow(UI3DStageConfigEditor editor, float width)
        {
            var host = InspectorSmokeTestHostWindow.ShowFor(editor, width, 900f);
            _ownedWindows.Add(host);
            for (int frame = 0; frame < 120; frame++)
            {
                if (host.LastException != null
                    || (host.CompletedLayoutCount >= 1 && host.CompletedRepaintCount >= 2))
                {
                    break;
                }

                host.Repaint();
                yield return null;
            }

            Assert.That(
                host.LastException,
                Is.Null,
                host.LastException != null ? host.LastException.ToString() : string.Empty);
            Assert.That(host.CompletedRepaintCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(host.CompletedLayoutCount, Is.GreaterThanOrEqualTo(1));
        }

        private IEnumerator CloseOwnedWindowsAndSettle()
        {
            for (int index = 0; index < _ownedWindows.Count; index++)
            {
                if (_ownedWindows[index] != null)
                {
                    _ownedWindows[index].Close();
                }
            }

            _ownedWindows.Clear();
            yield return null;
            yield return null;
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _ownedObjects.Add(obj);
            return obj;
        }

        private static UI3DStageConfig CreateValidConfig(string stageId)
        {
            var config = ScriptableObject.CreateInstance<UI3DStageConfig>();
            SetFieldWithoutUndo(config, "stageId", stageId);
            return config;
        }

        private static UI3DStageConfig SetModelPrefabWithoutUndo(UI3DStageConfig config, GameObject model)
        {
            SetFieldWithoutUndo(config, "stageModelPrefab", model);
            return config;
        }

        private UI3DStageConfig SetTierDataForSummary(UI3DStageConfig config)
        {
            SetFieldWithoutUndo(config, "antiAliasing", 4);
            SetFieldWithoutUndo(config, "useHdrFormat", true);
            SetTiersWithoutUndo(config, new[] { new UI3DStageTextureTier(1280, 720, 24) });
            return config;
        }

        private static void SetFieldWithoutUndo(UI3DStageConfig config, string fieldName, object value)
        {
            TestReflection.SetField(config, fieldName, value);
            EditorUtility.SetDirty(config);
        }

        private static void SetTiersWithoutUndo(UI3DStageConfig config, UI3DStageTextureTier[] tiers)
        {
            TestReflection.SetField(config, "textureTiers", tiers);
        }

        private static void AssertBoundProperties(UI3DStageConfigEditor editor)
        {
            var paths = new HashSet<string>();
            foreach (FieldInfo field in typeof(UI3DStageConfigEditor).GetFields(
                BindingFlags.Instance | BindingFlags.NonPublic))
            {
                if (field.DeclaringType != typeof(UI3DStageConfigEditor)
                    || field.FieldType != typeof(SerializedProperty))
                {
                    continue;
                }

                var property = field.GetValue(editor) as SerializedProperty;
                Assert.That(property, Is.Not.Null, field.Name + " must be bound in OnEnable");
                Assert.That(property.propertyPath, Is.Not.Empty, field.Name);
                paths.Add(property.propertyPath);
            }

            Assert.That(paths.Count, Is.EqualTo(ExpectedBoundPropertyPaths.Length));
            for (int index = 0; index < ExpectedBoundPropertyPaths.Length; index++)
            {
                Assert.That(paths.Contains(ExpectedBoundPropertyPaths[index]), Is.True, ExpectedBoundPropertyPaths[index]);
            }
        }

        private static void AssertTier(UI3DStageConfig config, int index, int width, int height, int depth)
        {
            UI3DStageTextureTier tier = config.TextureTiers[index];
            Assert.AreEqual(width, tier.width, "width at " + index);
            Assert.AreEqual(height, tier.height, "height at " + index);
            Assert.AreEqual(depth, tier.depth, "depth at " + index);
        }

        private static void SetInvalidFieldsWithoutUndo(UI3DStageConfig config)
        {
            SetFieldWithoutUndo(config, "stageId", "  bad  ");
            SetFieldWithoutUndo(config, "fieldOfView", 200f);
            SetFieldWithoutUndo(config, "nearClipPlane", 5f);
            SetFieldWithoutUndo(config, "farClipPlane", 2f);
            SetFieldWithoutUndo(config, "clearFlags", CameraClearFlags.Skybox);
            SetFieldWithoutUndo(config, "antiAliasing", 3);
            SetFieldWithoutUndo(config, "refreshMode", (UI3DStageRefreshMode)9);
            SetFieldWithoutUndo(config, "refreshIntervalFrames", 0);
            SetFieldWithoutUndo(config, "maxActiveInstances", 0);
            SetFieldWithoutUndo(config, "overflowPolicy", (UI3DStageOverflowPolicy)9);
            SetFieldWithoutUndo(config, "idleTextureRetentionPerTier", 99);
            var volume = config.Volume;
            volume.weight = 4f;
            volume.priority = 500;
            SetFieldWithoutUndo(config, "volume", volume);
            SetTiersWithoutUndo(config, new[]
            {
                new UI3DStageTextureTier(4, 5000, 32),
                new UI3DStageTextureTier(4, 5000, 32),
            });
        }

        private static void SetMixedValuesWithoutUndo(UI3DStageConfig first, UI3DStageConfig second)
        {
            SetFieldWithoutUndo(first, "clearFlags", CameraClearFlags.SolidColor);
            SetFieldWithoutUndo(second, "clearFlags", CameraClearFlags.Depth);
            SetFieldWithoutUndo(first, "antiAliasing", 1);
            SetFieldWithoutUndo(second, "antiAliasing", 4);
            SetFieldWithoutUndo(first, "refreshMode", UI3DStageRefreshMode.Continuous);
            SetFieldWithoutUndo(second, "refreshMode", UI3DStageRefreshMode.FrameLimited);
            var firstLighting = first.Lighting;
            firstLighting.applyToKeyLight = true;
            var secondLighting = second.Lighting;
            secondLighting.applyToKeyLight = false;
            SetFieldWithoutUndo(first, "lighting", firstLighting);
            SetFieldWithoutUndo(second, "lighting", secondLighting);
            var firstVolume = first.Volume;
            firstVolume.enabled = true;
            var secondVolume = second.Volume;
            secondVolume.enabled = false;
            SetFieldWithoutUndo(first, "volume", firstVolume);
            SetFieldWithoutUndo(second, "volume", secondVolume);
            SetTiersWithoutUndo(first, new[] { new UI3DStageTextureTier(512, 288, 24) });
            SetTiersWithoutUndo(second, new[]
            {
                new UI3DStageTextureTier(640, 360, 24),
                new UI3DStageTextureTier(640, 360, 24),
            });
        }
    }
}
