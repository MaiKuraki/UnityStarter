using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Build.Data;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildMetadataContributionTests
    {
        private static readonly string VersionInfoAssetPath =
            BuildTestAssetPaths.GetSourceDirectory() +
            "/Resources/VersionInfoData.asset";

        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(
                Path.GetTempPath(),
                "BuildMetadataContributionTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(projectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(projectRoot))
            {
                Directory.Delete(projectRoot, recursive: true);
            }
        }

        [Test]
        public void Freeze_WithNoHotUpdateOrProviderMetadata_ProducesEmptySnapshot()
        {
            BuildExecutionContext context = CreateContext();

            BuildMetadataSnapshot snapshot = context.FreezeBuildMetadata(
                VersionInfoAssetPath);

            Assert.That(snapshot.Contributions, Is.Empty);
            Assert.That(
                snapshot.RuntimeAssetPath,
                Is.EqualTo(
                    Path.GetDirectoryName(VersionInfoAssetPath)
                        .Replace('\\', '/') +
                    "/PlayerBuildMetadata.asset"));
            Assert.That(
                snapshot.BuildInstanceId,
                Is.EqualTo("metadata-test-run"));
            Assert.That(snapshot.BuildNumber, Is.EqualTo(42));
        }

        [Test]
        public void VersionInfoData_KeepsOnlyDisplayAndSourceProvenanceFields()
        {
            string[] actual = typeof(VersionInfoData)
                .GetFields(BindingFlags.Instance | BindingFlags.Public)
                .Select(field => field.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            CollectionAssert.AreEqual(
                new[]
                {
                    "applicationDisplayVersion",
                    "applicationVersion",
                    "buildDate",
                    "buildNumber",
                    "ciProvider",
                    "ciRunId",
                    "contentVersion",
                    "identityOrigin",
                    "packageVersion",
                    "sourceBranch",
                    "sourceCommitCount",
                    "sourceCommitDate",
                    "sourceProvider",
                    "sourceRevision"
                },
                actual);
            CollectionAssert.DoesNotContain(actual, "commitHash");
            CollectionAssert.DoesNotContain(actual, "commitCount");
            CollectionAssert.DoesNotContain(actual, "commitBranch");
            CollectionAssert.DoesNotContain(actual, "commitDate");
            CollectionAssert.DoesNotContain(actual, "appBuildGuid");
            CollectionAssert.DoesNotContain(actual, "aotContractVersion");
            CollectionAssert.DoesNotContain(actual, "hotUpdateReleaseKey");
            CollectionAssert.DoesNotContain(actual, "contributions");
        }

        [Test]
        public void Freeze_WithoutHotUpdate_OrdersOptionalProviderContributions()
        {
            BuildExecutionContext context = CreateContext();
            context.RegisterBuildMetadataContribution(
                new BuildMetadataContribution(
                    "content.addressables",
                    2,
                    "{\"catalog\":\"content\"}"));
            context.RegisterBuildMetadataContribution(
                new BuildMetadataContribution(
                    "diagnostics.git",
                    1,
                    "branch=main"));

            BuildMetadataSnapshot snapshot = context.FreezeBuildMetadata(
                VersionInfoAssetPath);

            Assert.That(snapshot.Contributions.Count, Is.EqualTo(2));
            Assert.That(
                snapshot.Contributions[0].ProviderId,
                Is.EqualTo("content.addressables"));
            Assert.That(
                snapshot.Contributions[1].ProviderId,
                Is.EqualTo("diagnostics.git"));
        }

        [TestCase("Assets/NotResources/VersionInfoData.asset")]
        [TestCase("Assets/Generated/ResourcesBackup/VersionInfoData.asset")]
        public void Freeze_RejectsPathWithoutExactResourcesSegment(
            string versionInfoAssetPath)
        {
            BuildExecutionContext context = CreateContext();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    context.FreezeBuildMetadata(versionInfoAssetPath));

            StringAssert.Contains("Resources", exception.Message);
        }

        [Test]
        public void Register_DuplicateProvider_FailsClosed()
        {
            BuildExecutionContext context = CreateContext();
            context.RegisterBuildMetadataContribution(
                new BuildMetadataContribution("provider.one", 1, "first"));

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    context.RegisterBuildMetadataContribution(
                        new BuildMetadataContribution(
                            "provider.one",
                            1,
                            "second")));

            StringAssert.Contains("registered more than once", exception.Message);
        }

        [Test]
        public void Register_AfterFreeze_FailsClosed()
        {
            BuildExecutionContext context = CreateContext();
            context.FreezeBuildMetadata(
                VersionInfoAssetPath);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    context.RegisterBuildMetadataContribution(
                        new BuildMetadataContribution(
                            "provider.late",
                            1,
                            "late")));

            StringAssert.Contains("frozen", exception.Message);
        }

        [Test]
        public void Contribution_RejectsInvalidSchemaAndOversizePayload()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BuildMetadataContribution("provider.one", 0, "{}"));

            string payload = new string(
                'a',
                BuildMetadataPolicy.MaximumPayloadUtf8Bytes + 1);
            Assert.Throws<ArgumentException>(() =>
                new BuildMetadataContribution("provider.one", 1, payload));

            string unicodePayload = new string(
                '\u00e9',
                BuildMetadataPolicy.MaximumPayloadUtf8Bytes / 2 + 1);
            Assert.Throws<ArgumentException>(() =>
                new BuildMetadataContribution(
                    "provider.one",
                    1,
                    unicodePayload));
        }

        [Test]
        public void Freeze_RejectsContributionCountAndTotalPayloadBudgets()
        {
            BuildExecutionContext countContext = CreateContext();
            for (int index = 0;
                 index < BuildMetadataPolicy.MaximumContributionCount;
                 index++)
            {
                countContext.RegisterBuildMetadataContribution(
                    new BuildMetadataContribution(
                        "provider." + index,
                        1,
                        "{}"));
            }

            Assert.Throws<InvalidOperationException>(() =>
                countContext.RegisterBuildMetadataContribution(
                    new BuildMetadataContribution(
                        "provider.extra",
                        1,
                        "{}")));

            BuildExecutionContext totalContext = CreateContext();
            for (int index = 0; index < 4; index++)
            {
                totalContext.RegisterBuildMetadataContribution(
                    new BuildMetadataContribution(
                        "provider.payload." + index,
                        1,
                        new string('a', 16000)));
            }

            totalContext.RegisterBuildMetadataContribution(
                new BuildMetadataContribution(
                    "provider.payload.extra",
                    1,
                    new string('b', 2000)));

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    totalContext.FreezeBuildMetadata(
                        VersionInfoAssetPath));
            StringAssert.Contains("total limit", exception.Message);
        }

        private BuildExecutionContext CreateContext()
        {
            string buildRoot = Path.Combine(projectRoot, "Build");
            string outputDirectory = Path.Combine(
                buildRoot,
                "Windows",
                "Development");
            var request = new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.metadata",
                VersionInfoAssetPath,
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.Mono2x,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: true,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "0.1.0",
                identityOverride: BuildIdentityOverride.Empty,
                steps: Array.Empty<BuildStepInvocation>(),
                sourceCleanlinessPolicy:
                    BuildSourceCleanlinessPolicy.AllowDirtyDevelopment,
                purpose: BuildPurpose.Development);
            var context = new BuildExecutionContext(
                request,
                "metadata-test-run",
                new NoOpEventSink());
            context.Version = new BuildVersionContext(
                "0.1.0",
                "42",
                "42",
                42,
                "abcdef1",
                "42",
                "main",
                "2026-01-02T03:04:05Z",
                "git",
                Build.VersionControl.Editor.VersionControlWorkspaceEvidence.Unknown(
                    Build.VersionControl.Editor.VersionControlWorkspaceEvidence.MetadataUnavailable),
                BuildIdentityOrigin.ExplicitOverride);
            return context;
        }

        private sealed class NoOpEventSink : IBuildEventSink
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
