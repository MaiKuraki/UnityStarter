using System;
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

        private Func<bool> _originalBatchModeProvider;
        private string _originalSettingsOverride;
        private string _originalRuleFolderOverride;

        [SetUp]
        public void SetUp()
        {
            _originalBatchModeProvider = AtlasPipeline.BatchModeProvider;
            _originalSettingsOverride = AtlasPipeline.SettingsAssetPathOverride;
            _originalRuleFolderOverride = AtlasPipeline.DefaultRuleFolderOverride;

            AtlasPipeline.BatchModeProvider = () => false;
            AtlasPipeline.SettingsAssetPathOverride = TestSettingsPath;
            AtlasPipeline.DefaultRuleFolderOverride = TestRuleFolder;

            DeleteTestRoot();
            AtlasPipeline.InvalidateCache();
        }

        [TearDown]
        public void TearDown()
        {
            AtlasPipeline.BatchModeProvider = _originalBatchModeProvider;
            AtlasPipeline.SettingsAssetPathOverride = _originalSettingsOverride;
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
