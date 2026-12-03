using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class AtlasPipelineBuildAdapterTests
    {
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
            RecordingAtlasPipelineBuildAdapter.Reset();
        }

        [Test]
        public void Registration_UsesProviderNeutralConfigurationAndMultipleInvocations()
        {
            BuildStepDescriptor descriptor = BuildPipelineRegistry
                .GetBuildStepDescriptors()
                .Single(candidate => candidate.StepTypeId
                    == BuildStepTypeIds.AtlasPipeline);

            Assert.That(
                descriptor.ConfigurationType,
                Is.EqualTo(typeof(AtlasPipelineBuildConfiguration)));
            Assert.That(descriptor.ConfigurationRequired, Is.True);
            Assert.That(
                descriptor.Multiplicity,
                Is.EqualTo(BuildStepMultiplicity.Multiple));
        }

        [Test]
        public void Disabled_DoesNotResolveOrInspectProvider()
        {
            RecordingAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<RecordingAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.Disabled);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-disabled",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);
            var step = new AtlasPipelineBuildStep();

            IReadOnlyList<string> errors = step.Validate(context, invocation);
            step.Execute(context, invocation);

            Assert.That(errors, Is.Empty);
            Assert.That(RecordingAtlasPipelineBuildAdapter.InstanceCount, Is.Zero);
            Assert.That(RecordingAtlasPipelineBuildAdapter.ValidateCount, Is.Zero);
            Assert.That(RecordingAtlasPipelineBuildAdapter.ExecuteCount, Is.Zero);
        }

        [Test]
        public void ValidateOnly_DelegatesValidationWithoutExecution()
        {
            RecordingAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<RecordingAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.ValidateOnly);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-validate",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);
            var step = new AtlasPipelineBuildStep();

            IReadOnlyList<string> errors = step.Validate(context, invocation);
            step.Execute(context, invocation);

            Assert.That(errors, Is.Empty);
            Assert.That(RecordingAtlasPipelineBuildAdapter.InstanceCount, Is.EqualTo(1));
            Assert.That(RecordingAtlasPipelineBuildAdapter.ValidateCount, Is.EqualTo(1));
            Assert.That(RecordingAtlasPipelineBuildAdapter.ExecuteCount, Is.Zero);
        }

        [Test]
        public void Generate_WhenProviderValidationFails_SkipsExecution()
        {
            RecordingAtlasPipelineBuildAdapter.ValidationErrors.Add(
                "Atlas provider rejected the project.");
            RecordingAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<RecordingAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.Generate);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-invalid",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);

            IReadOnlyList<string> errors =
                new AtlasPipelineBuildStep().Validate(context, invocation);

            CollectionAssert.Contains(
                errors,
                "Atlas provider rejected the project.");
            Assert.That(RecordingAtlasPipelineBuildAdapter.ExecuteCount, Is.Zero);
        }

        [Test]
        public void Generate_DelegatesValidationAndOneInvocationScopedExecution()
        {
            RecordingAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<RecordingAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.Generate);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-generate",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);
            var step = new AtlasPipelineBuildStep();

            IReadOnlyList<string> errors = step.Validate(context, invocation);
            BuildStepRequirements requirements =
                step.GetRequirements(context, invocation);
            step.Execute(context, invocation);

            Assert.That(errors, Is.Empty);
            Assert.That(
                requirements,
                Is.EqualTo(BuildStepRequirements.VersionInfoAsset));
            Assert.That(RecordingAtlasPipelineBuildAdapter.InstanceCount, Is.EqualTo(1));
            Assert.That(RecordingAtlasPipelineBuildAdapter.RequirementsCount, Is.EqualTo(1));
            Assert.That(RecordingAtlasPipelineBuildAdapter.ValidateCount, Is.EqualTo(1));
            Assert.That(RecordingAtlasPipelineBuildAdapter.ExecuteCount, Is.EqualTo(1));
            Assert.That(
                context.ResolveAtlasPipelineAdapter(invocation),
                Is.SameAs(context.ResolveAtlasPipelineAdapter(invocation)));
        }

        [Test]
        public void MissingProvider_FailsClosedDuringPreflight()
        {
            MissingAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<MissingAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.Generate);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-missing",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);

            IReadOnlyList<string> errors =
                new AtlasPipelineBuildStep().Validate(context, invocation);

            Assert.That(
                errors.Any(error => error.Contains(
                    "No compatible 'tests-atlas-missing' Atlas Pipeline adapter")),
                Is.True);
        }

        [Test]
        public void ProviderConfigurationMismatch_FailsClosed()
        {
            MismatchedAtlasPipelineBuildConfiguration configuration =
                CreateConfiguration<MismatchedAtlasPipelineBuildConfiguration>(
                    AtlasPipelineBuildMode.Generate);
            BuildStepInvocation invocation = CreateInvocation(
                "tests-atlas-mismatch",
                configuration);
            BuildExecutionContext context = CreateContext(invocation);

            IReadOnlyList<string> errors =
                new AtlasPipelineBuildStep().Validate(context, invocation);

            Assert.That(
                errors.Any(error =>
                    error.Contains("expects ExpectedAtlasPipelineBuildConfiguration")
                    && error.Contains("MismatchedAtlasPipelineBuildConfiguration")),
                Is.True);
        }

        [Test]
        public void ProviderCatalog_MapsAuthoringConfigurationToAdapter()
        {
            AtlasPipelineProviderDescriptor descriptor =
                AtlasPipelineBuildAdapterRegistry.GetProviderDescriptors()
                    .Single(candidate => candidate.ProviderId
                        == "tests-atlas-recording");

            Assert.That(
                descriptor.ConfigurationType,
                Is.EqualTo(typeof(RecordingAtlasPipelineBuildConfiguration)));
            Assert.That(
                descriptor.AdapterType,
                Is.EqualTo(typeof(RecordingAtlasPipelineBuildAdapter)));
            Assert.That(descriptor.IsAvailable, Is.True);
        }

        private T CreateConfiguration<T>(AtlasPipelineBuildMode mode)
            where T : AtlasPipelineBuildConfiguration
        {
            T configuration = ScriptableObject.CreateInstance<T>();
            configurations.Add(configuration);
            var serialized = new SerializedObject(configuration);
            SerializedProperty modeProperty = serialized.FindProperty("mode");
            modeProperty.enumValueIndex = (int)mode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private static BuildStepInvocation CreateInvocation(
            string invocationId,
            AtlasPipelineBuildConfiguration configuration)
        {
            return new BuildStepInvocation(
                invocationId,
                BuildStepTypeIds.AtlasPipeline,
                configuration);
        }

        private static BuildExecutionContext CreateContext(
            BuildStepInvocation invocation)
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
                steps: new[] { invocation },
                sourceCleanlinessPolicy: BuildSourceCleanlinessPolicy.RequireClean,
                purpose: BuildPurpose.Release);
            return new BuildExecutionContext(
                request,
                "tests-atlas-pipeline-run",
                new TestEventSink());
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

    [AtlasPipelineProviderAuthoring(
        "tests-atlas-recording",
        "Recording Atlas Pipeline",
        Order = 10_000)]
    public sealed class RecordingAtlasPipelineBuildConfiguration :
        AtlasPipelineBuildConfiguration
    {
        public override string ProviderId => "tests-atlas-recording";
    }

    public sealed class MissingAtlasPipelineBuildConfiguration :
        AtlasPipelineBuildConfiguration
    {
        public override string ProviderId => "tests-atlas-missing";
    }

    public sealed class MismatchedAtlasPipelineBuildConfiguration :
        AtlasPipelineBuildConfiguration
    {
        public override string ProviderId => "tests-atlas-mismatch";
    }

    public sealed class ExpectedAtlasPipelineBuildConfiguration :
        AtlasPipelineBuildConfiguration
    {
        public override string ProviderId => "tests-atlas-mismatch";
    }

    [AtlasPipelineAdapterRegistration(
        "tests-atlas-recording",
        typeof(RecordingAtlasPipelineBuildConfiguration))]
    public sealed class RecordingAtlasPipelineBuildAdapter :
        IAtlasPipelineBuildAdapter
    {
        public RecordingAtlasPipelineBuildAdapter()
        {
            InstanceCount++;
        }

        public static int InstanceCount { get; private set; }
        public static int RequirementsCount { get; private set; }
        public static int ValidateCount { get; private set; }
        public static int ExecuteCount { get; private set; }
        public static List<string> ValidationErrors { get; } =
            new List<string>();

        public string ProviderId => "tests-atlas-recording";
        public Type ConfigurationType =>
            typeof(RecordingAtlasPipelineBuildConfiguration);

        public BuildStepRequirements GetRequirements(
            AtlasPipelineBuildRequest request)
        {
            RequirementsCount++;
            return BuildStepRequirements.VersionInfoAsset;
        }

        public IReadOnlyList<string> Validate(
            AtlasPipelineBuildRequest request)
        {
            ValidateCount++;
            return ValidationErrors;
        }

        public void Execute(AtlasPipelineBuildRequest request)
        {
            ExecuteCount++;
        }

        public static void Reset()
        {
            InstanceCount = 0;
            RequirementsCount = 0;
            ValidateCount = 0;
            ExecuteCount = 0;
            ValidationErrors.Clear();
        }
    }

    [AtlasPipelineAdapterRegistration(
        "tests-atlas-mismatch",
        typeof(ExpectedAtlasPipelineBuildConfiguration))]
    public sealed class MismatchedAtlasPipelineBuildAdapter :
        IAtlasPipelineBuildAdapter
    {
        public string ProviderId => "tests-atlas-mismatch";
        public Type ConfigurationType =>
            typeof(ExpectedAtlasPipelineBuildConfiguration);

        public BuildStepRequirements GetRequirements(
            AtlasPipelineBuildRequest request)
        {
            return BuildStepRequirements.None;
        }

        public IReadOnlyList<string> Validate(
            AtlasPipelineBuildRequest request)
        {
            return Array.Empty<string>();
        }

        public void Execute(AtlasPipelineBuildRequest request)
        {
        }
    }
}
