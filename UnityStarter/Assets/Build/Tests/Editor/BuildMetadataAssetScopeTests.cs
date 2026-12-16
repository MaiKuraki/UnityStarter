using System;
using System.Collections.Generic;
using System.IO;
using Build.Data;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildMetadataAssetScopeTests
    {
        private string projectRoot;
        private string testRootAssetPath;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string testDirectory = BuildTestAssetPaths.GetSourceDirectory();
            testRootAssetPath =
                testDirectory + "/__BuildMetadataAssetScopeTests_" +
                Guid.NewGuid().ToString("N");
            Assert.That(
                AssetDatabase.CreateFolder(
                    testDirectory,
                    Path.GetFileName(testRootAssetPath)),
                Is.Not.Empty);
            Assert.That(
                AssetDatabase.CreateFolder(testRootAssetPath, "Resources"),
                Is.Not.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.Refresh(
                ImportAssetOptions.ForceUpdate |
                ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.IsValidFolder(testRootAssetPath))
            {
                Assert.That(
                    AssetDatabase.DeleteAsset(testRootAssetPath),
                    Is.True);
            }
        }

        [Test]
        public void CreateAndDispose_WritesRuntimeMetadataAndRestoresAbsence()
        {
            BuildExecutionContext context = CreateContext();
            context.RegisterBuildMetadataContribution(
                new BuildMetadataContribution(
                    "content.addressables",
                    3,
                    "{\"catalog\":\"content\"}"));
            BuildMetadataSnapshot snapshot = context.FreezeBuildMetadata(
                testRootAssetPath + "/Resources/VersionInfoData.asset");

            BuildMetadataAssetScope scope =
                BuildMetadataAssetScope.Create(snapshot);
            try
            {
                PlayerBuildMetadataData installed =
                    AssetDatabase.LoadAssetAtPath<PlayerBuildMetadataData>(
                        snapshot.RuntimeAssetPath);
                Assert.That(installed, Is.Not.Null);
                Assert.That(
                    installed.schemaVersion,
                    Is.EqualTo(PlayerBuildMetadataData.CurrentSchemaVersion));
                Assert.That(installed.transientGenerated, Is.True);
                Assert.That(installed.buildInstanceId, Is.EqualTo("scope-test"));
                Assert.That(installed.buildNumber, Is.EqualTo(42));
                Assert.That(installed.target, Is.EqualTo("StandaloneWindows64"));
                Assert.That(installed.scriptingBackend, Is.EqualTo("Mono2x"));
                Assert.That(
                    installed.contributions,
                    Has.Length.EqualTo(1));
                Assert.That(
                    installed.contributions[0].providerId,
                    Is.EqualTo("content.addressables"));
                Assert.That(
                    installed.contributions[0].payload,
                    Is.EqualTo("{\"catalog\":\"content\"}"));
            }
            finally
            {
                scope.Dispose();
            }

            Assert.That(
                File.Exists(ToAbsolutePath(snapshot.RuntimeAssetPath)),
                Is.False);
            Assert.That(
                File.Exists(
                    ToAbsolutePath(snapshot.RuntimeAssetPath + ".meta")),
                Is.False);
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(
                    snapshot.RuntimeAssetPath),
                Is.Null);
        }

        [Test]
        public void Create_WhenReservedPathIsOccupied_FailsClosed()
        {
            BuildExecutionContext context = CreateContext();
            BuildMetadataSnapshot snapshot = context.FreezeBuildMetadata(
                testRootAssetPath + "/Resources/VersionInfoData.asset");
            var existing = ScriptableObject.CreateInstance<VersionInfoData>();
            AssetDatabase.CreateAsset(existing, snapshot.RuntimeAssetPath);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    BuildMetadataAssetScope.Create(snapshot));

            StringAssert.Contains("reserved", exception.Message);
        }

        [Test]
        public void Create_ReplacesEndedGeneratedAssetFromInterruptedBuild()
        {
            BuildExecutionContext context = CreateContext();
            BuildMetadataSnapshot snapshot = context.FreezeBuildMetadata(
                testRootAssetPath + "/Resources/VersionInfoData.asset");
            var stale = ScriptableObject.CreateInstance<
                PlayerBuildMetadataData>();
            stale.buildInstanceId = "interrupted-run";
            stale.transientGenerated = true;
            AssetDatabase.CreateAsset(stale, snapshot.RuntimeAssetPath);

            using (BuildMetadataAssetScope.Create(snapshot))
            {
                PlayerBuildMetadataData recovered =
                    AssetDatabase.LoadAssetAtPath<PlayerBuildMetadataData>(
                        snapshot.RuntimeAssetPath);
                Assert.That(recovered, Is.Not.Null);
                Assert.That(
                    recovered.buildInstanceId,
                    Is.EqualTo(snapshot.BuildInstanceId));
            }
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
                testRootAssetPath + "/Resources/VersionInfoData.asset",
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
                "scope-test",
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

        private string ToAbsolutePath(string assetPath)
        {
            return Path.Combine(
                projectRoot,
                assetPath.Replace('/', Path.DirectorySeparatorChar));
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
