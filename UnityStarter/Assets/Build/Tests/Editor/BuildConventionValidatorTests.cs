using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Locks the preflight conventions that span several configuration assets.
    /// Every case asserts exactly one rule fires, so a case cannot pass on an
    /// unrelated error.
    /// </summary>
    public sealed class BuildConventionValidatorTests
    {
        private const string AotDirectoryPath = "Assets/Build/Runtime/Data";
        private const string FirstOutputDirectoryPath = "Assets/Build/Tests";
        private const string SecondOutputDirectoryPath = "Assets/Build/Editor";
        private const string HotUpdateAssemblyPath =
            "Assets/Build/Runtime/Data/Build.Data.asmdef";
        private const string UnknownCapabilityId = "unavailable-capability";
        private const string DuplicateDeploymentGroupId = "shared-group";

        private readonly List<ScriptableObject> ownedConfigurations =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < ownedConfigurations.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(ownedConfigurations[index]);
            }

            ownedConfigurations.Clear();
        }

        [Test]
        public void Validate_RejectsCapabilityIdNoRequestCanExpose()
        {
            HybridCLRBuildConfiguration configuration =
                CreateHybridClrConfiguration(groupCount: 1);
            ConfigureGroup(
                configuration,
                0,
                "content",
                BuildCapabilityGateMode.Enabled,
                UnknownCapabilityId,
                FirstOutputDirectoryPath);

            IReadOnlyList<string> errors = Validate(configuration, isApplicable: true);

            AssertSingleError(errors, "which no build request can expose");
            StringAssert.Contains("'" + UnknownCapabilityId + "'", errors[0]);
        }

        [Test]
        public void Validate_RejectsReusedDeploymentGroupId()
        {
            HybridCLRBuildConfiguration configuration =
                CreateHybridClrConfiguration(groupCount: 2);
            ConfigureGroup(
                configuration,
                0,
                DuplicateDeploymentGroupId,
                BuildCapabilityGateMode.Always,
                string.Empty,
                FirstOutputDirectoryPath);
            ConfigureGroup(
                configuration,
                1,
                DuplicateDeploymentGroupId,
                BuildCapabilityGateMode.Always,
                string.Empty,
                SecondOutputDirectoryPath);

            IReadOnlyList<string> errors = Validate(configuration, isApplicable: true);

            AssertSingleError(errors, "reuses deployment group id");
            StringAssert.Contains("'" + DuplicateDeploymentGroupId + "'", errors[0]);
        }

        [Test]
        public void Validate_RejectsDllOutputInsideTheAotDirectory()
        {
            HybridCLRBuildConfiguration configuration =
                CreateHybridClrConfiguration(groupCount: 1);
            ConfigureGroup(
                configuration,
                0,
                "content",
                BuildCapabilityGateMode.Always,
                string.Empty,
                AotDirectoryPath);

            IReadOnlyList<string> errors = Validate(configuration, isApplicable: true);

            AssertSingleError(errors, "writes DLLs into the AOT metadata directory");
        }

        [Test]
        public void Validate_RejectsReusedYooAssetPackageName()
        {
            const string duplicatePackageName = "duplicate-package";
            YooAssetBuildConfiguration configuration =
                ScriptableObject.CreateInstance<YooAssetBuildConfiguration>();
            ownedConfigurations.Add(configuration);
            configuration.packages = new[]
            {
                new YooAssetPackageProfile { packageName = duplicatePackageName },
                new YooAssetPackageProfile { packageName = duplicatePackageName }
            };

            IReadOnlyList<string> errors = Validate(configuration, isApplicable: true);

            AssertSingleError(errors, "reuses package name");
            StringAssert.Contains("'" + duplicatePackageName + "'", errors[0]);
        }

        [Test]
        public void Validate_IgnoresConfigurationsTheRecipeDoesNotSelect()
        {
            HybridCLRBuildConfiguration configuration =
                CreateHybridClrConfiguration(groupCount: 2);
            ConfigureGroup(
                configuration,
                0,
                DuplicateDeploymentGroupId,
                BuildCapabilityGateMode.Enabled,
                UnknownCapabilityId,
                FirstOutputDirectoryPath);
            ConfigureGroup(
                configuration,
                1,
                DuplicateDeploymentGroupId,
                BuildCapabilityGateMode.Always,
                string.Empty,
                SecondOutputDirectoryPath);

            IReadOnlyList<string> notApplicable =
                Validate(configuration, isApplicable: false);
            Assert.That(
                notApplicable.Count,
                Is.EqualTo(0),
                "A disabled invocation must not be validated: " +
                string.Join(" | ", notApplicable));

            var unconfigured = new BuildStepInvocation(
                "convention-test",
                BuildStepTypeIds.HotUpdate);
            IReadOnlyList<string> withoutConfiguration = Validate(
                new[] { unconfigured },
                new[] { true });
            Assert.That(
                withoutConfiguration.Count,
                Is.EqualTo(0),
                "An invocation without a configuration must not be validated: " +
                string.Join(" | ", withoutConfiguration));
        }

        [Test]
        public void DescribeDirectory_RejectsDirectoryBelowAReparsePoint()
        {
            string sandbox = CreateSandbox("Assets/Tests");
            string outside = Path.Combine(sandbox, "outside");
            Directory.CreateDirectory(outside);
            string junction = Path.Combine(sandbox, "Assets", "Tests", "linked");
            CreateDirectoryLink(junction, outside);
            try
            {
                var errors = new List<string>();

                string described = BuildConventionValidator.DescribeDirectory(
                    sandbox,
                    "Assets/Tests/linked",
                    "Test owner",
                    errors);

                Assert.That(described, Is.Null);
                Assert.That(errors.Count, Is.EqualTo(1));
                StringAssert.Contains("cannot be trusted", errors[0]);
                StringAssert.Contains("no symbolic link or junction", errors[0]);
            }
            finally
            {
                DeleteDirectoryLink(junction);
                Directory.Delete(sandbox, true);
            }
        }

        [Test]
        public void DescribeDirectory_AcceptsRealDirectoryBelowAssets()
        {
            string sandbox = CreateSandbox("Assets/Tests");
            try
            {
                var errors = new List<string>();

                string described = BuildConventionValidator.DescribeDirectory(
                    sandbox,
                    "Assets/Tests",
                    "Test owner",
                    errors);

                Assert.That(errors, Is.Empty);
                Assert.That(described, Is.EqualTo("Assets/Tests"));
            }
            finally
            {
                Directory.Delete(sandbox, true);
            }
        }

        private static string CreateSandbox(string relativeDirectory)
        {
            string sandbox = Path.Combine(
                Path.GetTempPath(),
                "convention-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(
                Path.Combine(sandbox, relativeDirectory.Replace('/', Path.DirectorySeparatorChar)));
            return sandbox;
        }

        private static void CreateDirectoryLink(string linkPath, string targetPath)
        {
            bool windows = Path.DirectorySeparatorChar == '\\';
            var startInfo = new ProcessStartInfo
            {
                FileName = windows
                    ? Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe"
                    : "/bin/ln",
                Arguments = windows
                    ? $"/d /c mklink /J \"{linkPath}\" \"{targetPath}\""
                    : $"-s \"{targetPath}\" \"{linkPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (Process process = Process.Start(startInfo))
            {
                string standardOutput = process.StandardOutput.ReadToEnd();
                string standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.That(
                    process.ExitCode,
                    Is.Zero,
                    $"Failed to create a test reparse point. Output: {standardOutput} Error: {standardError}");
            }
        }

        private static void DeleteDirectoryLink(string linkPath)
        {
            if (!Directory.Exists(linkPath) && !File.Exists(linkPath))
            {
                return;
            }

            try
            {
                Directory.Delete(linkPath, false);
            }
            catch (IOException)
            {
                File.Delete(linkPath);
            }
        }

        private HybridCLRBuildConfiguration CreateHybridClrConfiguration(
            int groupCount)
        {
            HybridCLRBuildConfiguration configuration =
                ScriptableObject.CreateInstance<HybridCLRBuildConfiguration>();
            ownedConfigurations.Add(configuration);
            var serialized = new SerializedObject(configuration);
            serialized.FindProperty("aotDllOutputDirectory").objectReferenceValue =
                LoadDirectoryAsset(AotDirectoryPath);
            serialized.FindProperty("assemblyOutputGroups").arraySize = groupCount;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private void ConfigureGroup(
            HybridCLRBuildConfiguration configuration,
            int index,
            string deploymentGroupId,
            BuildCapabilityGateMode mode,
            string capabilityId,
            string outputDirectoryPath)
        {
            var serialized = new SerializedObject(configuration);
            SerializedProperty group = serialized
                .FindProperty("assemblyOutputGroups")
                .GetArrayElementAtIndex(index);
            group.FindPropertyRelative("enabled").boolValue = true;
            group.FindPropertyRelative("deploymentGroupId").stringValue =
                deploymentGroupId;
            group.FindPropertyRelative("dllOutputDirectory").objectReferenceValue =
                LoadDirectoryAsset(outputDirectoryPath);
            SerializedProperty gate = group.FindPropertyRelative("capabilityGate");
            gate.FindPropertyRelative("mode").enumValueIndex = (int)mode;
            gate.FindPropertyRelative("capabilityId").stringValue = capabilityId;
            HotUpdateAssemblyDefinitionSource source =
                ScriptableObject.CreateInstance<
                    HotUpdateAssemblyDefinitionSource>();
            ownedConfigurations.Add(source);
            var sourceSerialized = new SerializedObject(source);
            SerializedProperty sourceDefinitions = sourceSerialized.FindProperty(
                HotUpdateAssemblyDefinitionSource
                    .AssemblyDefinitionsPropertyName);
            sourceDefinitions.arraySize = 1;
            sourceDefinitions.GetArrayElementAtIndex(0).objectReferenceValue =
                LoadAssemblyDefinition();
            sourceSerialized.ApplyModifiedPropertiesWithoutUndo();
            group.FindPropertyRelative(
                    HybridCLRAssemblyOutputGroup.AssemblySourcePropertyName)
                .objectReferenceValue = source;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static IReadOnlyList<string> Validate(
            ScriptableObject configuration,
            bool isApplicable)
        {
            string stepTypeId = configuration is YooAssetBuildConfiguration
                ? BuildStepTypeIds.AssetContent
                : BuildStepTypeIds.HotUpdate;
            var invocation = new BuildStepInvocation(
                "convention-test",
                stepTypeId,
                configuration);
            return Validate(new[] { invocation }, new[] { isApplicable });
        }

        private static IReadOnlyList<string> Validate(
            BuildStepInvocation[] invocations,
            bool[] applicability)
        {
            BuildExecutionContext context = HotUpdateBuildAdapterTests.CreateContext(
                invocations,
                cheatEnabled: false);
            var plan = new CompiledBuildStep[invocations.Length];
            for (int index = 0; index < invocations.Length; index++)
            {
                plan[index] = new CompiledBuildStep(
                    invocations[index],
                    CreateStep(invocations[index].StepTypeId),
                    applicability[index]);
            }

            context.SetPlan(plan);
            return new BuildConventionValidator().Validate(context);
        }

        private static IBuildStep CreateStep(string stepTypeId)
        {
            return string.Equals(
                    stepTypeId,
                    BuildStepTypeIds.AssetContent,
                    StringComparison.Ordinal)
                ? (IBuildStep)new AssetContentBuildStep()
                : new HotUpdateBuildStep();
        }

        private static void AssertSingleError(
            IReadOnlyList<string> errors,
            string expectedFragment)
        {
            Assert.That(errors, Is.Not.Null);
            Assert.That(
                errors.Count,
                Is.EqualTo(1),
                "Expected exactly one convention error, got: " +
                string.Join(" | ", errors));
            StringAssert.Contains(expectedFragment, errors[0]);
        }

        private static DefaultAsset LoadDirectoryAsset(string assetPath)
        {
            DefaultAsset directory = AssetDatabase.LoadAssetAtPath<DefaultAsset>(assetPath);
            Assert.That(
                directory,
                Is.Not.Null,
                $"Missing test directory asset '{assetPath}'.");
            return directory;
        }

        private static AssemblyDefinitionAsset LoadAssemblyDefinition()
        {
            AssemblyDefinitionAsset definition =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                    HotUpdateAssemblyPath);
            Assert.That(
                definition,
                Is.Not.Null,
                $"Missing test assembly definition '{HotUpdateAssemblyPath}'.");
            return definition;
        }
    }
}
