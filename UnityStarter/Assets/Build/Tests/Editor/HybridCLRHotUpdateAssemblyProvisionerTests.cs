using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class HybridCLRHotUpdateAssemblyProvisionerTests
    {
        private const string AlwaysAssemblyPath =
            "Assets/Build/Editor/BuildPipeline/Build.Pipeline.Editor.asmdef";
        private const string OptionalAssemblyPath =
            "Assets/Build/Runtime/Data/Build.Data.asmdef";

        private readonly List<ScriptableObject> configurations =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < configurations.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(configurations[index]);
            }

            configurations.Clear();
        }

        [TestCase(false, new[] { "Build.Pipeline.Editor" })]
        [TestCase(
            true,
            new[] { "Build.Data", "Build.Pipeline.Editor" })]
        public void Begin_UsesActiveGroupsAndRestoresGlobalSettings(
            bool cheatEnabled,
            string[] expectedAssemblies)
        {
            if (!HybridCLRPackageApi.TryGetSettingsInstance(out _))
            {
                Assert.Ignore("HybridCLR is not installed in this project.");
            }

            HybridCLRBuildConfiguration configuration =
                CreateConfiguration(
                    requireCheat: true);
            BuildStepInvocation invocation = new BuildStepInvocation(
                "hybridclr-test",
                BuildStepTypeIds.HotUpdate,
                configuration,
                BuildIncrementality.Clean);
            BuildExecutionContext context =
                HotUpdateBuildAdapterTests.CreateContext(
                    new[] { invocation },
                    cheatEnabled);
            context.SetPlan(new[]
            {
                new CompiledBuildStep(
                    invocation,
                    new HotUpdateBuildStep(),
                    isApplicable: true)
            });

            HybridCLRHotUpdateAssemblyPolicy.ValidateSettingsAccess(
                out _,
                out FieldInfo definitionsField,
                out FieldInfo assembliesField,
                out FieldInfo preservedAssembliesField);
            object settings = GetSettings();
            AssemblyDefinitionAsset[] originalDefinitions =
                CloneDefinitions(definitionsField.GetValue(settings));
            string[] originalAssemblies =
                CloneStrings(assembliesField.GetValue(settings));
            string[] originalPreserved =
                CloneStrings(preservedAssembliesField.GetValue(settings));
            string settingsPath = Path.Combine(
                context.Request.ProjectRoot,
                "ProjectSettings",
                "HybridCLRSettings.asset");
            byte[] settingsBytes = File.Exists(settingsPath)
                ? File.ReadAllBytes(settingsPath)
                : null;

            var provisioner =
                new HybridCLRHotUpdateAssemblyProvisioner();
            Assert.That(
                provisioner.Validate(context),
                Is.Empty);

            IDisposable scope = provisioner.Begin(context);
            Assert.That(scope, Is.Not.Null);
            try
            {
                CollectionAssert.AreEquivalent(
                    expectedAssemblies,
                    ReadEffectiveAssemblyNames());
                Assert.That(
                    assembliesField.GetValue(settings) as string[],
                    Is.Empty);
                Assert.That(
                    preservedAssembliesField.GetValue(settings) as string[],
                    Is.Empty);
            }
            finally
            {
                scope.Dispose();
            }

            CollectionAssert.AreEqual(
                originalDefinitions,
                CloneDefinitions(definitionsField.GetValue(settings)));
            CollectionAssert.AreEqual(
                originalAssemblies,
                CloneStrings(assembliesField.GetValue(settings)));
            CollectionAssert.AreEqual(
                originalPreserved,
                CloneStrings(preservedAssembliesField.GetValue(settings)));
            Assert.That(
                File.Exists(settingsPath) ? File.ReadAllBytes(settingsPath) : null,
                Is.EqualTo(settingsBytes),
                "The provisioner must not save ProjectSettings.");
        }

        [Test]
        public void Begin_WithoutSelectedHybridCLRInvocation_IsNoOp()
        {
            BuildExecutionContext context =
                HotUpdateBuildAdapterTests.CreateContext(
                    Array.Empty<BuildStepInvocation>(),
                    cheatEnabled: false);
            var provisioner =
                new HybridCLRHotUpdateAssemblyProvisioner();

            Assert.That(provisioner.Validate(context), Is.Empty);
            Assert.That(provisioner.Begin(context), Is.Null);
        }

        [Test]
        public void Registry_DiscoversHybridCLRHotUpdateAssemblyProvisioner()
        {
            IReadOnlyList<IBuildPreflightProvisioner> provisioners =
                BuildPreflightProvisionerRegistry.Resolve();

            Assert.That(
                provisioners.Any(
                    provisioner =>
                        provisioner is
                            HybridCLRHotUpdateAssemblyProvisioner),
                Is.True);
        }

        [Test]
        public void CanonicalSettingsJson_IgnoresGlobalAssemblySelection()
        {
            if (!HybridCLRPackageApi.TryGetSettingsInstance(out _))
            {
                Assert.Ignore("HybridCLR is not installed in this project.");
            }

            HybridCLRBuildConfiguration configuration =
                CreateConfiguration(requireCheat: true);
            BuildStepInvocation invocation = new BuildStepInvocation(
                "hybridclr-test",
                BuildStepTypeIds.HotUpdate,
                configuration,
                BuildIncrementality.Clean);
            BuildExecutionContext context =
                HotUpdateBuildAdapterTests.CreateContext(
                    new[] { invocation },
                    cheatEnabled: false);
            HybridCLRHotUpdateAssemblyPolicy.ValidateSettingsAccess(
                out object settings,
                out FieldInfo definitionsField,
                out _,
                out _);
            AssemblyDefinitionAsset[] originalDefinitions =
                CloneDefinitions(definitionsField.GetValue(settings));
            try
            {
                string canonical =
                    HybridCLRHotUpdateAssemblyPolicy
                        .GetCanonicalSettingsJson(
                            context.Request,
                            configuration);

                definitionsField.SetValue(
                    settings,
                    new[]
                    {
                        LoadAssemblyDefinition(OptionalAssemblyPath)
                    });
                string withDifferentGlobalSelection =
                    HybridCLRHotUpdateAssemblyPolicy
                        .GetCanonicalSettingsJson(
                            context.Request,
                            configuration);

                Assert.That(
                    withDifferentGlobalSelection,
                    Is.EqualTo(canonical));
            }
            finally
            {
                definitionsField.SetValue(settings, originalDefinitions);
            }
        }

        private HybridCLRBuildConfiguration CreateConfiguration(
            bool requireCheat)
        {
            HybridCLRBuildConfiguration configuration =
                ScriptableObject.CreateInstance<HybridCLRBuildConfiguration>();
            configurations.Add(configuration);

            AssemblyDefinitionAsset alwaysAssembly =
                LoadAssemblyDefinition(AlwaysAssemblyPath);
            var serialized = new SerializedObject(configuration);
            SerializedProperty groups =
                serialized.FindProperty("assemblyOutputGroups");
            int groupCount = requireCheat ? 2 : 1;
            groups.arraySize = groupCount;
            ConfigureGroup(
                groups.GetArrayElementAtIndex(0),
                "always",
                BuildCapabilityGateMode.Always,
                string.Empty,
                alwaysAssembly);
            if (requireCheat)
            {
                ConfigureGroup(
                    groups.GetArrayElementAtIndex(1),
                    "optional",
                    BuildCapabilityGateMode.Enabled,
                    "cheat",
                    LoadAssemblyDefinition(OptionalAssemblyPath));
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private static void ConfigureGroup(
            SerializedProperty group,
            string deploymentGroupId,
            BuildCapabilityGateMode mode,
            string capabilityId,
            AssemblyDefinitionAsset assembly)
        {
            group.FindPropertyRelative("enabled").boolValue = true;
            group.FindPropertyRelative("deploymentGroupId").stringValue =
                deploymentGroupId;
            SerializedProperty gate =
                group.FindPropertyRelative("capabilityGate");
            gate.FindPropertyRelative("mode").enumValueIndex = (int)mode;
            gate.FindPropertyRelative("capabilityId").stringValue =
                capabilityId;
            SerializedProperty definitions =
                group.FindPropertyRelative("assemblyDefinitions");
            definitions.arraySize = 1;
            definitions.GetArrayElementAtIndex(0).objectReferenceValue =
                assembly;
        }

        private static AssemblyDefinitionAsset LoadAssemblyDefinition(
            string path)
        {
            AssemblyDefinitionAsset definition =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(path);
            Assert.That(
                definition,
                Is.Not.Null,
                $"Missing test assembly definition '{path}'.");
            return definition;
        }

        private static object GetSettings()
        {
            Assert.That(
                HybridCLRPackageApi.TryGetSettingsInstance(out object settings),
                Is.True);
            return settings;
        }

        private static IReadOnlyList<string> ReadEffectiveAssemblyNames()
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil;
            PropertyInfo property = settingsUtilType.GetProperty(
                "HotUpdateAssemblyNamesIncludePreserved",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(property, Is.Not.Null);
            var names = (IEnumerable<string>)property.GetValue(null);
            return names.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        }

        private static AssemblyDefinitionAsset[] CloneDefinitions(object value)
        {
            return value == null
                ? null
                : ((AssemblyDefinitionAsset[])value).ToArray();
        }

        private static string[] CloneStrings(object value)
        {
            return value == null
                ? null
                : ((string[])value).ToArray();
        }
    }
}
