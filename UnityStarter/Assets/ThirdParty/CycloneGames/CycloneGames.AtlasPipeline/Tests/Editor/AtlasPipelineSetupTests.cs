using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.AtlasPipeline.Tests
{
    /// <summary>Configuration lifecycle tests for the optional Atlas Pipeline.</summary>
    public sealed class AtlasPipelineSetupTests
    {
        private const string TestRoot = "Assets/__AtlasPipelineSetupTests__";
        private const string TestSettingsPath = TestRoot + "/AtlasPipelineSettings.asset";
        private const string TestRuleFolder = TestRoot + "/AtlasRules";
        private const string CustomSettingsPath =
            TestRoot + "/ProjectConfig/Atlas/AtlasPipelineSettings.asset";
        private const string MovedSettingsPath =
            TestRoot + "/Moved/AtlasPipelineSettings.asset";

        private Func<bool> _originalBatchModeProvider;
        private string _originalSettingsOverride;
        private string _originalSettingsSearchRootOverride;
        private string _originalRuleFolderOverride;

        [SetUp]
        public void SetUp()
        {
            _originalBatchModeProvider = AtlasPipeline.BatchModeProvider;
            _originalSettingsOverride = AtlasPipeline.SettingsAssetPathOverride;
            _originalSettingsSearchRootOverride =
                AtlasPipeline.SettingsSearchRootOverride;
            _originalRuleFolderOverride = AtlasPipeline.DefaultRuleFolderOverride;

            AtlasPipeline.BatchModeProvider = () => false;
            AtlasPipeline.SettingsAssetPathOverride = TestSettingsPath;
            AtlasPipeline.SettingsSearchRootOverride = TestRoot;
            AtlasPipeline.DefaultRuleFolderOverride = TestRuleFolder;

            DeleteTestRoot();
            AssetDatabase.CreateFolder("Assets", "__AtlasPipelineSetupTests__");
            AtlasPipeline.InvalidateCache();
        }

        [TearDown]
        public void TearDown()
        {
            AtlasPipeline.BatchModeProvider = _originalBatchModeProvider;
            AtlasPipeline.SettingsAssetPathOverride = _originalSettingsOverride;
            AtlasPipeline.SettingsSearchRootOverride =
                _originalSettingsSearchRootOverride;
            AtlasPipeline.DefaultRuleFolderOverride = _originalRuleFolderOverride;

            DeleteTestRoot();
            AtlasPipeline.InvalidateCache();
        }

        private static void DeleteTestRoot()
        {
            if (AssetDatabase.IsValidFolder(TestRoot))
            {
                AssetDatabase.DeleteAsset(TestRoot);
                AssetDatabase.Refresh();
            }
        }

        private static bool SettingsAssetExists()
        {
            return AssetDatabase.LoadAssetAtPath<AtlasPipelineSettings>(TestSettingsPath) != null;
        }

        [Test]
        public void DefaultProjectPaths_UseEditorOnlyFolder()
        {
            Assert.AreEqual(
                "Assets/Editor/AtlasPipeline",
                AtlasPipelineSettings.DefaultConfigurationFolder);
            StringAssert.StartsWith(
                AtlasPipelineSettings.DefaultConfigurationFolder + "/",
                AtlasPipelineSettings.DefaultAssetPath);
            StringAssert.StartsWith(
                AtlasPipelineSettings.DefaultConfigurationFolder + "/",
                AtlasPipelineSettings.DefaultManifestPath);
            StringAssert.StartsWith(
                AtlasPipelineSettings.DefaultConfigurationFolder + "/",
                AtlasPipelineSettings.DefaultRuleAssetFolder);
        }

        [Test]
        public void Unconfigured_TryGetSettings_ReturnsNull()
        {
            Assert.IsNull(AtlasPipeline.TryGetSettings());
            Assert.IsFalse(AtlasPipeline.IsConfigured);
        }

        [Test]
        public void Unconfigured_SettingsGetter_ReturnsStableTransientDefault_WithoutWritingAsset()
        {
            AtlasPipelineSettings first = AtlasPipeline.Settings;
            AtlasPipelineSettings second = AtlasPipeline.Settings;

            Assert.IsNotNull(first);
            Assert.AreSame(first, second, "The transient default must be stable across reads.");
            Assert.AreNotEqual(
                0,
                (int)(first.hideFlags & HideFlags.DontSave),
                "The transient default must not be serialized.");
            Assert.IsFalse(SettingsAssetExists(), "Reading Settings must not create the asset.");
        }

        [Test]
        public void Unconfigured_AuditRules_ReturnsEmpty()
        {
            Assert.IsEmpty(AtlasPipeline.AuditRules());
        }

        [Test]
        public void Unconfigured_RunForBuild_DoesNotCreateAssetOrThrow()
        {
            Assert.DoesNotThrow(() => AtlasPipeline.RunForBuild(throwOnError: true));
            Assert.IsFalse(AtlasPipeline.IsConfigured);
            Assert.IsFalse(SettingsAssetExists());
        }

        [Test]
        public void ValidateForBuild_RefreshesSettingsLookupAfterInitialEmptyCache()
        {
            AtlasPipeline.SettingsAssetPathOverride = null;
            AtlasPipeline.SettingsSearchRootOverride = TestRoot;
            AtlasPipeline.DefaultRuleFolderOverride = null;
            AtlasPipeline.InvalidateCache();

            Assert.IsFalse(
                AtlasPipeline.IsConfigured,
                "The test must first cache an unconfigured project.");

            AtlasPipelineSettings settings = AtlasPipelineSettings.CreateDefault(
                TestRoot + "/AtlasPipelineManifest.txt",
                TestRuleFolder);
            AssetDatabase.CreateAsset(settings, TestSettingsPath);
            AssetDatabase.SaveAssets();

            AtlasPipeline.ValidateForBuild(includeNameScan: false);

            Assert.AreEqual(
                TestSettingsPath,
                AtlasPipeline.SettingsAssetPath,
                "Build validation must re-probe settings after initial asset import.");
        }

        [Test]
        public void CreateDefaultSettingsAsset_CreatesSettingsAndDefaultRules()
        {
            AtlasPipelineSettings created = AtlasPipeline.CreateDefaultSettingsAsset();

            Assert.IsNotNull(created);
            Assert.IsTrue(AtlasPipeline.IsConfigured);
            Assert.AreSame(created, AtlasPipeline.Settings);
            Assert.IsTrue(SettingsAssetExists());
            Assert.IsTrue(AssetDatabase.IsValidFolder(TestRuleFolder));
            Assert.AreEqual(2, created.RuleAssets.Count, "UI and Scene defaults must be migrated.");
        }

        [Test]
        public void CreateDefaultSettingsAsset_IsIdempotent()
        {
            AtlasPipelineSettings first = AtlasPipeline.CreateDefaultSettingsAsset();
            string firstGuid = AssetDatabase.AssetPathToGUID(TestSettingsPath);

            AtlasPipelineSettings second = AtlasPipeline.CreateDefaultSettingsAsset();

            Assert.AreSame(first, second);
            Assert.AreEqual(firstGuid, AssetDatabase.AssetPathToGUID(TestSettingsPath));
            Assert.AreEqual(2, second.RuleAssets.Count);
        }

        [Test]
        public void CreateDefaultSettingsAsset_AtCustomPath_UsesAdjacentDefaults()
        {
            AtlasPipeline.SettingsAssetPathOverride = null;
            AtlasPipeline.DefaultRuleFolderOverride = null;
            AtlasPipeline.InvalidateCache();

            AtlasPipelineSettings created =
                AtlasPipeline.CreateDefaultSettingsAsset(CustomSettingsPath);

            Assert.IsNotNull(created);
            Assert.AreEqual(CustomSettingsPath, AtlasPipeline.SettingsAssetPath);
            Assert.AreEqual(
                TestRoot + "/ProjectConfig/Atlas/AtlasPipelineManifest.txt",
                created.ManifestPath);
            Assert.AreEqual(
                TestRoot + "/ProjectConfig/Atlas/AtlasRules",
                created.RuleAssetFolder);
            Assert.IsTrue(AssetDatabase.IsValidFolder(created.RuleAssetFolder));
        }

        [Test]
        public void SettingsAssetMovedWithinAssets_RemainsDiscoverable()
        {
            AtlasPipeline.SettingsAssetPathOverride = null;
            AtlasPipeline.DefaultRuleFolderOverride = null;
            AtlasPipeline.InvalidateCache();
            AtlasPipelineSettings created =
                AtlasPipeline.CreateDefaultSettingsAsset(TestSettingsPath);

            Assert.IsNotNull(created);
            Assert.IsTrue(AssetDatabase.IsValidFolder(TestRoot));
            AssetDatabase.CreateFolder(TestRoot, "Moved");
            string moveError = AssetDatabase.MoveAsset(
                TestSettingsPath,
                MovedSettingsPath);
            Assert.IsEmpty(moveError);
            AtlasPipeline.InvalidateCache();

            Assert.IsTrue(AtlasPipeline.IsConfigured);
            Assert.AreEqual(MovedSettingsPath, AtlasPipeline.SettingsAssetPath);
            Assert.IsNotNull(AtlasPipeline.TryGetSettings());
        }

        [Test]
        public void MultipleSettingsAssets_AreRejected()
        {
            AtlasPipeline.SettingsAssetPathOverride = null;
            AtlasPipeline.DefaultRuleFolderOverride = null;
            AtlasPipeline.InvalidateCache();
            AtlasPipelineSettings created =
                AtlasPipeline.CreateDefaultSettingsAsset(CustomSettingsPath);

            Assert.IsNotNull(created);
            var duplicate =
                ScriptableObject.CreateInstance<AtlasPipelineSettings>();
            AssetDatabase.CreateAsset(
                duplicate,
                TestRoot + "/DuplicateAtlasPipelineSettings.asset");
            AssetDatabase.SaveAssets();
            AtlasPipeline.InvalidateCache();

            Assert.IsFalse(AtlasPipeline.IsConfigured);
            Assert.IsNull(AtlasPipeline.TryGetSettings());
            StringAssert.Contains(
                "Multiple AtlasPipelineSettings assets",
                AtlasPipeline.SettingsLookupError);
        }

        [Test]
        public void InvalidManifestPath_BlocksBuildValidation()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();
            AtlasPipelineSettings settings = AtlasPipeline.Settings;
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("manifestPath").stringValue =
                "ProjectSettings/AtlasManifest.txt";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            System.Collections.Generic.IReadOnlyList<string> errors =
                AtlasPipeline.ValidateForBuild();

            CollectionAssert.Contains(
                errors,
                "Atlas manifest path 'ProjectSettings/AtlasManifest.txt' is invalid. "
                + "Use a project-relative file path under Assets.");
        }

        [Test]
        public void ManifestPathOverride_IsExposedByPipeline()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();
            AtlasPipelineSettings settings = AtlasPipeline.Settings;
            const string customManifestPath =
                TestRoot + "/Build/AtlasPipelineManifest.txt";
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("manifestPath").stringValue =
                customManifestPath;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            Assert.AreEqual(customManifestPath, AtlasPipeline.ManifestPath);
        }

        [Test]
        public void PathGuids_FollowMovedManifestAndRuleFolder()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();
            AtlasPipelineSettings settings = AtlasPipeline.Settings;

            string originalRules = TestRoot + "/OriginalRules";
            string movedRules = TestRoot + "/MovedRules";
            AssetDatabase.CreateFolder(TestRoot, "OriginalRules");
            string rulesGuid = AssetDatabase.AssetPathToGUID(originalRules);

            string originalManifest = TestRoot + "/Manifest.txt";
            string movedManifest = TestRoot + "/MovedManifest.txt";
            string projectRoot =
                Path.GetDirectoryName(Application.dataPath);
            File.WriteAllText(
                Path.Combine(
                    projectRoot,
                    originalManifest.Replace('/', Path.DirectorySeparatorChar)),
                "test");
            AssetDatabase.ImportAsset(originalManifest);
            string manifestGuid =
                AssetDatabase.AssetPathToGUID(originalManifest);

            var serialized = new SerializedObject(settings);
            serialized.FindProperty("ruleAssetFolder").stringValue =
                originalRules;
            serialized.FindProperty("ruleAssetFolderGuid").stringValue =
                rulesGuid;
            serialized.FindProperty("manifestPath").stringValue =
                originalManifest;
            serialized.FindProperty("manifestGuid").stringValue =
                manifestGuid;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsEmpty(AssetDatabase.MoveAsset(originalRules, movedRules));
            Assert.IsEmpty(
                AssetDatabase.MoveAsset(originalManifest, movedManifest));

            Assert.AreEqual(movedRules, settings.NormalizedRuleAssetFolder);
            Assert.AreEqual(movedManifest, settings.NormalizedManifestPath);
        }

        [Test]
        public void MissingOutputFolder_AddsBuildWarning()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();
            AtlasPipelineSettings settings = AtlasPipeline.Settings;
            string missingOutput = TestRoot + "/MissingOutput";
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("outputAtlasFolder").stringValue =
                missingOutput;
            serialized.FindProperty("outputAtlasFolderGuid").stringValue =
                string.Empty;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var warnings = new List<string>();
            AtlasPipeline.ValidateForBuild(
                includeNameScan: false,
                warnings: warnings);

            Assert.IsTrue(
                warnings.Exists(
                    warning => warning.IndexOf(
                        $"Output atlas folder '{missingOutput}' does not exist yet.",
                        StringComparison.Ordinal) >= 0));
        }

        [Test]
        public void CreateDefaultSettingsAsset_ThenSnapshot_SeesDefaultRules()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();

            AtlasPipelineSnapshot snapshot = AtlasPipeline.GetSnapshot();

            Assert.AreEqual(2, snapshot.RuleCount, "The idle pipeline must pick up the new config.");
        }

        [Test]
        public void DeleteThenRecreate_ReturnsToUnconfiguredThenConfigured()
        {
            AtlasPipeline.CreateDefaultSettingsAsset();
            Assert.IsTrue(AtlasPipeline.IsConfigured);

            AssetDatabase.DeleteAsset(TestSettingsPath);
            AtlasPipeline.InvalidateCache();

            Assert.IsFalse(AtlasPipeline.IsConfigured);
            Assert.IsNull(AtlasPipeline.TryGetSettings());

            AtlasPipelineSettings recreated = AtlasPipeline.CreateDefaultSettingsAsset();
            Assert.IsNotNull(recreated);
            Assert.IsTrue(AtlasPipeline.IsConfigured);
        }

        [Test]
        public void BatchMode_CreateDefaultSettingsAsset_RefusesToWrite()
        {
            AtlasPipeline.BatchModeProvider = () => true;

            AtlasPipelineSettings created = AtlasPipeline.CreateDefaultSettingsAsset();

            Assert.IsNull(created);
            Assert.IsFalse(AtlasPipeline.IsConfigured);
            Assert.IsFalse(SettingsAssetExists());
        }

        [Test]
        public void Soak_SettingsGetter_1000Reads_NeverCreatesAsset()
        {
            for (int i = 0; i < 1000; i++)
            {
                Assert.IsNotNull(AtlasPipeline.Settings);
                Assert.IsNull(AtlasPipeline.TryGetSettings());
            }

            Assert.IsFalse(AtlasPipeline.IsConfigured);
            Assert.IsFalse(SettingsAssetExists());
        }

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(42)]
        [TestCase(1337)]
        public void DeterministicStateMachine_AlternatingConfiguredAndUnconfigured(int seed)
        {
            var random = new System.Random(seed);
            for (int round = 0; round < 20; round++)
            {
                if (random.Next(0, 2) == 0)
                {
                    AtlasPipeline.CreateDefaultSettingsAsset();
                }
                else if (SettingsAssetExists())
                {
                    AssetDatabase.DeleteAsset(TestSettingsPath);
                    AtlasPipeline.InvalidateCache();
                }

                bool expected = SettingsAssetExists();
                Assert.AreEqual(expected, AtlasPipeline.IsConfigured, $"seed={seed} round={round}");
                Assert.IsNotNull(AtlasPipeline.Settings, $"seed={seed} round={round}");
            }
        }
    }
}
