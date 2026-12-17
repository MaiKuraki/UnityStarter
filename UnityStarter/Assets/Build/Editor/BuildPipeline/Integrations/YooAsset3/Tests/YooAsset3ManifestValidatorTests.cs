using System.Collections.Generic;
using NUnit.Framework;

namespace Build.Pipeline.Editor.Integrations.YooAsset3.Tests
{
    public sealed class YooAsset3ManifestValidatorTests
    {
        private static readonly string[] BundleNames =
        {
            "defaultpackage_assets_prefabs.bundle",
            "defaultpackage_unitymonos.bundle",
            "defaultpackage_unityshaders.bundle"
        };

        [Test]
        public void ValidateMonoScriptDependencies_DeclaredByEveryPrefab_HasNoFailures()
        {
            var failures = new List<string>();

            YooAsset3ManifestValidator.ValidateMonoScriptDependencies(
                "ScriptableBuildPipeline",
                "DefaultPackage",
                BundleNames,
                new[]
                {
                    Asset("Assets/UI/DebugSheet.prefab", 1, 2),
                    Asset("Assets/UI/Console.prefab", 1),
                    Asset("Assets/Data/Catalog.bytes", 2)
                },
                failures);

            Assert.That(failures, Is.Empty);
        }

        [Test]
        public void ValidateMonoScriptDependencies_NoMonoScriptBundle_Fails()
        {
            var failures = new List<string>();

            YooAsset3ManifestValidator.ValidateMonoScriptDependencies(
                "ScriptableBuildPipeline",
                "DefaultPackage",
                new[] { "defaultpackage_assets_prefabs.bundle" },
                new[] { Asset("Assets/UI/DebugSheet.prefab") },
                failures);

            Assert.That(
                string.Join("; ", failures),
                Does.Contain("no MonoScript bundle"));
        }

        [Test]
        public void ValidateMonoScriptDependencies_NoPrefabs_RequiresNoMonoScriptBundle()
        {
            var failures = new List<string>();

            YooAsset3ManifestValidator.ValidateMonoScriptDependencies(
                "ScriptableBuildPipeline",
                "Code",
                new[] { "code_assets_aotdll.bundle" },
                new[] { Asset("Assets/Binary/AOT.bytes") },
                failures);

            Assert.That(failures, Is.Empty);
        }

        [Test]
        public void ValidateMonoScriptDependencies_PrefabMissingDependency_FailsWithAssetPath()
        {
            var failures = new List<string>();

            YooAsset3ManifestValidator.ValidateMonoScriptDependencies(
                "ScriptableBuildPipeline",
                "DefaultPackage",
                BundleNames,
                new[] { Asset("Assets/UI/DebugSheet.prefab", 2) },
                failures);

            Assert.That(
                string.Join("; ", failures),
                Does.Contain("Assets/UI/DebugSheet.prefab"));
        }

        [Test]
        public void ValidateMonoScriptDependencies_NonScriptablePipeline_IsIgnored()
        {
            var failures = new List<string>();

            YooAsset3ManifestValidator.ValidateMonoScriptDependencies(
                "RawFileBuildPipeline",
                "DefaultPackage",
                new[] { "defaultpackage_assets_prefabs.bundle" },
                new[] { Asset("Assets/UI/DebugSheet.prefab") },
                failures);

            Assert.That(failures, Is.Empty);
        }

        private static YooAsset3ManifestValidator.ManifestAsset Asset(
            string assetPath,
            params int[] dependentBundleIds)
        {
            return new YooAsset3ManifestValidator.ManifestAsset(
                assetPath,
                dependentBundleIds);
        }
    }
}
