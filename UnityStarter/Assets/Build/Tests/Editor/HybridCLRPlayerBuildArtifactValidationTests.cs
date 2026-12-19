using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class HybridCLRPlayerBuildArtifactValidationTests
    {
        private const string ActiveAssemblyPath =
            "Assets/Build/Runtime/Data/Build.Data.asmdef";
        private const string ExcludedAssemblyPath =
            "Assets/Build/Runtime/Integrations/Obfuz/Build.Pipeline.Integrations.Obfuz.Runtime.asmdef";

        private readonly List<ScriptableObject> configurations =
            new List<ScriptableObject>();
        private readonly List<string> temporaryDirectories =
            new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < configurations.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(configurations[index]);
            }

            configurations.Clear();
            for (int index = 0; index < temporaryDirectories.Count; index++)
            {
                string directory = Path.GetFullPath(
                    temporaryDirectories[index]);
                string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
                if (directory.StartsWith(
                        temporaryRoot,
                        StringComparison.OrdinalIgnoreCase)
                    && Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }

            temporaryDirectories.Clear();
        }

        [Test]
        public void HybridCLRAdapter_ImplementsPostBuildArtifactValidation()
        {
            Assert.That(
                new HybridCLRBuildAdapter(),
                Is.InstanceOf<IHotUpdatePlayerBuildArtifactValidator>());
        }

        [Test]
        public void Validate_WhenOnlyActiveAssembliesAreListed_Passes()
        {
            ArtifactFixture fixture = CreateFixture(
                "Build.Data.dll");

            IReadOnlyList<string> errors =
                HybridCLRPlayerBuildArtifactValidation.Validate(
                    fixture.Context.Request,
                    fixture.Configuration,
                    fixture.OutputPath,
                    new[] { fixture.ManifestPath });

            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void Validate_WhenCapabilityGatedAssemblyLeaks_Fails()
        {
            ArtifactFixture fixture = CreateFixture(
                "Build.Data.dll",
                "Build.Pipeline.Integrations.Obfuz.Runtime.dll");

            IReadOnlyList<string> errors =
                HybridCLRPlayerBuildArtifactValidation.Validate(
                    fixture.Context.Request,
                    fixture.Configuration,
                    fixture.OutputPath,
                    new[] { fixture.ManifestPath });

            Assert.That(
                errors.Any(
                    error =>
                        error.Contains("excluded") &&
                        error.Contains("Build.Pipeline.Integrations.Obfuz.Runtime")),
                Is.True);
        }

        [Test]
        public void Validate_WhenActiveAssemblyIsMissing_Fails()
        {
            ArtifactFixture fixture = CreateFixture(
                "SomeOtherAssembly.dll");

            IReadOnlyList<string> errors =
                HybridCLRPlayerBuildArtifactValidation.Validate(
                    fixture.Context.Request,
                    fixture.Configuration,
                    fixture.OutputPath,
                    new[] { fixture.ManifestPath });

            Assert.That(
                errors.Any(
                    error =>
                        error.Contains("missing") &&
                        error.Contains("Build.Data")),
                Is.True);
        }

        [Test]
        public void Validate_WhenDesktopManifestIsMissing_Fails()
        {
            ArtifactFixture fixture = CreateFixture(
                "Build.Data.dll");
            File.Delete(fixture.ManifestPath);

            IReadOnlyList<string> errors =
                HybridCLRPlayerBuildArtifactValidation.Validate(
                    fixture.Context.Request,
                    fixture.Configuration,
                    fixture.OutputPath,
                    Array.Empty<string>());

            Assert.That(
                errors.Any(
                    error =>
                        error.Contains(
                            HybridCLRPlayerBuildArtifactValidation
                                .ScriptingAssembliesFileName)),
                Is.True);
        }

        [Test]
        public void FindScriptingAssembliesFiles_IgnoresPlayerBackupCopy()
        {
            ArtifactFixture fixture = CreateFixture(
                "Build.Data.dll");
            string backupDirectory = Path.Combine(
                fixture.OutputRoot,
                "_BackUpThisFolder_ButDontShipItWithYourGame",
                "Product_Data");
            Directory.CreateDirectory(backupDirectory);
            string backupPath = Path.Combine(
                backupDirectory,
                HybridCLRPlayerBuildArtifactValidation
                    .ScriptingAssembliesFileName);
            File.Copy(fixture.ManifestPath, backupPath);

            IReadOnlyList<string> manifests =
                HybridCLRPlayerBuildArtifactValidation
                    .FindScriptingAssembliesFiles(
                        fixture.Context.Request,
                        fixture.OutputPath,
                        Array.Empty<string>());

            CollectionAssert.AreEqual(
                new[] { fixture.ManifestPath },
                manifests);
        }

        private ArtifactFixture CreateFixture(params string[] assemblyNames)
        {
            HybridCLRBuildConfiguration configuration =
                CreateConfiguration();
            BuildStepInvocation invocation = new BuildStepInvocation(
                "hybridclr-artifact-test",
                BuildStepTypeIds.HotUpdate,
                configuration,
                BuildIncrementality.Clean);
            BuildExecutionContext context =
                HotUpdateBuildAdapterTests.CreateContext(
                    new[] { invocation },
                    cheatEnabled: false);
            string root = Path.Combine(
                Path.GetTempPath(),
                "HybridCLRArtifactValidation",
                Guid.NewGuid().ToString("N"));
            string outputRoot = Path.Combine(root, "Player");
            string dataDirectory = Path.Combine(outputRoot, "Product_Data");
            Directory.CreateDirectory(dataDirectory);
            temporaryDirectories.Add(root);

            string manifestPath = Path.Combine(
                dataDirectory,
                HybridCLRPlayerBuildArtifactValidation
                    .ScriptingAssembliesFileName);
            var document = new ScriptingAssembliesDocument
            {
                names = assemblyNames
            };
            File.WriteAllText(
                manifestPath,
                JsonUtility.ToJson(document));

            return new ArtifactFixture(
                context,
                configuration,
                outputRoot,
                Path.Combine(outputRoot, "Product.exe"),
                manifestPath);
        }

        private HybridCLRBuildConfiguration CreateConfiguration()
        {
            HybridCLRBuildConfiguration configuration =
                ScriptableObject.CreateInstance<HybridCLRBuildConfiguration>();
            configurations.Add(configuration);

            var serialized = new SerializedObject(configuration);
            SerializedProperty groups =
                serialized.FindProperty("assemblyOutputGroups");
            groups.arraySize = 2;
            ConfigureGroup(
                groups.GetArrayElementAtIndex(0),
                "active",
                BuildCapabilityGateMode.Always,
                string.Empty,
                CreateSource(LoadAssemblyDefinition(ActiveAssemblyPath)));
            ConfigureGroup(
                groups.GetArrayElementAtIndex(1),
                "excluded",
                BuildCapabilityGateMode.Enabled,
                "cheat",
                CreateSource(LoadAssemblyDefinition(ExcludedAssemblyPath)));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private HotUpdateAssemblyDefinitionSource CreateSource(
            params AssemblyDefinitionAsset[] assemblies)
        {
            HotUpdateAssemblyDefinitionSource source =
                ScriptableObject.CreateInstance<
                    HotUpdateAssemblyDefinitionSource>();
            configurations.Add(source);
            var serialized = new SerializedObject(source);
            SerializedProperty definitions = serialized.FindProperty(
                HotUpdateAssemblyDefinitionSource
                    .AssemblyDefinitionsPropertyName);
            definitions.arraySize = assemblies.Length;
            for (int index = 0; index < assemblies.Length; index++)
            {
                definitions.GetArrayElementAtIndex(index)
                    .objectReferenceValue = assemblies[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return source;
        }

        private static void ConfigureGroup(
            SerializedProperty group,
            string deploymentGroupId,
            BuildCapabilityGateMode mode,
            string capabilityId,
            HotUpdateAssemblyDefinitionSource assemblySource)
        {
            group.FindPropertyRelative("enabled").boolValue = true;
            group.FindPropertyRelative("deploymentGroupId").stringValue =
                deploymentGroupId;
            SerializedProperty gate =
                group.FindPropertyRelative("capabilityGate");
            gate.FindPropertyRelative("mode").enumValueIndex = (int)mode;
            gate.FindPropertyRelative("capabilityId").stringValue =
                capabilityId;
            group.FindPropertyRelative(
                    HybridCLRAssemblyOutputGroup.AssemblySourcePropertyName)
                .objectReferenceValue = assemblySource;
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

        [Serializable]
        private sealed class ScriptingAssembliesDocument
        {
            public string[] names;
        }

        private sealed class ArtifactFixture
        {
            internal ArtifactFixture(
                BuildExecutionContext context,
                HybridCLRBuildConfiguration configuration,
                string outputRoot,
                string outputPath,
                string manifestPath)
            {
                Context = context;
                Configuration = configuration;
                OutputRoot = outputRoot;
                OutputPath = outputPath;
                ManifestPath = manifestPath;
            }

            internal BuildExecutionContext Context { get; }
            internal HybridCLRBuildConfiguration Configuration { get; }
            internal string OutputRoot { get; }
            internal string OutputPath { get; }
            internal string ManifestPath { get; }
        }
    }
}
