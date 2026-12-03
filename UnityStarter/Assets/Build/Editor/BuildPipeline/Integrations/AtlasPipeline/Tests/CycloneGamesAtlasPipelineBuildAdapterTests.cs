using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Editor.Integrations.AtlasPipeline.Tests
{
    public sealed class CycloneGamesAtlasPipelineBuildAdapterTests
    {
        private readonly List<CycloneGamesAtlasPipelineBuildConfiguration>
            configurations =
                new List<CycloneGamesAtlasPipelineBuildConfiguration>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < configurations.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(configurations[index]);
            }

            configurations.Clear();
        }

        [Test]
        public void ProviderCatalog_MapsConfigurationToReflectionAdapter()
        {
            AtlasPipelineProviderDescriptor descriptor =
                AtlasPipelineBuildAdapterRegistry.GetProviderDescriptors()
                    .Single(candidate => candidate.ProviderId
                        == CycloneGamesAtlasPipelineProviderIds.CycloneGames);

            Assert.That(
                descriptor.ConfigurationType,
                Is.EqualTo(typeof(CycloneGamesAtlasPipelineBuildConfiguration)));
            Assert.That(
                descriptor.AdapterType,
                Is.EqualTo(typeof(CycloneGamesAtlasPipelineBuildAdapter)));
        }

        [Test]
        public void ValidateOnly_ChecksProjectAndManifestWithoutGenerating()
        {
            var api = new RecordingAtlasPipelineBuildApi();
            var adapter = new CycloneGamesAtlasPipelineBuildAdapter(api);
            AtlasPipelineBuildRequest request = CreateRequest(
                AtlasPipelineBuildMode.ValidateOnly);

            IReadOnlyList<string> errors = adapter.Validate(request);

            Assert.That(errors, Is.Empty);
            Assert.That(api.ValidateCalls, Is.EqualTo(1));
            Assert.That(api.DriftCalls, Is.EqualTo(1));
            Assert.That(api.RunCalls, Is.Zero);
        }

        [Test]
        public void Generate_WhenManifestDrifted_FailsBeforeExecution()
        {
            var api = new RecordingAtlasPipelineBuildApi
            {
                ManifestDrift = { "Atlas inventory changed." }
            };
            var adapter = new CycloneGamesAtlasPipelineBuildAdapter(api);
            AtlasPipelineBuildRequest request = CreateRequest(
                AtlasPipelineBuildMode.Generate);

            IReadOnlyList<string> errors = adapter.Validate(request);

            Assert.That(errors.Count, Is.EqualTo(1));
            StringAssert.Contains("[atlas manifest]", errors[0]);
            Assert.That(api.RunCalls, Is.Zero);
        }

        [Test]
        public void Generate_WhenProjectValidationFails_SkipsManifestDrift()
        {
            var api = new RecordingAtlasPipelineBuildApi
            {
                ValidationErrors = { "Invalid atlas rule." }
            };
            var adapter = new CycloneGamesAtlasPipelineBuildAdapter(api);
            AtlasPipelineBuildRequest request = CreateRequest(
                AtlasPipelineBuildMode.Generate);

            IReadOnlyList<string> errors = adapter.Validate(request);

            Assert.That(errors.Count, Is.EqualTo(1));
            Assert.That(errors[0], Is.EqualTo("Invalid atlas rule."));
            Assert.That(api.DriftCalls, Is.Zero);
            Assert.That(api.RunCalls, Is.Zero);
        }

        [Test]
        public void Execute_RunsPackageGeneration()
        {
            var api = new RecordingAtlasPipelineBuildApi();
            var adapter = new CycloneGamesAtlasPipelineBuildAdapter(api);
            AtlasPipelineBuildRequest request = CreateRequest(
                AtlasPipelineBuildMode.Generate);

            adapter.Execute(request);

            Assert.That(api.RunCalls, Is.EqualTo(1));
            Assert.That(api.LastThrowOnError, Is.True);
        }

        [Test]
        public void Validate_RejectsMultipleActiveCycloneGamesInvocations()
        {
            CycloneGamesAtlasPipelineBuildConfiguration firstConfiguration =
                CreateConfiguration(AtlasPipelineBuildMode.Generate);
            CycloneGamesAtlasPipelineBuildConfiguration secondConfiguration =
                CreateConfiguration(AtlasPipelineBuildMode.ValidateOnly);
            var firstInvocation = new BuildStepInvocation(
                "atlas-first",
                BuildStepTypeIds.AtlasPipeline,
                firstConfiguration);
            var secondInvocation = new BuildStepInvocation(
                "atlas-second",
                BuildStepTypeIds.AtlasPipeline,
                secondConfiguration);
            var request = new AtlasPipelineBuildRequest(
                CreateContext(new[] { firstInvocation, secondInvocation }),
                firstInvocation,
                firstConfiguration);

            IReadOnlyList<string> errors =
                new CycloneGamesAtlasPipelineBuildAdapter(
                    new RecordingAtlasPipelineBuildApi()).Validate(request);

            Assert.That(
                errors.Any(error => error.Contains(
                    "supports one active invocation")),
                Is.True);
        }

        [Test]
        public void ReflectionContract_WhenPackagePresent_ResolvesProjectPaths()
        {
            bool resolved = AtlasPipelineBuildApi.Instance.TryGetProjectPaths(
                out string settingsAssetPath,
                out string manifestPath,
                out string failure);
            if (!resolved)
            {
                Assert.Ignore(
                    "Atlas Pipeline is not installed in this project: "
                    + failure);
            }

            StringAssert.StartsWith("Assets/", settingsAssetPath);
            StringAssert.StartsWith("Assets/", manifestPath);
        }

        [Test]
        public void ReflectionContract_WhenPackagePresent_InvokesValidationApi()
        {
            bool resolved = AtlasPipelineBuildApi.Instance.TryGetProjectPaths(
                out _,
                out _,
                out string failure);
            if (!resolved)
            {
                Assert.Ignore(
                    "Atlas Pipeline is not installed in this project: "
                    + failure);
            }

            var warnings = new List<string>();
            Assert.DoesNotThrow(() =>
                AtlasPipelineBuildApi.Instance.ValidateForBuild(
                    includeNameScan: false,
                    warnings));
            Assert.DoesNotThrow(() =>
                AtlasPipelineBuildApi.Instance.ValidateManifestDrift());
        }

        [TestCase(AtlasPipelineBuildMode.Disabled, 0)]
        [TestCase(AtlasPipelineBuildMode.ValidateOnly, 1)]
        [TestCase(AtlasPipelineBuildMode.Generate, 2)]
        public void SerializedModeValues_RemainStable(
            AtlasPipelineBuildMode modeValue,
            int expectedValue)
        {
            Assert.That((int)modeValue, Is.EqualTo(expectedValue));
        }

        private AtlasPipelineBuildRequest CreateRequest(
            AtlasPipelineBuildMode mode)
        {
            CycloneGamesAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration(mode);

            var invocation = new BuildStepInvocation(
                "atlas",
                BuildStepTypeIds.AtlasPipeline,
                configuration);
            return new AtlasPipelineBuildRequest(
                CreateContext(new[] { invocation }),
                invocation,
                configuration);
        }

        private CycloneGamesAtlasPipelineBuildConfiguration CreateConfiguration(
            AtlasPipelineBuildMode mode)
        {
            CycloneGamesAtlasPipelineBuildConfiguration configuration =
                ScriptableObject.CreateInstance<
                    CycloneGamesAtlasPipelineBuildConfiguration>();
            configurations.Add(configuration);
            var serialized = new SerializedObject(configuration);
            serialized.FindProperty("mode").enumValueIndex = (int)mode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private static BuildExecutionContext CreateContext(
            IReadOnlyList<BuildStepInvocation> invocations)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string buildRoot = Path.Combine(projectRoot, "Build", "Tests");
            string outputDirectory = Path.Combine(buildRoot, "Player");
            var request = new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.tests",
                "Assets/Build/Runtime/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.IL2CPP,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: false,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "1.0.0",
                identityOverride: BuildIdentityOverride.Empty,
                steps: invocations,
                sourceCleanlinessPolicy: BuildSourceCleanlinessPolicy.RequireClean,
                purpose: BuildPurpose.Release);
            return new BuildExecutionContext(
                request,
                "tests-cyclonegames-atlas-run",
                new TestEventSink());
        }

        private sealed class RecordingAtlasPipelineBuildApi :
            IAtlasPipelineBuildApi
        {
            internal List<string> ValidationErrors { get; } =
                new List<string>();
            internal List<string> ManifestDrift { get; } =
                new List<string>();
            internal int ValidateCalls { get; private set; }
            internal int DriftCalls { get; private set; }
            internal int RunCalls { get; private set; }
            internal bool LastThrowOnError { get; private set; }

            public IReadOnlyList<string> ValidateForBuild(
                bool includeNameScan,
                ICollection<string> warnings)
            {
                ValidateCalls++;
                Assert.That(includeNameScan, Is.True);
                Assert.That(warnings, Is.Not.Null);
                return ValidationErrors;
            }

            public IReadOnlyList<string> ValidateManifestDrift()
            {
                DriftCalls++;
                return ManifestDrift;
            }

            public void RunForBuild(bool throwOnError)
            {
                RunCalls++;
                LastThrowOnError = throwOnError;
            }

            public bool TryGetProjectPaths(
                out string settingsAssetPath,
                out string manifestPath,
                out string failure)
            {
                settingsAssetPath =
                    "Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset";
                manifestPath =
                    "Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt";
                failure = null;
                return true;
            }
        }

        private sealed class TestEventSink : IBuildEventSink
        {
            public void RunStarted(
                BuildExecutionContext context,
                IReadOnlyList<CompiledBuildStep> plan)
            {
            }

            public void StepStarted(
                BuildExecutionContext context,
                CompiledBuildStep step)
            {
            }

            public void StepFinished(
                BuildExecutionContext context,
                BuildStepResult result)
            {
            }

            public void RunFinished(
                BuildExecutionContext context,
                BuildRunResult result)
            {
            }
        }
    }
}
