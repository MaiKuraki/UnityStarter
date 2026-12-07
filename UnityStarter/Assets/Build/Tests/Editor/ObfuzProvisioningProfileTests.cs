using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class ObfuzProvisioningProfileTests
    {
        [Test]
        public void InactiveProfile_WithDevelopmentFallback_UsesPersistedSettings()
        {
            ObfuzProvisioningProfile profile = CreateProfile();
            try
            {
                bool resolved = profile.TryResolveEnvironmentSecrets(
                    allowPersistedFallback: true,
                    name => null,
                    out bool useEnvironmentVariables,
                    out string staticSeed,
                    out string dynamicSeed,
                    out string error);

                Assert.That(resolved, Is.True);
                Assert.That(useEnvironmentVariables, Is.False);
                Assert.That(staticSeed, Is.Null);
                Assert.That(dynamicSeed, Is.Null);
                Assert.That(error, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void InactiveProfile_WithoutFallback_FailsClosed()
        {
            ObfuzProvisioningProfile profile = CreateProfile();
            try
            {
                bool resolved = profile.TryResolveEnvironmentSecrets(
                    allowPersistedFallback: false,
                    name => null,
                    out _,
                    out _,
                    out _,
                    out string error);

                Assert.That(resolved, Is.False);
                Assert.That(error, Does.Contain("OBFUZ_KEY_PROFILE"));
                Assert.That(error, Does.Not.Contain("SuperSecretValue"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ActivatedProfile_ReturnsEnvironmentSeedsWithoutNormalizingThem()
        {
            ObfuzProvisioningProfile profile = CreateProfile(
                requireDynamicSecret: true);
            var environment = new Dictionary<string, string>(
                StringComparer.Ordinal)
            {
                ["OBFUZ_KEY_PROFILE"] = "release",
                ["OBFUZ_STATIC_SECRET_SEED"] = "  static seed  ",
                ["OBFUZ_DYNAMIC_SECRET_SEED"] = " dynamic seed ",
            };
            try
            {
                bool resolved = profile.TryResolveEnvironmentSecrets(
                    allowPersistedFallback: false,
                    name => environment.TryGetValue(name, out string value)
                        ? value
                        : null,
                    out bool useEnvironmentVariables,
                    out string staticSeed,
                    out string dynamicSeed,
                    out string error);

                Assert.That(resolved, Is.True);
                Assert.That(useEnvironmentVariables, Is.True);
                Assert.That(staticSeed, Is.EqualTo("  static seed  "));
                Assert.That(dynamicSeed, Is.EqualTo(" dynamic seed "));
                Assert.That(error, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ActivatedProfile_WithRequiredDynamicSecret_FailsWithoutValue()
        {
            ObfuzProvisioningProfile profile = CreateProfile(
                requireDynamicSecret: true);
            var environment = new Dictionary<string, string>(
                StringComparer.Ordinal)
            {
                ["OBFUZ_KEY_PROFILE"] = "release",
                ["OBFUZ_STATIC_SECRET_SEED"] = "static seed",
            };
            try
            {
                bool resolved = profile.TryResolveEnvironmentSecrets(
                    allowPersistedFallback: false,
                    name => environment.TryGetValue(name, out string value)
                        ? value
                        : null,
                    out _,
                    out _,
                    out _,
                    out string error);

                Assert.That(resolved, Is.False);
                Assert.That(error, Does.Contain("OBFUZ_DYNAMIC_SECRET_SEED"));
                Assert.That(error, Does.Not.Contain("static seed"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void SecretKeyPath_RejectsTraversalOutsideAssets()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            Assert.That(
                () => ObfuzBuildProvisioner.ResolveSecretKeyPath(
                    projectRoot,
                    "Assets/Temp/../../Packages/test.bytes",
                    "Test secret key",
                    out _),
                Throws.ArgumentException);
        }

        [Test]
        public void PreflightProvisionerContract_IsPublic()
        {
            Assert.That(typeof(IBuildPreflightProvisioner).IsPublic, Is.True);
        }

        [Test]
        public void PreflightProvisionerRegistry_DiscoversObfuzProvisioner()
        {
            IReadOnlyList<IBuildPreflightProvisioner> provisioners =
                BuildPreflightProvisionerRegistry.Resolve();

            Assert.That(
                provisioners.Select(provisioner => provisioner.ProvisionerId),
                Has.Some.EqualTo("obfuz-provisioning"));
        }

        [Test]
        public void BuildPolicy_RequiredHotUpdate_FailsWithStandardProvider()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard);
            try
            {
                ObfuzBuildPlanResolution resolution =
                    ObfuzBuildPlanResolver.ResolvePolicy(
                        policy,
                        hotUpdateObfuscated: false,
                        BuildPurpose.Release);

                Assert.That(
                    resolution.Errors,
                    Has.Some.Contains("requires the HotUpdate invocation"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void BuildPolicy_ForbiddenHotUpdate_FailsWithObfuzProvider()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: false,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Forbidden,
                passPreset: ObfuzPassPreset.Disabled);
            try
            {
                ObfuzBuildPlanResolution resolution =
                    ObfuzBuildPlanResolver.ResolvePolicy(
                        policy,
                        hotUpdateObfuscated: true,
                        BuildPurpose.Development);

                Assert.That(
                    resolution.Errors,
                    Has.Some.Contains("forbids HotUpdate obfuscation"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void BuildPolicy_ReleaseRequiresFullObfuscationByDefault()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: false,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Forbidden,
                passPreset: ObfuzPassPreset.Disabled,
                eligibleForRelease: true);
            try
            {
                ObfuzBuildPlanResolution resolution =
                    ObfuzBuildPlanResolver.ResolvePolicy(
                        policy,
                        hotUpdateObfuscated: false,
                        BuildPurpose.Release);

                Assert.That(
                    resolution.Errors,
                    Has.Some.Contains("is not valid for a Release build"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void BuildPolicy_FullCoverageStillRequiresReleaseEligibility()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard);
            try
            {
                ObfuzBuildPlanResolution resolution =
                    ObfuzBuildPlanResolver.ResolvePolicy(
                        policy,
                        hotUpdateObfuscated: true,
                        BuildPurpose.Release);

                Assert.That(
                    resolution.Errors,
                    Has.Some.Contains("not eligible for a Release build"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void BuildPolicy_ReleaseCanExplicitlyOptOutOfObfuscation()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: false,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Forbidden,
                passPreset: ObfuzPassPreset.Disabled,
                eligibleForRelease: true,
                allowReleaseWithoutObfuscation: true);
            try
            {
                ObfuzBuildPlanResolution resolution =
                    ObfuzBuildPlanResolver.ResolvePolicy(
                        policy,
                        hotUpdateObfuscated: false,
                        BuildPurpose.Release);

                Assert.That(resolution.Errors, Is.Empty);
                Assert.That(
                    resolution.Plan.AllowReleaseWithoutObfuscation,
                    Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        [Test]
        public void BuildPolicy_DisabledPresetRejectsPlayerObfuscation()
        {
            ObfuzBuildPolicy policy = CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Disabled);
            try
            {
                Assert.That(
                    policy.ValidateConfiguration(),
                    Has.Some.Contains("requires Player Obfuscation to be disabled"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        private static ObfuzBuildPolicy CreateBuildPolicy(
            bool playerObfuscation,
            ObfuzHotUpdatePolicy hotUpdatePolicy,
            ObfuzPassPreset passPreset,
            bool eligibleForRelease = false,
            bool allowReleaseWithoutObfuscation = false)
        {
            ObfuzBuildPolicy policy =
                ScriptableObject.CreateInstance<ObfuzBuildPolicy>();
            var serialized = new SerializedObject(policy);
            serialized.FindProperty("policyId").stringValue =
                allowReleaseWithoutObfuscation
                    ? "release-no-obfuscation"
                    : "release";
            serialized.FindProperty("enablePlayerObfuscation").boolValue =
                playerObfuscation;
            serialized.FindProperty("hotUpdatePolicy").enumValueIndex =
                (int)hotUpdatePolicy;
            serialized.FindProperty("passPreset").enumValueIndex =
                (int)passPreset;
            serialized.FindProperty("eligibleForRelease").boolValue =
                eligibleForRelease;
            serialized.FindProperty("allowReleaseWithoutObfuscation").boolValue =
                allowReleaseWithoutObfuscation;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return policy;
        }

        private static ObfuzProvisioningProfile CreateProfile(
            bool requireDynamicSecret = false)
        {
            ObfuzProvisioningProfile profile =
                ScriptableObject.CreateInstance<ObfuzProvisioningProfile>();
            var serialized = new SerializedObject(profile);
            serialized.FindProperty("profileId").stringValue = "release";
            serialized.FindProperty("activationEnvironmentVariable").stringValue =
                "OBFUZ_KEY_PROFILE";
            serialized.FindProperty("activationValue").stringValue = "release";
            serialized.FindProperty("staticSecretEnvironmentVariable").stringValue =
                "OBFUZ_STATIC_SECRET_SEED";
            serialized.FindProperty("dynamicSecretEnvironmentVariable").stringValue =
                "OBFUZ_DYNAMIC_SECRET_SEED";
            serialized.FindProperty("requireDynamicSecret").boolValue =
                requireDynamicSecret;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return profile;
        }
    }
}
