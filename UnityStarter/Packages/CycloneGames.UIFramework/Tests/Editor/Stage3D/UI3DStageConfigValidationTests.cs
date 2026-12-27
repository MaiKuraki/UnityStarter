using System;
using System.Collections.Generic;
using System.Reflection;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UI3DStageConfigValidationTests
    {
        private const string StageIdError = "Stage id must be a non-empty trimmed string.";
        private const string ModelError = "Stage model prefab must contain a visual Renderer.";
        private const string FovError = "Stage field of view must be within (0, 180).";
        private const string NearError = "Stage near clip plane must be positive.";
        private const string FarError = "Stage far clip plane must be greater than the near clip plane.";
        private const string ClearFlagsError = "Stage clear flags must be SolidColor, Depth or Nothing.";
        private const string VolumeError = "Stage volume weight must be within 0..1 and priority within -100..100.";
        private const string LightingError = "Stage lighting settings are invalid.";
        private const string TierEmptyError = "Stage must declare at least one RenderTexture tier.";
        private const string TierDepthError = "Stage texture tier depth must be 0, 16 or 24.";
        private const string TierDimensionError = "Stage texture tier dimensions must be within 16..4096.";
        private const string TierDuplicateError = "Stage texture tiers must be unique.";
        private const string MsaaError = "Stage anti-aliasing must be 1, 2, 4 or 8.";
        private const string RefreshModeError = "Stage refresh mode is invalid.";
        private const string RefreshIntervalError = "Stage refresh interval must be within 1..120 frames.";
        private const string BudgetError = "Stage active instance budget must be within 1..64.";
        private const string OverflowError = "Stage overflow policy is invalid.";
        private const string RetentionError = "Stage idle texture retention per tier must be within 0..8.";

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
        public void PlainScriptableObject_DefaultConfig_IsValidAndSelfContained()
        {
            UI3DStageConfig config = CreateValidConfig();

            Assert.That(typeof(UI3DStageConfig).BaseType, Is.EqualTo(typeof(ScriptableObject)));
            Assert.That(typeof(UI3DStageConfig).IsSealed, Is.False);
            var menu = (CreateAssetMenuAttribute)Attribute.GetCustomAttribute(
                typeof(UI3DStageConfig),
                typeof(CreateAssetMenuAttribute));
            Assert.That(menu, Is.Not.Null);
            Assert.That(menu.menuName, Is.EqualTo("CycloneGames/UIFramework/3D Stage Config"));

            Assert.That(typeof(UI3DStageConfig).GetFields(
                BindingFlags.Instance | BindingFlags.Public), Is.Empty);
            FieldInfo[] declaredFields = typeof(UI3DStageConfig).GetFields(
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            int serializedCount = 0;
            for (int i = 0; i < declaredFields.Length; i++)
            {
                if (Attribute.IsDefined(declaredFields[i], typeof(SerializeField)))
                {
                    serializedCount++;
                }
            }

            Assert.That(serializedCount, Is.EqualTo(17));

            Assert.That(config.IsValid, Is.True);
            var errors = new List<string> { "caller-existing-entry" };
            Assert.That(config.Validate(errors), Is.True);
            Assert.That(errors.Count, Is.EqualTo(1));
            Assert.That(errors[0], Is.EqualTo("caller-existing-entry"));
            Assert.Throws<ArgumentNullException>(() => config.Validate(null));

            Assert.That(config, Is.Not.InstanceOf<MonoBehaviour>());
            Assert.That(typeof(UI3DStageConfig).GetInterfaces(), Is.Empty);
        }

        [Test]
        public void ValidBoundaryValues_AreAcceptedByBothIsValidAndValidate()
        {
            UI3DStageConfig config = CreateValidConfig();
            var errors = new List<string>();

            float[] validFovs = { 0.001f, 35f, 179.999f };
            for (int i = 0; i < validFovs.Length; i++)
            {
                SetFloatProperty(config, "fieldOfView", validFovs[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            SetFloatProperty(config, "nearClipPlane", 0.001f);
            SetFloatProperty(config, "farClipPlane", 0.002f);
            AssertValidWithZeroNewErrors(config, errors);
            SetFloatProperty(config, "nearClipPlane", 0.1f);
            SetFloatProperty(config, "farClipPlane", 20f);

            CameraClearFlags[] clearFlags =
            {
                CameraClearFlags.SolidColor,
                CameraClearFlags.Depth,
                CameraClearFlags.Nothing,
            };
            for (int i = 0; i < clearFlags.Length; i++)
            {
                SetEnumField(config, "clearFlags", clearFlags[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            int[] msaaValues = { 1, 2, 4, 8 };
            for (int i = 0; i < msaaValues.Length; i++)
            {
                SetIntProperty(config, "antiAliasing", msaaValues[i]);
                SetBoolProperty(config, "useHdrFormat", i % 2 == 1);
                AssertValidWithZeroNewErrors(config, errors);
            }

            SetTiers(config, new[]
            {
                new UI3DStageTextureTier(16, 16, 0),
                new UI3DStageTextureTier(4096, 4096, 16),
                new UI3DStageTextureTier(1024, 512, 24),
            });
            AssertValidWithZeroNewErrors(config, errors);

            SetFloatProperty(config, "volume.weight", 0f);
            SetIntProperty(config, "volume.priority", -100);
            AssertValidWithZeroNewErrors(config, errors);
            SetFloatProperty(config, "volume.weight", 1f);
            SetIntProperty(config, "volume.priority", 100);
            AssertValidWithZeroNewErrors(config, errors);

            LightShadows[] shadows = { LightShadows.None, LightShadows.Hard, LightShadows.Soft };
            for (int i = 0; i < shadows.Length; i++)
            {
                    SetPrivateStructLightingField(config, 0f, shadows[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            UI3DStageRefreshMode[] modes =
            {
                UI3DStageRefreshMode.Continuous,
                UI3DStageRefreshMode.DirtyFrame,
                UI3DStageRefreshMode.FrameLimited,
            };
            for (int i = 0; i < modes.Length; i++)
            {
                SetEnumField(config, "refreshMode", modes[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            int[] intervals = { 1, 120 };
            for (int i = 0; i < intervals.Length; i++)
            {
                SetIntProperty(config, "refreshIntervalFrames", intervals[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            int[] budgets = { 1, 64 };
            for (int i = 0; i < budgets.Length; i++)
            {
                SetIntProperty(config, "maxActiveInstances", budgets[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }

            SetEnumField(config, "overflowPolicy", UI3DStageOverflowPolicy.Reject);
            AssertValidWithZeroNewErrors(config, errors);
            SetEnumField(config, "overflowPolicy", UI3DStageOverflowPolicy.Queue);
            AssertValidWithZeroNewErrors(config, errors);

            int[] retentions = { 0, 8 };
            for (int i = 0; i < retentions.Length; i++)
            {
                SetIntProperty(config, "idleTextureRetentionPerTier", retentions[i]);
                AssertValidWithZeroNewErrors(config, errors);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(" leading")]
        [TestCase("trailing ")]
        [TestCase("\tstage")]
        [TestCase("stage\n")]
        public void StageIdBlankOrUntrimmed_IsRejected(string stageId)
        {
            UI3DStageConfig config = CreateValidConfig();
            SetField(config, "stageId", stageId);

            Assert.That(config.IsValid, Is.False);
            var errors = new List<string>();
            Assert.That(config.Validate(errors), Is.False);
            Assert.That(errors, Is.EqualTo(new[] { StageIdError }));
        }

        [TestCase("antiAliasing", 0, MsaaError)]
        [TestCase("antiAliasing", 3, MsaaError)]
        [TestCase("antiAliasing", 16, MsaaError)]
        [TestCase("antiAliasing", -2, MsaaError)]
        [TestCase("refreshIntervalFrames", 0, RefreshIntervalError)]
        [TestCase("refreshIntervalFrames", 121, RefreshIntervalError)]
        [TestCase("maxActiveInstances", 0, BudgetError)]
        [TestCase("maxActiveInstances", 65, BudgetError)]
        [TestCase("idleTextureRetentionPerTier", -1, RetentionError)]
        [TestCase("idleTextureRetentionPerTier", 9, RetentionError)]
        [TestCase("volume.priority", -101, VolumeError)]
        [TestCase("volume.priority", 101, VolumeError)]
        public void InvalidIntFields_AreRejectedWithSpecificError(
            string propertyPath,
            int value,
            string expectedError)
        {
            UI3DStageConfig config = CreateValidConfig();
            SetIntProperty(config, propertyPath, value);
            AssertSingleRuleError(config, expectedError);
        }

        [TestCase("fieldOfView", 0f, FovError)]
        [TestCase("fieldOfView", -1f, FovError)]
        [TestCase("fieldOfView", 180f, FovError)]
        [TestCase("fieldOfView", float.NaN, FovError)]
        [TestCase("fieldOfView", float.PositiveInfinity, FovError)]
        [TestCase("fieldOfView", float.NegativeInfinity, FovError)]
        [TestCase("nearClipPlane", 0f, NearError)]
        [TestCase("nearClipPlane", -0.1f, NearError)]
        [TestCase("nearClipPlane", float.NaN, NearError)]
        [TestCase("farClipPlane", 0.1f, FarError)]
        [TestCase("farClipPlane", 0.05f, FarError)]
        [TestCase("farClipPlane", float.NaN, FarError)]
        [TestCase("volume.weight", -0.01f, VolumeError)]
        [TestCase("volume.weight", 1.01f, VolumeError)]
        [TestCase("volume.weight", float.NaN, VolumeError)]
        [TestCase("lighting.keyLightIntensity", -0.01f, LightingError)]
        [TestCase("lighting.keyLightIntensity", float.NaN, LightingError)]
        [TestCase("lighting.keyLightIntensity", float.PositiveInfinity, LightingError)]
        public void InvalidFloatFields_RejectNonFiniteAndOutOfRange(
            string propertyPath,
            float value,
            string expectedError)
        {
            UI3DStageConfig config = CreateValidConfig();
            SetFloatProperty(config, propertyPath, value);
            AssertSingleRuleError(config, expectedError);
        }

        [Test]
        public void NonFiniteCameraAndLightingColorsAndEulerAngles_AreRejected()
        {
            UI3DStageConfig config = CreateValidConfig();

            SetFloatProperty(config, "backgroundColor.r", float.NaN);
            AssertSingleRuleError(
                config,
                "Stage background color must contain finite values.");

            SetFloatProperty(config, "backgroundColor.r", 0.05f);
            SetFloatProperty(config, "lighting.keyLightColor.a", float.PositiveInfinity);
            AssertSingleRuleError(config, LightingError);

            SetFloatProperty(config, "lighting.keyLightColor.a", 1f);
            SetFloatProperty(config, "lighting.keyLightEulerAngles.y", float.NaN);
            AssertSingleRuleError(config, LightingError);
        }

        [TestCase("clearFlags", CameraClearFlags.Skybox, ClearFlagsError)]
        [TestCase("clearFlags", (CameraClearFlags)99, ClearFlagsError)]
        [TestCase("refreshMode", (UI3DStageRefreshMode)(-1), RefreshModeError)]
        [TestCase("refreshMode", (UI3DStageRefreshMode)99, RefreshModeError)]
        [TestCase("overflowPolicy", (UI3DStageOverflowPolicy)(-1), OverflowError)]
        [TestCase("overflowPolicy", (UI3DStageOverflowPolicy)99, OverflowError)]
        [TestCase("lighting", (LightShadows)99, LightingError)]
        public void InvalidEnums_AreRejectedWithoutEnumIsDefined(
            string field,
            object enumValue,
            string expectedError)
        {
            UI3DStageConfig config = CreateValidConfig();
            if (field == "lighting")
            {
                SetPrivateStructLightingField(config, 1.1f, (LightShadows)enumValue);
            }
            else
            {
                SetField(config, field, enumValue);
            }

            AssertSingleRuleError(config, expectedError);
        }

        [Test]
        public void TextureTiers_RejectNullEmptyBoundsDepthAndNonAdjacentDuplicates()
        {
            UI3DStageConfig config = CreateValidConfig();

            SetField(config, "textureTiers", null);
            AssertSingleRuleError(config, TierEmptyError);
            Assert.That(config.HasTextureTier(512, 288, 24), Is.False);

            SetField(config, "textureTiers", new UI3DStageTextureTier[0]);
            AssertSingleRuleError(config, TierEmptyError);

            SetTiers(config, new[]
            {
                new UI3DStageTextureTier(64, 36, 24),
                new UI3DStageTextureTier(128, 72, 24),
                new UI3DStageTextureTier(64, 36, 24),
            });
            AssertSingleRuleError(config, TierDuplicateError);

            int[] invalidDepths = { -1, 1, 32 };
            for (int i = 0; i < invalidDepths.Length; i++)
            {
                SetTiers(config, new[]
                {
                    new UI3DStageTextureTier(64, 36, invalidDepths[i]),
                });
                AssertSingleRuleError(config, TierDepthError);
            }

            UI3DStageTextureTier[] invalidDimensions =
            {
                new UI3DStageTextureTier(15, 64, 24),
                new UI3DStageTextureTier(64, 15, 24),
                new UI3DStageTextureTier(4097, 64, 24),
                new UI3DStageTextureTier(64, 4097, 24),
            };
            for (int i = 0; i < invalidDimensions.Length; i++)
            {
                SetTiers(config, new[] { invalidDimensions[i] });
                AssertSingleRuleError(config, TierDimensionError);
            }

            SetTiers(config, new[]
            {
                new UI3DStageTextureTier(64, 36, 24),
                new UI3DStageTextureTier(128, 72, 16),
            });
            Assert.That(config.IsValid, Is.True);
            Assert.That(config.HasTextureTier(64, 36, 24), Is.True);
            Assert.That(config.HasTextureTier(128, 72, 16), Is.True);
            Assert.That(config.HasTextureTier(64, 36, 16), Is.False);
            Assert.That(config.HasTextureTier(64, 72, 24), Is.False);
        }

        [Test]
        public void StageModelPrefab_RequiresRendererAndHasTextureTierHandlesZeroDepth()
        {
            UI3DStageConfig config = CreateValidConfig();
            SetTiers(config, new[] { new UI3DStageTextureTier(128, 64, 0) });
            Assert.That(config.IsValid, Is.True);
            Assert.That(config.HasTextureTier(128, 64, 0), Is.True);

            var prefabObject = new GameObject("ModelWithoutRenderer");
            cleanupObjects.Add(prefabObject);
            SetObjectProperty(config, "stageModelPrefab", prefabObject);
            AssertSingleRuleError(config, ModelError);

            var meshObject = new GameObject("RendererChild");
            meshObject.transform.SetParent(prefabObject.transform, false);
            meshObject.AddComponent<MeshFilter>();
            meshObject.AddComponent<MeshRenderer>();
            AssertValidWithZeroNewErrors(config, new List<string>());

            SetObjectProperty(config, "stageModelPrefab", null);
            AssertValidWithZeroNewErrors(config, new List<string>());
        }

        [Test]
        public void Validate_AggregatesAllErrorsInRuleOrderAndKeepsCallerEntries()
        {
            UI3DStageConfig config = CreateValidConfig();
            SetField(config, "stageId", " bad");
            SetFloatProperty(config, "fieldOfView", 200f);
            SetField(config, "clearFlags", CameraClearFlags.Skybox);
            SetTiers(config, new[]
            {
                new UI3DStageTextureTier(32, 32, 32),
                new UI3DStageTextureTier(32, 32, 32),
            });
            SetIntProperty(config, "antiAliasing", 3);
            SetIntProperty(config, "refreshIntervalFrames", 0);
            SetIntProperty(config, "maxActiveInstances", 0);
            SetIntProperty(config, "idleTextureRetentionPerTier", 9);

            var errors = new List<string> { "sentinel" };
            Assert.That(config.Validate(errors), Is.False);
            Assert.That(config.IsValid, Is.False);

            string[] expected =
            {
                "sentinel",
                StageIdError,
                FovError,
                ClearFlagsError,
                TierDepthError,
                TierDepthError,
                TierDuplicateError,
                MsaaError,
                RefreshIntervalError,
                BudgetError,
                RetentionError,
            };
            Assert.That(errors, Is.EqualTo(expected));

            // Multi-subfield groups emit one group error per rule rather than one per subfield.
            SetField(config, "stageId", "restored.stage");
            SetFloatProperty(config, "fieldOfView", 35f);
            SetField(config, "clearFlags", CameraClearFlags.SolidColor);
            SetTiers(config, new[] { new UI3DStageTextureTier(64, 36, 24) });
            SetIntProperty(config, "antiAliasing", 1);
            SetIntProperty(config, "refreshIntervalFrames", 1);
            SetIntProperty(config, "maxActiveInstances", 1);
            SetIntProperty(config, "idleTextureRetentionPerTier", 0);
            SetPrivateStructLightingField(config, -5f, (LightShadows)99);

            var groupErrors = new List<string>();
            Assert.That(config.Validate(groupErrors), Is.False);
            Assert.That(groupErrors, Is.EqualTo(new[] { LightingError }));
        }

        [Test]
        public void IsValid_MatchesValidateAndAllocatesZeroGcOnHotQueries()
        {
            UI3DStageConfig config = CreateValidConfig();

            bool validFlag = false;
            for (int i = 0; i < 128; i++)
            {
                validFlag = config.IsValid;
            }

            long beforeValid = GC.GetAllocatedBytesForCurrentThread();
            bool allValid = true;
            for (int i = 0; i < 512; i++)
            {
                if (!config.IsValid)
                {
                    allValid = false;
                }
            }

            long validAllocated = GC.GetAllocatedBytesForCurrentThread() - beforeValid;
            Assert.That(validFlag, Is.True);
            Assert.That(allValid, Is.True);
            Assert.That(validAllocated, Is.EqualTo(0L));

            SetIntProperty(config, "antiAliasing", 3);
            bool invalidFlag = false;
            for (int i = 0; i < 128; i++)
            {
                invalidFlag = config.IsValid;
            }

            long beforeInvalid = GC.GetAllocatedBytesForCurrentThread();
            bool consistentlyInvalid = true;
            for (int i = 0; i < 512; i++)
            {
                if (config.IsValid)
                {
                    consistentlyInvalid = false;
                }
            }

            long invalidAllocated = GC.GetAllocatedBytesForCurrentThread() - beforeInvalid;
            var validateErrors = new List<string>(16);
            Assert.That(validateErrors.Capacity, Is.EqualTo(16));
            bool validateResult = config.Validate(validateErrors);
            validateErrors.Clear();
            validateResult &= config.Validate(validateErrors);
            int countBefore = validateErrors.Count;
            for (int i = 0; i < 256; i++)
            {
                config.Validate(validateErrors);
            }

            Assert.That(invalidFlag, Is.False);
            Assert.That(consistentlyInvalid, Is.True);
            Assert.That(validateResult, Is.False);
            Assert.That(countBefore, Is.EqualTo(1));
            Assert.That(invalidAllocated, Is.EqualTo(0L),
                "IsValid uses ValidateCore(null) and must stay allocation-free.");
        }

        private UI3DStageConfig CreateValidConfig()
        {
            UI3DStageConfig config = ScriptableObject.CreateInstance<UI3DStageConfig>();
            cleanupObjects.Add(config);
            SetField(config, "stageId", "validation.stage");
            Assert.That(config.IsValid, Is.True, "Test fixture baseline must be valid.");
            return config;
        }

        private static void AssertSingleRuleError(UI3DStageConfig config, string expectedError)
        {
            Assert.That(config.IsValid, Is.False);
            var errors = new List<string>();
            Assert.That(config.Validate(errors), Is.False);
            Assert.That(errors, Is.EqualTo(new[] { expectedError }));
        }

        private static void AssertValidWithZeroNewErrors(
            UI3DStageConfig config,
            List<string> errors)
        {
            errors.Clear();
            Assert.That(config.IsValid, Is.True);
            Assert.That(config.Validate(errors), Is.True);
            Assert.That(errors, Is.Empty);
        }

        private static void SetFloatProperty(
            UI3DStageConfig config,
            string propertyPath,
            float value)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty property = serialized.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetIntProperty(
            UI3DStageConfig config,
            string propertyPath,
            int value)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty property = serialized.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBoolProperty(
            UI3DStageConfig config,
            string propertyPath,
            bool value)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty property = serialized.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectProperty(
            UI3DStageConfig config,
            string propertyPath,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty property = serialized.FindProperty(propertyPath);
            Assert.That(property, Is.Not.Null, propertyPath);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetTiers(
            UI3DStageConfig config,
            UI3DStageTextureTier[] tiers)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty array = serialized.FindProperty("textureTiers");
            Assert.That(array, Is.Not.Null);
            array.arraySize = tiers.Length;
            for (int index = 0; index < tiers.Length; index++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("width").intValue = tiers[index].width;
                element.FindPropertyRelative("height").intValue = tiers[index].height;
                element.FindPropertyRelative("depth").intValue = tiers[index].depth;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetPrivateStructLightingField(
            UI3DStageConfig config,
            float intensity,
            LightShadows shadows)
        {
            FieldInfo field = typeof(UI3DStageConfig).GetField(
                "lighting",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var settings = (UI3DStageLightingSettings)field.GetValue(config);
            settings.keyLightIntensity = intensity;
            settings.keyLightShadows = shadows;
            field.SetValue(config, settings);
        }

        private static void SetEnumField(
            UI3DStageConfig config,
            string fieldName,
            object value)
        {
            SetField(config, fieldName, value);
        }

        private static void SetField(
            UI3DStageConfig config,
            string fieldName,
            object value)
        {
            FieldInfo field = typeof(UI3DStageConfig).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(config, value);
        }
    }
}
