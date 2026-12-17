using System;
using NUnit.Framework;
using UnityEditor;
using YooAsset.Editor;

namespace Build.Pipeline.Editor.Integrations.YooAsset3.Tests
{
    public sealed class YooAsset3BuildPlanTests
    {
        [Test]
        public void Create_ScriptablePipeline_AssignsDedicatedMonoScriptBundle()
        {
            var profile = new YooAssetPackageProfile
            {
                packageName = "DefaultPackage",
                buildPipeline = YooAssetBuildPipelineKind.Scriptable
            };

            YooAsset3PackageBuildPlan plan = YooAsset3BuildParameterFactory.Create(
                CreateRequest(),
                profile,
                "build-output",
                "bundled-output",
                string.Empty);

            var parameters = plan.Parameters as ScriptableBuildParameters;
            Assert.That(parameters, Is.Not.Null);

            string expected = DefaultBundlePackRule.CreateMonosPackRuleResult()
                .GetBundleName(
                    profile.packageName,
                    BundleCollectorSettingData.Setting.UniqueBundleName);
            Assert.That(expected, Is.Not.Empty);
            Assert.That(parameters.MonoScriptsBundleName, Is.EqualTo(expected));
            Assert.That(parameters.BuiltinShadersBundleName, Is.Not.Empty);
        }

        private static AssetContentBuildRequest CreateRequest()
        {
            return new AssetContentBuildRequest(
                "monoscript-bundle-test",
                BuildTarget.StandaloneWindows64,
                "1.0.0",
                Environment.CurrentDirectory,
                null,
                BuildIncrementality.Clean,
                false,
                BuildPurpose.Release);
        }
    }
}
