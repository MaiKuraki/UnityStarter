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
        private readonly List<UnityEngine.Object> transientObjects =
            new List<UnityEngine.Object>();
        private readonly List<string> transientAssetPaths = new List<string>();

        [TearDown]
        public void TearDownTransientObjects()
        {
            for (int index = transientObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object value = transientObjects[index];
                if (value != null)
                {
                    UnityEngine.Object.DestroyImmediate(value);
                }
            }

            transientObjects.Clear();

            for (int index = transientAssetPaths.Count - 1;
                 index >= 0;
                 index--)
            {
                AssetDatabase.DeleteAsset(transientAssetPaths[index]);
            }

            transientAssetPaths.Clear();
        }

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
        public void SecretKeyPath_AllowsConfiguredDynamicPathOutsideAssets()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            const string relativePath =
                "Build/Obfuz/Secrets/Dynamic-ObfusKey.custom";

            string resolved = ObfuzBuildProvisioner.ResolveSecretKeyPath(
                projectRoot,
                relativePath,
                "Obfuz dynamic secret key",
                out string normalized,
                allowOutsideAssets: true,
                requiredExtension: null);

            Assert.That(normalized, Is.EqualTo(relativePath));
            Assert.That(
                resolved,
                Is.EqualTo(Path.GetFullPath(
                    Path.Combine(projectRoot, relativePath))));
        }

        [Test]
        public void SecretKeyPath_AllowsAlternateOutsideAssetsDirectory()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            const string relativePath =
                "Artifacts/Obfuz/Secrets/Dynamic-ObfusKey.key";

            string resolved = ObfuzBuildProvisioner.ResolveSecretKeyPath(
                projectRoot,
                relativePath,
                "Obfuz dynamic secret key",
                out string normalized,
                allowOutsideAssets: true,
                requiredExtension: null);

            Assert.That(normalized, Is.EqualTo(relativePath));
            Assert.That(
                resolved,
                Is.EqualTo(Path.GetFullPath(
                    Path.Combine(projectRoot, relativePath))));
        }

        [Test]
        public void SecretKeyPath_AllowsExtensionlessDynamicFile()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            const string relativePath =
                "Artifacts/Obfuz/Secrets/DynamicObfusKey";

            string resolved = ObfuzBuildProvisioner.ResolveSecretKeyPath(
                projectRoot,
                relativePath,
                "Obfuz dynamic secret key",
                out string normalized,
                allowOutsideAssets: true,
                requiredExtension: null);

            Assert.That(normalized, Is.EqualTo(relativePath));
            Assert.That(
                resolved,
                Is.EqualTo(Path.GetFullPath(
                    Path.Combine(projectRoot, relativePath))));
        }

        [TestCase("Build/Obfuz/Secrets/CON.bytes")]
        [TestCase("Build/Obfuz/Secrets/DynamicObfusKey.")]
        [TestCase("Build/Obfuz/Secrets/Dynamic:ObfusKey.bytes")]
        [TestCase("Build/Obfuz/Secrets/.DynamicObfusKey")]
        public void SecretKeyPath_RejectsNonPortableDynamicFileNames(
            string relativePath)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            Assert.Throws<ArgumentException>(
                () => ObfuzBuildProvisioner.ResolveSecretKeyPath(
                    projectRoot,
                    relativePath,
                    "Obfuz dynamic secret key",
                    out _,
                    allowOutsideAssets: true,
                    requiredExtension: null));
        }

        [Test]
        public void SecretKeyPath_DefaultExtensionRemainsBytes()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            string resolved = ObfuzBuildProvisioner.ResolveSecretKeyPath(
                projectRoot,
                "Assets/Obfuz/Static-ObfusKey.bytes",
                "Obfuz static secret key",
                out string normalized);

            Assert.That(normalized, Is.EqualTo(
                "Assets/Obfuz/Static-ObfusKey.bytes"));
            Assert.That(
                resolved,
                Is.EqualTo(Path.GetFullPath(Path.Combine(
                    projectRoot,
                    "Assets/Obfuz/Static-ObfusKey.bytes"))));
            Assert.Throws<InvalidOperationException>(
                () => ObfuzBuildProvisioner.ResolveSecretKeyPath(
                    projectRoot,
                    "Assets/Obfuz/Static-ObfusKey.key",
                    "Obfuz static secret key",
                    out _));
        }

        [Test]
        public void SecretKeyPath_DefaultsToAssetsOnly()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            Assert.That(
                () => ObfuzBuildProvisioner.ResolveSecretKeyPath(
                    projectRoot,
                    "Build/Obfuz/Secrets/Dynamic-ObfusKey.bytes",
                    "Obfuz dynamic secret key",
                    out _),
                Throws.InvalidOperationException);
        }

        [Test]
        public void SecretKeyPath_OutsideAssetsRejectsProtectedProjectDirectories()
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            Assert.That(
                () => ObfuzBuildProvisioner.ResolveSecretKeyPath(
                    projectRoot,
                    "ProjectSettings/Dynamic-ObfusKey.bin",
                    "Obfuz dynamic secret key",
                    out _,
                    allowOutsideAssets: true,
                    requiredExtension: null),
                Throws.InvalidOperationException);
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

        [Test]
        public void PlanResolver_PlayerExtensionOnly_UsesPlayerPolicy()
        {
            ObfuzBuildPolicy policy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Inherit,
                passPreset: ObfuzPassPreset.Standard));
            ObfuzPlayerBuildExtensionConfiguration extension =
                Track(ScriptableObject.CreateInstance<
                    ObfuzPlayerBuildExtensionConfiguration>());
            SetBuildPolicy(extension, policy);
            PlayerBuildExtensionSelection selection =
                CreatePlayerSelection(extension);
            BuildStepInvocation playerInvocation =
                new BuildStepInvocation(
                    "player",
                    BuildStepTypeIds.Player,
                    selection);
            BuildExecutionContext context = CreatePlanContext(
                new[] { playerInvocation },
                BuildPurpose.Development);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Errors, Is.Empty);
            Assert.That(resolution.Plan, Is.Not.Null);
            Assert.That(resolution.Plan.PolicyId, Is.EqualTo("release"));
            Assert.That(resolution.Plan.PlayerObfuscationEnabled, Is.True);
            Assert.That(resolution.Plan.HotUpdateObfuscationEnabled, Is.False);
        }

        [Test]
        public void PlanResolver_PlayerExtensionWithoutPolicy_FailsClosed()
        {
            ObfuzPlayerBuildExtensionConfiguration extension =
                Track(ScriptableObject.CreateInstance<
                    ObfuzPlayerBuildExtensionConfiguration>());
            PlayerBuildExtensionSelection selection =
                CreatePlayerSelection(extension);
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "player",
                        BuildStepTypeIds.Player,
                        selection)
                },
                BuildPurpose.Development);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Plan, Is.Null);
            Assert.That(
                resolution.Errors,
                Has.Some.Contains(
                    "The Obfuz Player extension requires an ObfuzBuildPolicy"));
        }

        [Test]
        public void PlanResolver_HotUpdateOnly_UsesProviderPolicyWithoutPlayer()
        {
            ObfuzBuildPolicy policy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard,
                eligibleForRelease: true));
            HybridCLRObfuzBuildConfiguration configuration =
                CreateObfuzHotUpdateConfiguration(policy);
            BuildStepInvocation hotUpdateInvocation =
                new BuildStepInvocation(
                    "hot-update",
                    BuildStepTypeIds.HotUpdate,
                    configuration);
            BuildExecutionContext context = CreatePlanContext(
                new[] { hotUpdateInvocation },
                BuildPurpose.Release);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Errors, Is.Empty);
            Assert.That(resolution.Plan, Is.Not.Null);
            Assert.That(resolution.Plan.PolicyId, Is.EqualTo("release"));
            Assert.That(resolution.Plan.HotUpdateObfuscationEnabled, Is.True);
        }

        [Test]
        public void PlanResolver_BothSourcesWithSamePolicy_Resolves()
        {
            ObfuzBuildPolicy policy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard,
                eligibleForRelease: true));
            HybridCLRObfuzBuildConfiguration configuration =
                CreateObfuzHotUpdateConfiguration(policy);
            ObfuzPlayerBuildExtensionConfiguration extension =
                Track(ScriptableObject.CreateInstance<
                    ObfuzPlayerBuildExtensionConfiguration>());
            SetBuildPolicy(extension, policy);
            PlayerBuildExtensionSelection selection =
                CreatePlayerSelection(extension);
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "hot-update",
                        BuildStepTypeIds.HotUpdate,
                        configuration),
                    new BuildStepInvocation(
                        "player",
                        BuildStepTypeIds.Player,
                        selection)
                },
                BuildPurpose.Release);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Errors, Is.Empty);
            Assert.That(resolution.Plan, Is.Not.Null);
        }

        [Test]
        public void PlanResolver_BothSourcesWithDifferentPolicies_FailsClosed()
        {
            ObfuzBuildPolicy playerPolicy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard,
                eligibleForRelease: true));
            ObfuzBuildPolicy hotUpdatePolicy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard,
                eligibleForRelease: true));
            HybridCLRObfuzBuildConfiguration configuration =
                CreateObfuzHotUpdateConfiguration(hotUpdatePolicy);
            ObfuzPlayerBuildExtensionConfiguration extension =
                Track(ScriptableObject.CreateInstance<
                    ObfuzPlayerBuildExtensionConfiguration>());
            SetBuildPolicy(extension, playerPolicy);
            PlayerBuildExtensionSelection selection =
                CreatePlayerSelection(extension);
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "hot-update",
                        BuildStepTypeIds.HotUpdate,
                        configuration),
                    new BuildStepInvocation(
                        "player",
                        BuildStepTypeIds.Player,
                        selection)
                },
                BuildPurpose.Release);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Plan, Is.Null);
            Assert.That(
                resolution.Errors,
                Has.Some.Contains("same ObfuzBuildPolicy asset"));
        }

        [Test]
        public void PlanResolver_ObfuzHotUpdateWithoutPolicy_FailsClosed()
        {
            HybridCLRObfuzBuildConfiguration configuration =
                CreateObfuzHotUpdateConfiguration(policy: null);
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "hot-update",
                        BuildStepTypeIds.HotUpdate,
                        configuration)
                },
                BuildPurpose.Development);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Plan, Is.Null);
            Assert.That(
                resolution.Errors,
                Has.Some.Contains(
                    "requires an ObfuzBuildPolicy on its configuration"));
        }

        [Test]
        public void PlanResolver_StandardHotUpdateWithoutObfuz_ReturnsNoPlan()
        {
            HybridCLRBuildConfiguration configuration =
                Track(ScriptableObject.CreateInstance<
                    HybridCLRBuildConfiguration>());
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "hot-update",
                        BuildStepTypeIds.HotUpdate,
                        configuration)
                },
                BuildPurpose.Development);

            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);

            Assert.That(resolution.Errors, Is.Empty);
            Assert.That(resolution.Plan, Is.Null);
        }

        [Test]
        public void ObfuzPreflight_HotUpdateOnlyWithoutPlayer_UsesProviderPolicy()
        {
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                Assert.Ignore("Requires the Obfuz package.");
            }

            ObfuzBuildPolicy policy = Track(CreateBuildPolicy(
                playerObfuscation: true,
                hotUpdatePolicy: ObfuzHotUpdatePolicy.Required,
                passPreset: ObfuzPassPreset.Standard,
                eligibleForRelease: true));
            ObfuzProvisioningProfile provisioningProfile =
                CreatePersistentProfile(requireDynamicSecret: true);
            SetProvisioningProfile(policy, provisioningProfile);
            HybridCLRObfuzBuildConfiguration configuration =
                CreateObfuzHotUpdateConfiguration(policy);
            BuildExecutionContext context = CreatePlanContext(
                new[]
                {
                    new BuildStepInvocation(
                        "hot-update",
                        BuildStepTypeIds.HotUpdate,
                        configuration)
                },
                BuildPurpose.Release);

            string previousProfile =
                Environment.GetEnvironmentVariable("OBFUZ_KEY_PROFILE");
            string previousStatic =
                Environment.GetEnvironmentVariable("OBFUZ_STATIC_SECRET_SEED");
            string previousDynamic =
                Environment.GetEnvironmentVariable("OBFUZ_DYNAMIC_SECRET_SEED");
            try
            {
                Environment.SetEnvironmentVariable(
                    "OBFUZ_KEY_PROFILE",
                    "release");
                Environment.SetEnvironmentVariable(
                    "OBFUZ_STATIC_SECRET_SEED",
                    "test-static-seed");
                Environment.SetEnvironmentVariable(
                    "OBFUZ_DYNAMIC_SECRET_SEED",
                    "test-dynamic-seed");

                IReadOnlyList<string> errors =
                    new ObfuzBuildProvisioner().Validate(context);

                Assert.That(errors, Is.Empty);
            }
            finally
            {
                Environment.SetEnvironmentVariable(
                    "OBFUZ_KEY_PROFILE",
                    previousProfile);
                Environment.SetEnvironmentVariable(
                    "OBFUZ_STATIC_SECRET_SEED",
                    previousStatic);
                Environment.SetEnvironmentVariable(
                    "OBFUZ_DYNAMIC_SECRET_SEED",
                    previousDynamic);
            }
        }

        [Test]
        public void ObfuzAssemblySettings_PlannedAssemblyScopeRestoresVendorState()
        {
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                Assert.Ignore("Requires the Obfuz package.");
            }

            ObfuzAssemblySettingsSnapshot original =
                ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
            string plannedAssembly =
                "Build.Tests.Planned." + Guid.NewGuid().ToString("N");
            try
            {
                ObfuzIntegrator.ApplyAdditionalObfuscatedAssemblies(
                    new[] { plannedAssembly });
                ObfuzAssemblySettingsSnapshot modified =
                    ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
                Assert.That(
                    modified.AssembliesToObfuscate,
                    Has.Some.EqualTo(plannedAssembly));
            }
            finally
            {
                ObfuzIntegrator.RestoreAssemblySettings(original);
            }

            ObfuzAssemblySettingsSnapshot restored =
                ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
            CollectionAssert.AreEqual(
                original.AssembliesToObfuscate,
                restored.AssembliesToObfuscate);
        }

        [Test]
        public void ObfuzAssemblySettings_InvalidPlanDoesNotMutateVendorState()
        {
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                Assert.Ignore("Requires the Obfuz package.");
            }

            ObfuzAssemblySettingsSnapshot original =
                ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
            try
            {
                Assert.Throws<ArgumentException>(() =>
                    ObfuzIntegrator.ApplyAdditionalObfuscatedAssemblies(
                        new[] { " HotUpdate.Entry" }));
            }
            finally
            {
                ObfuzIntegrator.RestoreAssemblySettings(original);
            }

            ObfuzAssemblySettingsSnapshot restored =
                ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
            CollectionAssert.AreEqual(
                original.AssembliesToObfuscate,
                restored.AssembliesToObfuscate);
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

        private HybridCLRObfuzBuildConfiguration
            CreateObfuzHotUpdateConfiguration(ObfuzBuildPolicy policy)
        {
            HybridCLRObfuzBuildConfiguration configuration =
                Track(ScriptableObject.CreateInstance<
                    HybridCLRObfuzBuildConfiguration>());
            var serialized = new SerializedObject(configuration);
            serialized.FindProperty(
                    HybridCLRObfuzBuildConfiguration
                        .ObfuzBuildPolicyPropertyName)
                .objectReferenceValue = policy;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private PlayerBuildExtensionSelection CreatePlayerSelection(
            ObfuzPlayerBuildExtensionConfiguration extension)
        {
            PlayerBuildExtensionSelection selection =
                Track(ScriptableObject.CreateInstance<
                    PlayerBuildExtensionSelection>());
            var serialized = new SerializedObject(selection);
            SerializedProperty extensions =
                serialized.FindProperty("extensions");
            extensions.arraySize = 1;
            extensions.GetArrayElementAtIndex(0).objectReferenceValue =
                extension;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return selection;
        }

        private static void SetBuildPolicy(
            ObfuzPlayerBuildExtensionConfiguration configuration,
            ObfuzBuildPolicy policy)
        {
            var serialized = new SerializedObject(configuration);
            serialized.FindProperty("buildPolicy").objectReferenceValue =
                policy;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetProvisioningProfile(
            ObfuzBuildPolicy policy,
            ObfuzProvisioningProfile profile)
        {
            var serialized = new SerializedObject(policy);
            serialized.FindProperty("provisioningProfile").objectReferenceValue =
                profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BuildExecutionContext CreatePlanContext(
            IReadOnlyList<BuildStepInvocation> invocations,
            BuildPurpose purpose)
        {
            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;
            string buildRoot = Path.Combine(projectRoot, "Build", "Tests");
            string outputDirectory = Path.Combine(buildRoot, "Player");
            bool debugBuild = purpose == BuildPurpose.Development;
            BuildSourceCleanlinessPolicy sourceCleanlinessPolicy;
            if (purpose == BuildPurpose.Development)
            {
                sourceCleanlinessPolicy =
                    BuildSourceCleanlinessPolicy.AllowDirtyDevelopment;
            }
            else if (purpose == BuildPurpose.LocalReleasePreview)
            {
                sourceCleanlinessPolicy =
                    BuildSourceCleanlinessPolicy.AllowDirtyLocalRelease;
            }
            else
            {
                sourceCleanlinessPolicy =
                    BuildSourceCleanlinessPolicy.RequireClean;
            }

            var request = new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.tests",
                "Assets/Build/Runtime/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                UnityEditor.BuildTarget.StandaloneWindows64,
                UnityEditor.Build.NamedBuildTarget.Standalone,
                UnityEditor.ScriptingImplementation.IL2CPP,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: debugBuild,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "1.0.0",
                identityOverride: BuildIdentityOverride.Empty,
                steps: invocations,
                sourceCleanlinessPolicy: sourceCleanlinessPolicy,
                purpose: purpose);
            var context = new BuildExecutionContext(
                request,
                "obfuz-plan-tests",
                new PlanTestEventSink());
            var plan = new List<CompiledBuildStep>(invocations.Count);
            for (int index = 0; index < invocations.Count; index++)
            {
                BuildStepInvocation invocation = invocations[index];
                IBuildStep step =
                    invocation.StepTypeId == BuildStepTypeIds.Player
                        ? (IBuildStep)new PlayerBuildStep()
                        : new HotUpdateBuildStep();
                plan.Add(new CompiledBuildStep(
                    invocation,
                    step,
                    isApplicable: true));
            }

            context.SetPlan(plan);
            return context;
        }

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            transientObjects.Add(value);
            return value;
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

        private ObfuzProvisioningProfile CreatePersistentProfile(
            bool requireDynamicSecret)
        {
            ObfuzProvisioningProfile profile =
                CreateProfile(requireDynamicSecret);
            string assetPath =
                BuildTestAssetPaths.GetSourceDirectory() +
                "/ObfuzProvisioningProfile-" +
                Guid.NewGuid().ToString("N") +
                ".asset";
            AssetDatabase.CreateAsset(profile, assetPath);
            transientAssetPaths.Add(assetPath);
            return profile;
        }

        private sealed class PlanTestEventSink : IBuildEventSink
        {
            public void RunStarted(
                BuildExecutionContext context,
                IReadOnlyList<CompiledBuildStep> plan)
            {
            }

            public void StepStarted(
                BuildExecutionContext context,
                CompiledBuildStep step)
            {
            }

            public void StepFinished(
                BuildExecutionContext context,
                BuildStepResult result)
            {
            }

            public void RunFinished(
                BuildExecutionContext context,
                BuildRunResult result)
            {
            }
        }
    }
}
