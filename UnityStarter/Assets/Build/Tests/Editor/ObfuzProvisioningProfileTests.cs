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
