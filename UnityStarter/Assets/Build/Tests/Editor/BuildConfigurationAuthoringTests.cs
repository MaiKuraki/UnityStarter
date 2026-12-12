using System;
using System.IO;
using System.Linq;
using Build.Data;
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
                    typeof(PlayerBuildExtensionSelection),
                    out string error),
                Is.True,
                error);
        }

        [Test]
        public void HasResolvableScriptReference_DistinguishesGuidFromClassIdentifierFallback()
        {
            string healthyPath = assetFolder + "/Healthy.asset";
            string unity6Path = assetFolder + "/Unity6.asset";
            string brokenPath = assetFolder + "/Broken.asset";

            WriteAsset(
                healthyPath,
                "  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}\n" +
                "  m_EditorClassIdentifier: \n" +
                "  extensions: []\n");
            WriteAsset(
                unity6Path,
                "  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}\n" +
                "  m_EditorClassIdentifier: Build.Pipeline.Editor::Build.Pipeline.Editor.PlayerBuildExtensionSelection\n" +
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
                BuildConfigurationAuthoringIndex.HasResolvableScriptReference(unity6Path),
                Is.True,
                "Unity 6 may write a class identifier together with a valid script GUID.");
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
                typeof(PlayerBuildExtensionSelection),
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
                typeof(PlayerBuildExtensionSelection),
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
                typeof(PlayerBuildExtensionSelection),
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
            var configuration = ScriptableObject.CreateInstance<PlayerBuildExtensionSelection>();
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
            var profile = ScriptableObject.CreateInstance<BuildProfile>();
            string profilePath = assetFolder + "/Profile.asset";
            AssetDatabase.CreateAsset(profile, profilePath);

            var configuration = ScriptableObject.CreateInstance<PlayerBuildExtensionSelection>();
            string configurationPath = assetFolder + "/AssignedPlayerConfig.asset";
            AssetDatabase.CreateAsset(configuration, configurationPath);

            var serialized = new SerializedObject(profile);
            SerializedProperty invocations = serialized.FindProperty("recipeInvocations");
            Assert.That(invocations, Is.Not.Null);
            SerializedProperty playerExtensionSelection = null;
            for (int index = 0; index < invocations.arraySize; index++)
            {
                SerializedProperty entry = invocations.GetArrayElementAtIndex(index);
                if (string.Equals(
                        entry.FindPropertyRelative("stepTypeId")?.stringValue,
                        "player",
                        StringComparison.Ordinal))
                {
                    playerExtensionSelection = entry.FindPropertyRelative("configuration");
                    break;
                }
            }

            Assert.That(playerExtensionSelection, Is.Not.Null, "Default profile must contain a player invocation.");
            playerExtensionSelection.objectReferenceValue = configuration;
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
                "The reverse graph must connect the marker container back to its BuildProfile profile.");
        }

        [Test]
        public void DescribeAll_TreatsProfilesAsRootsNotOrphans()
        {
            var profile = ScriptableObject.CreateInstance<BuildProfile>();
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

        [TestCase(
            typeof(BuildProfile),
            "CycloneGames/Build/Build Profile",
            "BuildProfile",
            -1000)]
        [TestCase(
            typeof(PlayerBuildExtensionSelection),
            "CycloneGames/Build/Player Extensions/Selection",
            "PlayerBuildExtensionSelection",
            0)]
        [TestCase(
            typeof(AddressablesBuildConfiguration),
            "CycloneGames/Build/Content/Addressables",
            "AddressablesBuildConfiguration",
            0)]
        [TestCase(
            typeof(YooAssetBuildConfiguration),
            "CycloneGames/Build/Content/YooAsset",
            "YooAssetBuildConfiguration",
            0)]
        [TestCase(
            typeof(HybridCLRBuildConfiguration),
            "CycloneGames/Build/Hot Update/HybridCLR",
            "HybridCLRBuildConfiguration",
            0)]
        [TestCase(
            typeof(HybridCLRObfuzBuildConfiguration),
            "CycloneGames/Build/Hot Update/HybridCLR + Obfuz",
            "HybridCLRObfuzBuildConfiguration",
            0)]
        [TestCase(
            typeof(AssetPathAuditConfiguration),
            "CycloneGames/Build/Validation/Asset Path Audit",
            "AssetPathAuditConfiguration",
            0)]
        [TestCase(
            typeof(DataTableValidationConfiguration),
            "CycloneGames/Build/Validation/Data Table",
            "DataTableValidationConfiguration",
            0)]
        public void CreateAssetMenu_UsesCanonicalPathAndMatchesScriptFile(
            Type configurationType,
            string expectedMenuName,
            string expectedFileName,
            int expectedOrder)
        {
            var menu = (CreateAssetMenuAttribute)Attribute.GetCustomAttribute(
                configurationType,
                typeof(CreateAssetMenuAttribute));
            Assert.That(menu, Is.Not.Null);
            Assert.That(menu.menuName, Is.EqualTo(expectedMenuName));
            Assert.That(menu.fileName, Is.EqualTo(expectedFileName));
            Assert.That(menu.order, Is.EqualTo(expectedOrder));

            ScriptableObject instance =
                ScriptableObject.CreateInstance(configurationType);
            try
            {
                MonoScript script = MonoScript.FromScriptableObject(instance);
                Assert.That(script, Is.Not.Null);
                string scriptPath = AssetDatabase.GetAssetPath(script);
                Assert.That(scriptPath, Is.Not.Empty);
                Assert.That(
                    Path.GetFileNameWithoutExtension(scriptPath),
                    Is.EqualTo(configurationType.Name),
                    "Unity ScriptableObject class and script file names must match.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [TestCase(typeof(VersionInfoData))]
        [TestCase(typeof(PlayerBuildMetadataData))]
        public void GeneratedRuntimeData_HasNoCreateAssetMenu(Type runtimeDataType)
        {
            CreateAssetMenuAttribute menu =
                (CreateAssetMenuAttribute)Attribute.GetCustomAttribute(
                    runtimeDataType,
                    typeof(CreateAssetMenuAttribute));

            Assert.That(menu, Is.Null);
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
