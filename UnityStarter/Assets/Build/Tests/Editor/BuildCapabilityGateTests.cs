using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildCapabilityGateTests
    {
        private const string CapabilityId = "cheat";

        [TestCase(BuildCapabilityGateMode.Always, false, true)]
        [TestCase(BuildCapabilityGateMode.Always, true, true)]
        [TestCase(BuildCapabilityGateMode.Enabled, false, false)]
        [TestCase(BuildCapabilityGateMode.Enabled, true, true)]
        [TestCase(BuildCapabilityGateMode.Disabled, false, true)]
        [TestCase(BuildCapabilityGateMode.Disabled, true, false)]
        public void IsSatisfied_MatchesCapabilityAndMode(
            BuildCapabilityGateMode mode,
            bool capabilityEnabled,
            bool expected)
        {
            var gate = new BuildCapabilityGate();
            gate.Configure(CapabilityId, mode);

            bool actual = gate.IsSatisfied(
                CreateRequest(capabilityEnabled));

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void ValidateConfiguration_RejectsInvalidCapabilityId()
        {
            var gate = new BuildCapabilityGate();
            gate.Configure("Cheat Mode", BuildCapabilityGateMode.Enabled);

            string[] errors = gate.ValidateConfiguration("test gate")
                .ToArray();

            Assert.That(errors, Has.Length.EqualTo(1));
            StringAssert.Contains("lowercase ASCII", errors[0]);
        }

        [Test]
        public void ValidateConfiguration_RejectsUnknownMode()
        {
            var gate = new BuildCapabilityGate();
            gate.Configure(CapabilityId, (BuildCapabilityGateMode)99);

            string[] errors = gate.ValidateConfiguration("test gate")
                .ToArray();

            Assert.That(errors, Has.Length.EqualTo(1));
            StringAssert.Contains("Always, Enabled, or Disabled", errors[0]);
        }

        [TestCase(
            "capability=cheat;when=enabled",
            BuildCapabilityGateMode.Enabled)]
        [TestCase(
            "capability=cheat;when=DISABLED",
            BuildCapabilityGateMode.Disabled)]
        [TestCase(
            "capability=cheat;when=always",
            BuildCapabilityGateMode.Always)]
        public void Expression_ParsesSupportedModes(
            string expression,
            BuildCapabilityGateMode expectedMode)
        {
            bool parsed = BuildCapabilityGateExpression.TryParse(
                expression,
                out BuildCapabilityGate gate,
                out string error);

            Assert.That(parsed, Is.True, error);
            Assert.That(gate.CapabilityId, Is.EqualTo(CapabilityId));
            Assert.That(gate.Mode, Is.EqualTo(expectedMode));
        }

        [TestCase("")]
        [TestCase("when=enabled")]
        [TestCase("capability=cheat;")]
        [TestCase("capability=cheat;;when=enabled")]
        [TestCase("capability=cheat;when=enabled;capability=release")]
        [TestCase("capability=cheat;when=enabled;when=disabled")]
        [TestCase("capability=Cheat;when=enabled")]
        [TestCase("capability=cheat;when=sometimes")]
        [TestCase("capability=cheat;unknown=enabled")]
        public void Expression_RejectsInvalidInput(string expression)
        {
            bool parsed = BuildCapabilityGateExpression.TryParse(
                expression,
                out _,
                out string error);

            Assert.That(parsed, Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void HybridCLRConfiguration_SelectsOnlyActiveAssemblyOutputGroups()
        {
            HybridCLRBuildConfiguration configuration =
                ScriptableObject.CreateInstance<HybridCLRBuildConfiguration>();
            try
            {
                var serialized = new SerializedObject(configuration);
                SerializedProperty groups = serialized.FindProperty(
                    "assemblyOutputGroups");
                groups.arraySize = 2;
                ConfigureGroup(
                    groups.GetArrayElementAtIndex(0),
                    "example-content",
                    BuildCapabilityGateMode.Always,
                    string.Empty);
                ConfigureGroup(
                    groups.GetArrayElementAtIndex(1),
                    "example-content.cheat",
                    BuildCapabilityGateMode.Enabled,
                    CapabilityId);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                IReadOnlyList<string> disabledIds =
                    configuration.GetActiveAssemblyOutputGroups(
                            CreateRequest(capabilityEnabled: false))
                        .Select(group => group.DeploymentGroupId)
                        .ToArray();
                IReadOnlyList<string> enabledIds =
                    configuration.GetActiveAssemblyOutputGroups(
                            CreateRequest(capabilityEnabled: true))
                        .Select(group => group.DeploymentGroupId)
                        .ToArray();

                CollectionAssert.AreEqual(
                    new[] { "example-content" },
                    disabledIds);
                CollectionAssert.AreEqual(
                    new[] { "example-content", "example-content.cheat" },
                    enabledIds);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
            }
        }

        private static void ConfigureGroup(
            SerializedProperty group,
            string deploymentGroupId,
            BuildCapabilityGateMode mode,
            string capabilityId)
        {
            group.FindPropertyRelative("enabled").boolValue = true;
            group.FindPropertyRelative("deploymentGroupId").stringValue =
                deploymentGroupId;
            SerializedProperty gate =
                group.FindPropertyRelative("capabilityGate");
            gate.FindPropertyRelative("mode").enumValueIndex = (int)mode;
            gate.FindPropertyRelative("capabilityId").stringValue =
                capabilityId;
        }

        internal static BuildRequest CreateRequest(bool capabilityEnabled)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string buildRoot = Path.Combine(
                projectRoot,
                "Build",
                "Tests",
                "CapabilityGate");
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
