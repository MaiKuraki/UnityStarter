using System;
using System.Linq;
using System.Reflection;
using Build.Data;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildInspectorUiTests
    {
        [TestCase(
            typeof(AssetPathAuditConfiguration),
            typeof(AssetPathAuditConfigurationEditor))]
        [TestCase(
            typeof(PlayerBuildExtensionSelection),
            typeof(PlayerBuildExtensionSelectionEditor))]
        [TestCase(
            typeof(VersionInfoData),
            typeof(VersionInfoDataEditor))]
        [TestCase(
            typeof(AddressablesBuildConfiguration),
            typeof(AddressablesBuildConfigurationEditor))]
        [TestCase(
            typeof(YooAssetBuildConfiguration),
            typeof(YooAssetBuildConfigurationEditor))]
        [TestCase(
            typeof(HybridCLRBuildConfiguration),
            typeof(HybridCLRBuildConfigurationEditor))]
        [TestCase(
            typeof(HybridCLRObfuzBuildConfiguration),
            typeof(HybridCLRBuildConfigurationEditor))]
        [TestCase(
            typeof(ObfuzBuildPolicy),
            typeof(ObfuzBuildPolicyInspector))]
        [TestCase(
            typeof(ObfuzPlayerBuildExtensionConfiguration),
            typeof(ObfuzPlayerBuildExtensionConfigurationEditor))]
        [TestCase(
            typeof(CountingContentBuildConfiguration),
            typeof(AssetContentBuildConfigurationEditor))]
        [TestCase(
            typeof(InspectorHotUpdateConfiguration),
            typeof(HotUpdateBuildConfigurationEditor))]
        [TestCase(
            typeof(FakePlayerExtensionConfiguration),
            typeof(PlayerBuildExtensionConfigurationEditor))]
        [TestCase(
            typeof(InspectorCryptographyConfiguration),
            typeof(YooAssetCryptographyConfigurationEditor))]
        public void EditorFactory_SelectsCanonicalBuildInspector(
            Type assetType,
            Type expectedEditorType)
        {
            ScriptableObject asset =
                ScriptableObject.CreateInstance(assetType);
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(asset);
            try
            {
                Assert.That(editor, Is.TypeOf(expectedEditorType));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(editor);
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void OptionalPlayerConfiguration_IsNotDescribedAsRequired()
        {
            BuildStepDescriptor player =
                BuildPipelineRegistry.GetBuildStepDescriptors()
                    .Single(descriptor => string.Equals(
                        descriptor.StepTypeId,
                        BuildStepTypeIds.Player,
                        StringComparison.OrdinalIgnoreCase));

            Assert.That(player.ConfigurationType, Is.Not.Null);
            Assert.That(player.ConfigurationRequired, Is.False);
            Assert.That(
                BuildProfileEditor.DescribeConfigurationState(
                    player,
                    hasConfiguration: false),
                Is.EqualTo("Optional config not set"));
            Assert.That(
                BuildProfileEditor.DescribeConfigurationState(
                    player,
                    hasConfiguration: true),
                Is.EqualTo("Config assigned"));
        }

        [Test]
        public void ExecutionStepRole_UsesCompactTailForCustomSteps()
        {
            Assert.That(
                BuildProfileEditor.GetExecutionStepRole(
                    "data-table-validation",
                    "DataTable Validation"),
                Is.EqualTo("VALIDATION"));
        }

        [Test]
        public void HybridCLRBuildConfigurationEditor_TracksToolchainProvisioningField()
        {
            FieldInfo field = typeof(HybridCLRBuildConfigurationEditor).GetField(
                "autoProvisionToolchain",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
        }

        [Test]
        public void BuildCapabilityGate_HasDedicatedPropertyDrawer()
        {
            var drawer = (CustomPropertyDrawer)Attribute.GetCustomAttribute(
                typeof(BuildCapabilityGateDrawer),
                typeof(CustomPropertyDrawer));

            Assert.That(drawer, Is.Not.Null);
        }

        [Test]
        public void HybridCLRBuildConfigurationEditor_IncludesParentAndChildSerializedFields()
        {
            InspectorChildConfig configuration =
                ScriptableObject.CreateInstance<InspectorChildConfig>();
            try
            {
                using (var serializedObject = new SerializedObject(configuration))
                {
                    string[] names = BuildInspectorSerializedFields
                        .Collect(
                            serializedObject,
                            HybridCLRBuildConfiguration.AssemblyOutputGroupsPropertyName,
                            HybridCLRBuildConfiguration.AOTDllOutputDirectoryPropertyName,
                            HybridCLRBuildConfiguration.AutoProvisionToolchainPropertyName)
                        .Select(property => property.name)
                        .ToArray();

                    Assert.That(names, Does.Contain("parentSpecificValue"));
                    Assert.That(names, Does.Contain("childSpecificValue"));
                    Assert.That(names, Does.Not.Contain("assemblyDefinitions"));
                    Assert.That(names, Does.Not.Contain("assemblyOutputGroups"));
                    Assert.That(names, Does.Not.Contain("autoProvisionToolchain"));
                    Assert.That(names, Does.Not.Contain("m_Script"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
            }
        }

        [Test]
        public void ObfuzPlayerConfiguration_SerializesOnlyBuildPolicy()
        {
            ObfuzPlayerBuildExtensionConfiguration configuration =
                ScriptableObject.CreateInstance<ObfuzPlayerBuildExtensionConfiguration>();
            try
            {
                using (var serializedObject = new SerializedObject(configuration))
                {
                    string[] names = BuildInspectorSerializedFields
                        .Collect(serializedObject)
                        .Select(property => property.name)
                        .ToArray();

                    Assert.That(names, Is.EquivalentTo(new[] { "buildPolicy" }));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
            }
        }

        [Test]
        public void HybridCLRObfuzConfiguration_SerializesObfuzBuildPolicy()
        {
            ObfuzBuildPolicy policy =
                ScriptableObject.CreateInstance<ObfuzBuildPolicy>();
            HybridCLRObfuzBuildConfiguration configuration =
                ScriptableObject.CreateInstance<
                    HybridCLRObfuzBuildConfiguration>();
            try
            {
                using (var serializedObject =
                       new SerializedObject(configuration))
                {
                    SerializedProperty property =
                        serializedObject.FindProperty(
                            HybridCLRObfuzBuildConfiguration
                                .ObfuzBuildPolicyPropertyName);
                    Assert.That(property, Is.Not.Null);
                    property.objectReferenceValue = policy;
                    serializedObject.ApplyModifiedPropertiesWithoutUndo();
                }

                Assert.That(configuration.ObfuzPolicy, Is.SameAs(policy));
                using (var serializedObject =
                       new SerializedObject(configuration))
                {
                    Assert.That(
                        serializedObject.FindProperty(
                            HybridCLRObfuzBuildConfiguration
                                .ObfuzBuildPolicyPropertyName)
                            .objectReferenceValue,
                        Is.SameAs(policy));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [TestCase(typeof(InspectorHotUpdateConfiguration), "providerSpecificValue")]
        [TestCase(typeof(FakePlayerExtensionConfiguration), "revision")]
        [TestCase(typeof(InspectorCryptographyConfiguration), "providerSpecificValue")]
        public void SerializedFieldCollector_IncludesProviderSubclassFields(
            Type configurationType,
            string expectedFieldName)
        {
            ScriptableObject configuration =
                ScriptableObject.CreateInstance(configurationType);
            try
            {
                using (var serializedObject = new SerializedObject(configuration))
                {
                    string[] names = BuildInspectorSerializedFields
                        .Collect(serializedObject)
                        .Select(property => property.name)
                        .ToArray();
                    Assert.That(names, Does.Contain(expectedFieldName));
                    Assert.That(names, Does.Not.Contain("m_Script"));
                    Assert.That(names, Does.Not.Contain("hiddenProviderValue"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
            }
        }

        [TestCase(0f, 0, 0)]
        [TestCase(0f, 6, 1)]
        [TestCase(288f, 6, 1)]
        [TestCase(289f, 6, 2)]
        [TestCase(435f, 6, 2)]
        [TestCase(436f, 6, 3)]
        [TestCase(1000f, 1, 1)]
        [TestCase(1000f, 2, 2)]
        public void ResolveColumnCount_UsesBoundedResponsiveGrid(
            float availableWidth,
            int itemCount,
            int expected)
        {
            int actual = BuildInspectorUi.ResolveColumnCount(
                availableWidth,
                itemCount,
                minimumCellWidth: 142f,
                gap: 5f,
                maximumColumns: 3);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void ResolveColumnCount_ClampsInvalidLayoutInputs()
        {
            int actual = BuildInspectorUi.ResolveColumnCount(
                availableWidth: -100f,
                itemCount: 4,
                minimumCellWidth: -10f,
                gap: -5f,
                maximumColumns: 0);

            Assert.That(actual, Is.EqualTo(1));
        }

        [TestCase(228f, 1)]
        [TestCase(229f, 2)]
        [TestCase(345f, 2)]
        [TestCase(346f, 3)]
        public void ResolveColumnCount_CompactGridKeepsNarrowPresetsUsable(
            float availableWidth,
            int expected)
        {
            int actual = BuildInspectorUi.ResolveColumnCount(
                availableWidth,
                itemCount: 6,
                minimumCellWidth: BuildInspectorUi.CompactGridCellWidth,
                gap: 5f,
                maximumColumns: 3);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [TestCase(300f, 2, 1, false, 147.5f)]
        [TestCase(300f, 2, 1, true, 300f)]
        [TestCase(300f, 3, 2, true, 147.5f)]
        [TestCase(-1f, 0, 0, true, 1f)]
        public void ResolveGridCellWidth_CanExpandIncompleteRows(
            float rowWidth,
            int columns,
            int rowItemCount,
            bool expandIncompleteRow,
            float expected)
        {
            float actual = BuildInspectorUi.ResolveGridCellWidth(
                rowWidth,
                columns,
                rowItemCount,
                gap: 5f,
                expandIncompleteRow: expandIncompleteRow);

            Assert.That(actual, Is.EqualTo(expected).Within(0.001f));
        }

        [TestCase(200f, 150f, 86f)]
        [TestCase(280f, 150f, 86f)]
        [TestCase(360f, 150f, 118f)]
        [TestCase(440f, 150f, 150f)]
        [TestCase(720f, 90f, 90f)]
        public void ResolveLabelWidth_UsesBoundedResponsiveWidth(
            float availableWidth,
            float defaultLabelWidth,
            float expected)
        {
            float actual = BuildInspectorUi.ResolveLabelWidth(
                availableWidth,
                defaultLabelWidth);

            Assert.That(actual, Is.EqualTo(expected).Within(0.001f));
        }

        [TestCase(291f, 1, 102f, 0)]
        [TestCase(290f, 1, 102f, 1)]
        [TestCase(177f, 1, 102f, 1)]
        [TestCase(176f, 1, 102f, 2)]
        [TestCase(370f, 2, 104f, 0)]
        [TestCase(242f, 2, 104f, 1)]
        [TestCase(241f, 2, 104f, 2)]
        [TestCase(272f, 0, 160f, 0)]
        [TestCase(271f, 0, 160f, 1)]
        public void ResolveFieldLayout_PreservesMinimumInteractiveWidths(
            float availableWidth,
            int actionCount,
            float labelWidth,
            int expected)
        {
            BuildInspectorFieldLayoutMode actual =
                BuildInspectorUi.ResolveFieldLayout(
                    availableWidth,
                    actionCount,
                    labelWidth);

            Assert.That((int)actual, Is.EqualTo(expected));
        }

        [TestCase(272f, 80f, 130f, false)]
        [TestCase(272f, 80f, 170f, true)]
        [TestCase(-1f, -1f, -1f, true)]
        public void ShouldStackStatusRow_UsesContentWidth(
            float availableWidth,
            float labelWidth,
            float valueWidth,
            bool expected)
        {
            Assert.That(
                BuildInspectorUi.ShouldStackStatusRow(
                    availableWidth,
                    labelWidth,
                    valueWidth),
                Is.EqualTo(expected));
        }

        [Test]
        public void SemanticTones_HaveDistinctBlockingAndReadyColors()
        {
            Assert.That(
                BuildInspectorUi.GetToneColor(BuildInspectorTone.Ready),
                Is.Not.EqualTo(BuildInspectorUi.GetToneColor(BuildInspectorTone.Error)));
            Assert.That(
                BuildInspectorUi.GetToneColor(BuildInspectorTone.Warning),
                Is.Not.EqualTo(BuildInspectorUi.GetToneColor(BuildInspectorTone.Disabled)));
        }

        [Test]
        public void PrimaryActionTint_IsBrighterThanSectionAccentInBothSkins()
        {
            float accentLuminance = RelativeLuminance(BuildInspectorUi.ActionColor);
            Color pro = BuildInspectorUi.GetPrimaryActionTint(proSkin: true);
            Color personal = BuildInspectorUi.GetPrimaryActionTint(proSkin: false);

            Assert.That(RelativeLuminance(pro), Is.GreaterThan(accentLuminance));
            Assert.That(RelativeLuminance(personal), Is.GreaterThan(accentLuminance));
            Assert.That(pro, Is.Not.EqualTo(personal));
        }

        [Test]
        public void OuterContentGutterReduction_IsSmallAndBounded()
        {
            Assert.That(
                BuildInspectorUi.OuterLeftGutterReduction,
                Is.InRange(6f, 8f));
        }

        [TestCase(0f, 0f, 320f, 22f)]
        [TestCase(12f, 8f, 13f, 16f)]
        [TestCase(-40f, -20f, 1f, 1f)]
        [TestCase(100f, 50f, 6f, 4f)]
        [TestCase(100f, 50f, 0f, 0f)]
        public void NestedFoldoutArrowRect_RemainsInsideHeader(
            float x,
            float y,
            float width,
            float height)
        {
            var header = new Rect(x, y, width, height);

            Rect arrow = BuildInspectorUi.GetNestedFoldoutArrowRect(header);

            Assert.That(arrow.width, Is.GreaterThanOrEqualTo(0f));
            Assert.That(arrow.height, Is.GreaterThanOrEqualTo(0f));
            Assert.That(arrow.xMin, Is.GreaterThanOrEqualTo(header.xMin));
            Assert.That(arrow.xMax, Is.LessThanOrEqualTo(header.xMax));
            Assert.That(arrow.yMin, Is.GreaterThanOrEqualTo(header.yMin));
            Assert.That(arrow.yMax, Is.LessThanOrEqualTo(header.yMax));
        }

        [Test]
        public void NestedFoldoutArrowRect_NormalizesInvertedHeaderBounds()
        {
            var inverted = new Rect(40f, 30f, -20f, -10f);

            Rect arrow = BuildInspectorUi.GetNestedFoldoutArrowRect(inverted);

            Assert.That(arrow.xMin, Is.GreaterThanOrEqualTo(20f));
            Assert.That(arrow.xMax, Is.LessThanOrEqualTo(40f));
            Assert.That(arrow.yMin, Is.GreaterThanOrEqualTo(20f));
            Assert.That(arrow.yMax, Is.LessThanOrEqualTo(30f));
        }

        private static float RelativeLuminance(Color color)
        {
            return color.r * 0.2126f
                + color.g * 0.7152f
                + color.b * 0.0722f;
        }

        [Serializable]
        private class InspectorParentConfig : HybridCLRBuildConfiguration
        {
            [SerializeField] private int parentSpecificValue;
        }

        [Serializable]
        private sealed class InspectorChildConfig : InspectorParentConfig
        {
            [SerializeField] private int childSpecificValue;
        }
    }
}
