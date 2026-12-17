using System;
using System.Collections.Generic;
using System.IO;
using Build.Pipeline.Editor;
using Build.Pipeline.Integrations.YooAsset3;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Editor.Integrations.YooAsset3.Tests
{
    public sealed class YooAsset3CapabilityFilterTests
    {
        [Test]
        public void Collector_FailsClosedWithoutActiveBuildRequest()
        {
            var collector = new BuildCapabilityGateCollector();
            var data = new YooAsset.Editor.AssetFilterRuleData(
                "Assets/GameContent/Binary/CompiledDLL/Cheat/Cheat.dll.bytes",
                "Assets/GameContent/Binary/CompiledDLL/Cheat",
                "Cheat.Binary",
                "capability=cheat;when=enabled");

            Assert.That(collector.IsCollectAsset(data), Is.False);
        }

        [Test]
        public void Collector_UsesExplicitEditorSimulationCapabilitiesWithoutBuildRequest()
        {
            var collector = new BuildCapabilityGateCollector();
            var data = new YooAsset.Editor.AssetFilterRuleData(
                "Assets/GameContent/Binary/CompiledDLL/Cheat/Cheat.dll.bytes",
                "Assets/GameContent/Binary/CompiledDLL/Cheat",
                "Cheat.Binary",
                "capability=cheat;when=enabled");

            using (YooAssetEditorSimulationCapabilities.Begin(
                       new[] { BuildCapabilityIds.Cheat }))
            {
                Assert.That(collector.IsCollectAsset(data), Is.True);
            }

            using (YooAssetEditorSimulationCapabilities.Begin(
                       Array.Empty<string>()))
            {
                Assert.That(collector.IsCollectAsset(data), Is.False);
            }

            Assert.That(collector.IsCollectAsset(data), Is.False);
        }

        [Test]
        public void Collector_AlwaysModeDoesNotRequireBuildRequest()
        {
            var collector = new BuildCapabilityGateCollector();
            var data = new YooAsset.Editor.AssetFilterRuleData(
                "Assets/Example/Always.bytes",
                "Assets/Example",
                "Always",
                "capability=cheat;when=always");

            Assert.That(collector.IsCollectAsset(data), Is.True);
        }

        [Test]
        public void Collector_UsesBuildRequestAndRestoresNestedScope()
        {
            var collector = new BuildCapabilityGateCollector();
            var data = new YooAsset.Editor.AssetFilterRuleData(
                "Assets/GameContent/Binary/CompiledDLL/Cheat/Cheat.dll.bytes",
                "Assets/GameContent/Binary/CompiledDLL/Cheat",
                "Cheat.Binary",
                "capability=cheat;when=enabled");

            using (YooAssetBuildCapabilityScope.Begin(
                       CreateRequest(capabilityEnabled: false)))
            {
                Assert.That(collector.IsCollectAsset(data), Is.False);
                using (YooAssetBuildCapabilityScope.Begin(
                           CreateRequest(capabilityEnabled: true)))
                {
                    Assert.That(collector.IsCollectAsset(data), Is.True);
                }

                Assert.That(collector.IsCollectAsset(data), Is.False);
            }

            Assert.That(collector.IsCollectAsset(data), Is.False);
        }

        [Test]
        public void PackagePolicy_SkipsDisabledCapabilityAndRecordsWarning()
        {
            var profile = new YooAssetPackageProfile
            {
                packageName = "PKG_Example.Cheat"
            };
            profile.capabilityGate.Configure(
                BuildCapabilityIds.Cheat,
                BuildCapabilityGateMode.Enabled);
            var warnings = new List<string>();

            bool include = YooAsset3CapabilityPolicy.ShouldIncludePackage(
                CreateContentRequest(capabilityEnabled: false),
                profile,
                warnings,
                out string error);

            Assert.That(include, Is.False);
            Assert.That(error, Is.Empty);
            Assert.That(warnings, Has.Count.EqualTo(1));
            StringAssert.Contains(
                "skipped by capability gate",
                warnings[0]);
        }

        [Test]
        public void PackagePolicy_RequiresBuildRequestForGatedPackage()
        {
            var profile = new YooAssetPackageProfile
            {
                packageName = "PKG_Example.Cheat"
            };
            profile.capabilityGate.Configure(
                BuildCapabilityIds.Cheat,
                BuildCapabilityGateMode.Enabled);

            bool include = YooAsset3CapabilityPolicy.ShouldIncludePackage(
                CreateContentRequest(buildRequest: null),
                profile,
                new List<string>(),
                out string error);

            Assert.That(include, Is.False);
            StringAssert.Contains("active BuildRequest", error);
        }

        [Test]
        public void PackagePolicy_AlwaysPackageDoesNotRequireBuildRequest()
        {
            var profile = new YooAssetPackageProfile
            {
                packageName = "PKG_Example"
            };

            bool include = YooAsset3CapabilityPolicy.ShouldIncludePackage(
                CreateContentRequest(buildRequest: null),
                profile,
                new List<string>(),
                out string error);

            Assert.That(include, Is.True);
            Assert.That(error, Is.Empty);
        }

        private static AssetContentBuildRequest CreateContentRequest(
            bool capabilityEnabled)
        {
            return CreateContentRequest(
                CreateRequest(capabilityEnabled));
        }

        private static AssetContentBuildRequest CreateContentRequest(
            BuildRequest buildRequest)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            return new AssetContentBuildRequest(
                "content",
                BuildTarget.StandaloneWindows64,
                "1.0.0.1",
                projectRoot,
                configuration: null,
                incrementality: BuildIncrementality.Clean,
                batchMode: false,
                purpose: BuildPurpose.LocalReleasePreview,
                buildRequest: buildRequest);
        }

        private static BuildRequest CreateRequest(bool capabilityEnabled)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string buildRoot = Path.Combine(
                projectRoot,
                "Build",
                "Tests",
                "YooAssetCapability");
            string outputDirectory = Path.Combine(buildRoot, "Player");
            return new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.capability",
                "Assets/Build/Runtime/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                capabilityEnabled
                    ? CheatBuildMode.Enabled
                    : CheatBuildMode.Disabled,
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
                steps: Array.Empty<BuildStepInvocation>(),
                sourceCleanlinessPolicy:
                    BuildSourceCleanlinessPolicy.AllowDirtyLocalRelease,
                purpose: BuildPurpose.LocalReleasePreview);
        }
    }
}
