using System;
using System.IO;
using Build.Pipeline.Editor;
using Build.VersionControl.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Focused regression tests for the interactive-iteration build-pipeline fix:
    /// non-batch Development builds and LocalReleasePreview builds must resolve to a
    /// stable, non-version-controlled local version (so they never collide with committed
    /// output) and must be flagged as overwritable without weakening release immutability.
    /// </summary>
    public sealed class LocalReleasePreviewBuildTests
    {
        [Test]
        public void LocalReleasePreview_ResolvesStableLocalVersionIgnoringVersionControl()
        {
            BuildRequest preview = CreateRequest("0.1.0", BuildPurpose.LocalReleasePreview);
            BuildVersionContext context = BuildVersionResolver.Resolve(
                preview,
                new StubVersionControlProvider());

            Assert.That(context.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalPreview));
            Assert.That(context.PackageVersion, Is.EqualTo("9000002"));
            Assert.That(context.BuildNumber, Is.EqualTo(9000002L));
            Assert.That(context.CommitHash, Is.EqualTo("local-preview"));
            // The preview must NOT consume the version-controlled commit-count namespace.
            Assert.That(context.PackageVersion, Is.Not.EqualTo("0.1.0.22"));
        }

        [Test]
        public void LocalReleasePreview_StaysLocalWhenVersionControlUnavailable()
        {
            BuildRequest preview = CreateRequest("0.1.0", BuildPurpose.LocalReleasePreview);
            BuildVersionContext context = BuildVersionResolver.Resolve(preview, null);

            Assert.That(context.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalPreview));
            Assert.That(context.PackageVersion, Is.EqualTo("9000002"));
        }

        [Test]
        public void LocalUpdatePreview_ResolvesDistinctStableLocalVersion()
        {
            BuildRequest preview = CreateRequest(
                "0.1.0",
                BuildPurpose.LocalUpdatePreview);
            BuildVersionContext context = BuildVersionResolver.Resolve(
                preview,
                new StubVersionControlProvider());

            Assert.That(
                context.IdentityOrigin,
                Is.EqualTo(BuildIdentityOrigin.LocalUpdatePreview));
            Assert.That(context.PackageVersion, Is.EqualTo("9000003"));
            Assert.That(context.BuildNumber, Is.EqualTo(9000003L));
            Assert.That(
                context.CommitHash,
                Is.EqualTo("local-update-preview"));
            Assert.That(context.PackageVersion, Is.Not.EqualTo("0.1.0.22"));
        }

        [Test]
        public void LocalUpdatePreview_KeepsSharedBuildRootAndIsolatesOutput()
        {
            string projectRoot = Path.GetTempPath();
            string buildRoot = Path.Combine(projectRoot, "Build");
            BuildRequest request = CreateLocalUpdateRequest(
                projectRoot,
                buildRoot,
                Path.Combine(
                    buildRoot,
                    "LocalPreview",
                    "UpdateBundle"));

            Assert.That(request.CanPublishReleaseBaseline, Is.False);
            Assert.That(request.CanConsumeReleaseBaseline, Is.True);
            Assert.DoesNotThrow(
                () => BuildRequestFactory.ValidateLocalUpdatePreviewRequest(
                    request));
        }

        [Test]
        public void LocalUpdatePreview_RejectsOutputOutsideLocalPreviewDirectory()
        {
            string projectRoot = Path.GetTempPath();
            string buildRoot = Path.Combine(projectRoot, "Build");
            BuildRequest request = CreateLocalUpdateRequest(
                projectRoot,
                buildRoot,
                Path.Combine(buildRoot, "UpdateBundle"));

            Assert.Throws<BuildFailedException>(
                () => BuildRequestFactory.ValidateLocalUpdatePreviewRequest(
                    request));
        }

        [Test]
        public void InteractiveDevelopment_ResolvesStableLocalVersionIgnoringVersionControl()
        {
            BuildRequest development = CreateRequest("0.1.0", BuildPurpose.Development);
            BuildVersionContext context = BuildVersionResolver.Resolve(
                development,
                new StubVersionControlProvider());

            Assert.That(context.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalDevelopment));
            Assert.That(context.PackageVersion, Is.EqualTo("9000001"));
            Assert.That(context.BuildNumber, Is.EqualTo(9000001L));
            Assert.That(context.CommitHash, Is.EqualTo("local"));
            // The interactive Development build must NOT consume the commit-count namespace.
            Assert.That(context.PackageVersion, Is.Not.EqualTo("0.1.0.22"));
        }

        [Test]
        public void LocalDevelopment_And_LocalPreview_ResolveDistinctStableVersions()
        {
            BuildVersionContext development = BuildVersionResolver.Resolve(
                CreateRequest("0.1.0", BuildPurpose.Development),
                new StubVersionControlProvider());
            BuildVersionContext preview = BuildVersionResolver.Resolve(
                CreateRequest("0.1.0", BuildPurpose.LocalReleasePreview),
                new StubVersionControlProvider());

            // The two interactive local purposes must resolve to distinct package
            // versions so their YooAsset/Player output directories never overwrite each other.
            Assert.That(development.PackageVersion, Is.Not.EqualTo(preview.PackageVersion));
            Assert.That(development.BuildNumber, Is.Not.EqualTo(preview.BuildNumber));
            Assert.That(development.BuildNumber, Is.EqualTo(9000001L));
            Assert.That(preview.BuildNumber, Is.EqualTo(9000002L));
            Assert.That(development.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalDevelopment));
            Assert.That(preview.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalPreview));
            // Neither consumes the version-controlled commit-count namespace.
            Assert.That(development.PackageVersion, Is.Not.EqualTo("0.1.0.22"));
            Assert.That(preview.PackageVersion, Is.Not.EqualTo("0.1.0.22"));
        }

        [Test]
        public void BatchDevelopmentWithoutExplicitResourceVersion_FailsClosed()
        {
            BuildRequest development = CreateRequest(
                "0.1.0",
                BuildPurpose.Development,
                batchMode: true);
            BuildFailedException exception = Assert.Throws<BuildFailedException>(
                () => BuildVersionResolver.Resolve(
                    development,
                    new StubVersionControlProvider()));

            StringAssert.Contains("-pipelineContentVersion", exception.Message);
        }

        [Test]
        public void ReleaseWithExplicitResourceVersion_UsesProvidedVersion()
        {
            BuildRequest release = CreateRequest(
                "0.1.0",
                BuildPurpose.Release,
                identityOverride: new BuildIdentityOverride(
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    "res-1.0.22"));
            BuildVersionContext context = BuildVersionResolver.Resolve(
                release,
                new StubVersionControlProvider());

            Assert.That(context.ContentVersion, Is.EqualTo("res-1.0.22"));
            Assert.That(context.PackageVersion, Is.EqualTo("res-1.0.22"));
            Assert.That(context.CommitHash, Is.EqualTo("deadbeef"));
            Assert.That(context.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.ExplicitOverride));
        }

        [Test]
        public void LocalReleasePreview_ExplicitContentVersionOverrideWinsOverSentinel()
        {
            BuildRequest preview = CreateRequest(
                "0.1.0",
                BuildPurpose.LocalReleasePreview,
                identityOverride: new BuildIdentityOverride(
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    "res-1.0.9"));
            BuildVersionContext context = BuildVersionResolver.Resolve(
                preview,
                new StubVersionControlProvider());

            Assert.That(context.ContentVersion, Is.EqualTo("res-1.0.9"));
            Assert.That(context.PackageVersion, Is.EqualTo("res-1.0.9"));
            Assert.That(context.BuildNumber, Is.EqualTo(9000002L));
            Assert.That(context.IdentityOrigin, Is.EqualTo(BuildIdentityOrigin.LocalPreview));
        }

        [Test]
        public void AssetContentBuildRequest_Purpose_DrivesIsLocalPreview()
        {
            var preview = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.1",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                false,
                BuildPurpose.LocalReleasePreview);
            var release = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.1",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                false,
                BuildPurpose.Release);

            Assert.That(preview.IsLocalPreview, Is.True);
            Assert.That(preview.IsLocalUpdatePreview, Is.False);
            Assert.That(preview.Purpose, Is.EqualTo(BuildPurpose.LocalReleasePreview));
            Assert.That(release.IsLocalPreview, Is.False);

            var updatePreview = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.1",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                false,
                BuildPurpose.LocalUpdatePreview);
            Assert.That(updatePreview.IsLocalPreview, Is.True);
            Assert.That(updatePreview.IsLocalUpdatePreview, Is.True);
        }

        [Test]
        public void AssetContentBuildRequest_IsLocalIterationAndReplaceExactVersion_AreContractDriven()
        {
            var interactiveDevelopment = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.1",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                batchMode: false,
                purpose: BuildPurpose.Development);
            var interactivePreview = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.1",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                batchMode: false,
                purpose: BuildPurpose.LocalReleasePreview);
            var batchDevelopment = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.22",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                batchMode: true,
                purpose: BuildPurpose.Development);
            var replaceExact = new AssetContentBuildRequest(
                "id",
                BuildTarget.StandaloneWindows64,
                "0.1.0.22",
                Path.GetTempPath(),
                null,
                BuildIncrementality.Clean,
                batchMode: true,
                purpose: BuildPurpose.Release,
                replaceExactVersion: true);

            Assert.That(interactiveDevelopment.IsLocalIteration, Is.True);
            Assert.That(interactiveDevelopment.IsLocalPreview, Is.False);
            Assert.That(interactivePreview.IsLocalIteration, Is.True);
            Assert.That(interactivePreview.IsLocalPreview, Is.True);
            Assert.That(batchDevelopment.IsLocalIteration, Is.False);
            Assert.That(replaceExact.ReplaceExactVersion, Is.True);
            Assert.That(replaceExact.IsLocalIteration, Is.False);
            Assert.That(interactiveDevelopment.ReplaceExactVersion, Is.False);
        }

        private static BuildRequest CreateRequest(
            string applicationVersion,
            BuildPurpose purpose,
            bool batchMode = false,
            BuildIdentityOverride identityOverride = null)
        {
            return new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.test",
                "Assets/Build/Runtime/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.Mono2x,
                Path.GetTempPath(),
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "out.exe"),
                Path.GetTempPath(),
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: purpose == BuildPurpose.Development,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: batchMode,
                applicationVersion: applicationVersion,
                identityOverride: identityOverride ?? BuildIdentityOverride.Empty,
                steps: Array.Empty<BuildStepInvocation>(),
                sourceCleanlinessPolicy: purpose == BuildPurpose.LocalReleasePreview
                    || purpose == BuildPurpose.LocalUpdatePreview
                    ? BuildSourceCleanlinessPolicy.AllowDirtyLocalRelease
                    : purpose == BuildPurpose.Development
                        ? BuildSourceCleanlinessPolicy.AllowDirtyDevelopment
                        : BuildSourceCleanlinessPolicy.RequireClean,
                purpose: purpose);
        }

        private static BuildRequest CreateLocalUpdateRequest(
            string projectRoot,
            string buildRoot,
            string outputDirectory)
        {
            return new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.test",
                "Assets/Build/Runtime/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.IL2CPP,
                projectRoot,
                buildRoot,
                outputDirectory,
                outputDirectory,
                outputIsFolder: true,
                deleteDebugFiles: true,
                debugBuild: false,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "0.1.0",
                identityOverride: BuildIdentityOverride.Empty,
                steps: new[]
                {
                    new BuildStepInvocation(
                        "content",
                        BuildStepTypeIds.AssetContent)
                },
                sourceCleanlinessPolicy:
                    BuildSourceCleanlinessPolicy.AllowDirtyLocalRelease,
                purpose: BuildPurpose.LocalUpdatePreview);
        }

        private sealed class StubVersionControlProvider : IVersionControlProvider
        {
            public VersionControlMetadata Capture()
            {
                return new VersionControlMetadata(
                    "git",
                    "deadbeef",
                    "22",
                    "main",
                    "2024-01-01",
                    VersionControlWorkspaceEvidence.Unknown(
                        VersionControlWorkspaceEvidence.MetadataUnavailable));
            }
        }
    }
}
