using System;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildConfigurationAuthoringTests
    {
        private string assetFolder;

        [SetUp]
        public void SetUp()
        {
            assetFolder = "Assets/__BuildConfigurationAuthoringTests_" +
                          Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(assetFolder));
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrWhiteSpace(assetFolder))
            {
                AssetDatabase.DeleteAsset(assetFolder);
            }
        }

        [Test]
        public void ValidateConfigurationType_RejectsNullAndNonScriptableObject()
        {
            Assert.That(
                BuildConfigurationAssetFactory.ValidateConfigurationType(null, out _),
                Is.False);
            Assert.That(
                BuildConfigurationAssetFactory.ValidateConfigurationType(typeof(string), out _),
                Is.False);
        }

        [Test]
        public void ValidateConfigurationType_AcceptsTypeWithDedicatedMonoScript()
        {
            Assert.That(
                BuildConfigurationAssetFactory.ValidateConfigurationType(
                    typeof(PlayerBuildConfiguration),
                    out string error),
                Is.True,
                error);
        }

        [Test]
        public void HasResolvableScriptReference_DistinguishesGuidFromClassIdentifierFallback()
        {
            string healthyPath = assetFolder + "/Healthy.asset";
            string brokenPath = assetFolder + "/Broken.asset";

            WriteAsset(
                healthyPath,
                "  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}\n" +
                "  m_EditorClassIdentifier: \n" +
                "  extensions: []\n");
            WriteAsset(
                brokenPath,
                "  m_Script: {fileID: 0}\n" +
                "  m_EditorClassIdentifier: Build.Pipeline.Editor:Build.Pipeline.Editor:ObfuzPlayerBuildExtensionConfiguration\n");

            Assert.That(
                BuildConfigurationAuthoringIndex.HasResolvableScriptReference(healthyPath),
                Is.True,
                "A healthy asset must not be mistaken for a class-identifier fallback.");
            Assert.That(
                BuildConfigurationAuthoringIndex.HasResolvableScriptReference(brokenPath),
                Is.False);
        }

        [Test]
        public void TryCreateAndAssign_WritesGuidReferenceAndAssignsAtomically()
        {
            string path = assetFolder + "/CreatedPlayerConfig.asset";
            ScriptableObject assigned = null;

            bool created = BuildConfigurationAssetFactory.TryCreateAndAssign(
                typeof(PlayerBuildConfiguration),
                path,
                instance => assigned = instance,
                out ScriptableObject asset,
                out string error);

            Assert.That(created, Is.True, error);
            Assert.That(asset, Is.Not.Null);
            Assert.That(assigned, Is.SameAs(asset));
            Assert.That(AssetDatabase.LoadAssetAtPath<ScriptableObject>(path), Is.Not.Null);
            Assert.That(
                BuildConfigurationAuthoringIndex.HasResolvableScriptReference(path),
                Is.True);
        }

        [Test]
        public void TryCreateAndAssign_RollsBackWhenAssignmentFails()
        {
            string path = assetFolder + "/RolledBackPlayerConfig.asset";

            bool created = BuildConfigurationAssetFactory.TryCreateAndAssign(
                typeof(PlayerBuildConfiguration),
                path,
                _ => throw new InvalidOperationException("simulated assignment failure"),
                out _,
                out string error);

            Assert.That(created, Is.False);
            Assert.That(error, Does.Contain("simulated assignment failure"));
            Assert.That(
                AssetDatabase.LoadAssetAtPath<ScriptableObject>(path),
                Is.Null,
                "A failed assignment must never leave an orphan asset behind.");
        }

        [Test]
        public void TryCreateAndAssign_RefusesToOverwriteExistingAsset()
        {
            string path = assetFolder + "/Existing.asset";
            WriteAsset(path, "  m_Script: {fileID: 0}\n");

            bool created = BuildConfigurationAssetFactory.TryCreateAndAssign(
                typeof(PlayerBuildConfiguration),
                path,
                _ => { },
                out _,
                out string error);

            Assert.That(created, Is.False);
            Assert.That(error, Does.Contain("already exists"));
        }

        [Test]
        public void ReverseIndex_ReportsUnwiredConfigurationAsOrphan()
        {
            var configuration = ScriptableObject.CreateInstance<PlayerBuildConfiguration>();
            string path = assetFolder + "/OrphanPlayerConfig.asset";
            AssetDatabase.CreateAsset(configuration, path);
            AssetDatabase.SaveAssets();

            BuildConfigurationUsage usage =
                BuildConfigurationAuthoringIndex.Describe(configuration);

            Assert.That(usage.IsRoot, Is.False);
            Assert.That(usage.IsOrphan, Is.True);
            Assert.That(usage.DirectReferences, Is.Empty);
        }

        [Test]
        public void ReverseIndex_FindsProfileThatAssignsPlayerConfiguration()
        {
            var profile = ScriptableObject.CreateInstance<BuildData>();
            string profilePath = assetFolder + "/Profile.asset";
            AssetDatabase.CreateAsset(profile, profilePath);

            var configuration = ScriptableObject.CreateInstance<PlayerBuildConfiguration>();
            string configurationPath = assetFolder + "/AssignedPlayerConfig.asset";
            AssetDatabase.CreateAsset(configuration, configurationPath);

            var serialized = new SerializedObject(profile);
            SerializedProperty invocations = serialized.FindProperty("recipeInvocations");
            Assert.That(invocations, Is.Not.Null);
            SerializedProperty playerConfiguration = null;
            for (int index = 0; index < invocations.arraySize; index++)
            {
                SerializedProperty entry = invocations.GetArrayElementAtIndex(index);
                if (string.Equals(
                        entry.FindPropertyRelative("stepTypeId")?.stringValue,
                        "player",
                        StringComparison.Ordinal))
                {
                    playerConfiguration = entry.FindPropertyRelative("configuration");
                    break;
                }
            }

            Assert.That(playerConfiguration, Is.Not.Null, "Default profile must contain a player invocation.");
            playerConfiguration.objectReferenceValue = configuration;
            serialized.ApplyModifiedProperties();
            serialized.Dispose();
            AssetDatabase.SaveAssets();

            BuildConfigurationUsage usage =
                BuildConfigurationAuthoringIndex.Describe(configuration);

            Assert.That(usage.IsOrphan, Is.False);
            Assert.That(usage.IsWired, Is.True);
            Assert.That(
                usage.ProfileReferences.Any(reference => string.Equals(
                    reference.ContainerAssetPath,
                    profilePath,
                    StringComparison.Ordinal)),
                Is.True,
                "The reverse graph must connect the marker container back to its BuildData profile.");
        }

        [Test]
        public void DescribeAll_TreatsProfilesAsRootsNotOrphans()
        {
            var profile = ScriptableObject.CreateInstance<BuildData>();
            string path = assetFolder + "/RootProfile.asset";
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();

            BuildConfigurationUsage usage = BuildConfigurationAuthoringIndex
                .DescribeAll()
                .FirstOrDefault(candidate => string.Equals(
                    candidate.AssetPath,
                    path,
                    StringComparison.Ordinal));

            Assert.That(usage, Is.Not.Null);
            Assert.That(usage.IsRoot, Is.True);
            Assert.That(usage.IsWired, Is.True);
            Assert.That(usage.IsOrphan, Is.False);
        }

        private static void WriteAsset(string assetPath, string yaml)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullPath = Path.GetFullPath(Path.Combine(
                projectRoot,
                assetPath.Replace('/', Path.DirectorySeparatorChar)));
            File.WriteAllText(fullPath, "%YAML 1.1\n" + yaml);
        }
    }
}
