using System;
using System.Collections.Generic;
using UnityEditor;

namespace Build.Pipeline.Editor
{
    [PlayerBuildExtensionAdapterRegistration(
        ObfuzPlayerBuildExtensionIds.Provider,
        ObfuzPlayerBuildExtensionIds.Compatibility,
        ConfigurationType = typeof(ObfuzPlayerBuildExtensionConfiguration))]
    [PlayerBuildEnvironmentGuardRegistration(
        ObfuzPlayerBuildExtensionIds.EnvironmentGuard)]
    public sealed class ObfuzPlayerBuildExtensionAdapter :
        IPlayerBuildExtensionAdapter,
        IPlayerBuildEnvironmentGuard
    {
        public string ProviderId => ObfuzPlayerBuildExtensionIds.Provider;
        public string CompatibilityId => ObfuzPlayerBuildExtensionIds.Compatibility;
        public string GuardId => ObfuzPlayerBuildExtensionIds.EnvironmentGuard;

        public IReadOnlyList<string> Validate(PlayerBuildExtensionRequest request)
        {
            if (request == null)
            {
                return new[] { "Obfuz Player extension request is required." };
            }

            if (!(request.Configuration
                  is ObfuzPlayerBuildExtensionConfiguration configuration))
            {
                return new[] { "ObfuzPlayerBuildExtensionConfiguration is required." };
            }

            var errors = new List<string>();
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                errors.Add(
                    "A compatible base Obfuz package is unavailable. Install Obfuz or remove the Obfuz Player extension.");
                return errors;
            }

            ObfuzBuildPolicy policy = configuration.BuildPolicy;
            if (policy == null)
            {
                errors.Add(
                    "The Obfuz Player extension requires an ObfuzBuildPolicy.");
                return errors;
            }

            errors.AddRange(policy.ValidateConfiguration());
            string policyPath = AssetDatabase.GetAssetPath(policy)?
                .Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(policyPath)
                || !policyPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal)
                || !ReferenceEquals(
                    AssetDatabase.LoadMainAssetAtPath(policyPath),
                    policy))
            {
                errors.Add(
                    "The Obfuz build policy must be a persistent main " +
                    ".asset below Assets.");
            }

            bool requiresEncryptionVm = policy.EnablePlayerObfuscation;
            if (!requiresEncryptionVm)
            {
                return errors;
            }

            if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                errors.Add(
                    "Obfuz Encryption VM is not compiled. Run Obfuz provisioning before building.");
            }
            else if (!ObfuzIntegrator.TryVerifyEncryptionVMConfiguration(
                         out string vmConfigurationError))
            {
                errors.Add(vmConfigurationError);
            }

            return errors;
        }

        public IDisposable BeginPlayerBuild(PlayerBuildExtensionRequest request)
        {
            var errors = new List<string>(Validate(request));
            if (request?.Configuration
                is ObfuzPlayerBuildExtensionConfiguration configuration
                && configuration.BuildPolicy != null)
            {
                AddEffectivePlayerStateErrors(
                    configuration.BuildPolicy,
                    errors);
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Obfuz Player extension preflight changed before BuildPlayer: " +
                    string.Join("; ", errors));
            }

            return null;
        }

        public IReadOnlyList<string> ValidateEnvironment(
            PlayerBuildEnvironmentRequest request)
        {
            if (request == null)
            {
                return new[] { "Player build environment request is required." };
            }

            bool selected = request.HasPlayerExtension(ProviderId);
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                return Array.Empty<string>();
            }

            if (!selected)
            {
                if (!ObfuzIntegrator.TryGetObfuzBuildPipelineEnabled(
                        out bool enabled))
                {
                    return new[]
                    {
                        "Obfuz is installed, but its persisted BuildPipeline setting cannot be read. Provision and save ProjectSettings/Obfuz.asset before building."
                    };
                }

                return enabled
                    ? new[]
                    {
                        "The persisted Obfuz BuildPipeline is enabled without an Obfuz Player policy. Disable and save ProjectSettings/Obfuz.asset, or select an Obfuz Player extension with an ObfuzBuildPolicy."
                    }
                    : Array.Empty<string>();
            }

            ObfuzPlayerBuildExtensionConfiguration configuration =
                FindSelectedConfiguration(request);
            ObfuzBuildPolicy policy = configuration?.BuildPolicy;
            if (configuration == null)
            {
                return new[]
                {
                    "The Obfuz Player extension is selected, but its configuration is unavailable."
                };
            }

            if (policy == null)
            {
                return new[]
                {
                    "The Obfuz Player extension requires an ObfuzBuildPolicy."
                };
            }

            return policy.ValidateConfiguration();
        }

        public IDisposable BeginEnvironment(PlayerBuildEnvironmentRequest request)
        {
            IReadOnlyList<string> errors = ValidateEnvironment(request);
            ObfuzPlayerBuildExtensionConfiguration configuration =
                request == null ? null : FindSelectedConfiguration(request);
            if (configuration?.BuildPolicy != null)
            {
                var effectiveErrors = new List<string>(errors);
                AddEffectivePlayerStateErrors(
                    configuration.BuildPolicy,
                    effectiveErrors);
                errors = effectiveErrors;
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Obfuz Player environment changed after preflight: " +
                    string.Join("; ", errors));
            }

            return null;
        }

        private static ObfuzPlayerBuildExtensionConfiguration
            FindSelectedConfiguration(
                PlayerBuildEnvironmentRequest request)
        {
            IReadOnlyList<PlayerBuildExtensionRequest> extensions =
                request.ExtensionRequests;
            for (int index = 0; index < extensions.Count; index++)
            {
                if (extensions[index].Configuration
                    is ObfuzPlayerBuildExtensionConfiguration configuration)
                {
                    return configuration;
                }
            }

            return null;
        }

        private static void AddEffectivePlayerStateErrors(
            ObfuzBuildPolicy policy,
            ICollection<string> errors)
        {
            if (!ObfuzIntegrator.TryGetObfuzBuildPipelineEnabled(
                    out bool enabled))
            {
                errors.Add(
                    "Obfuz BuildPipelineSettings are unavailable when " +
                    "validating the run-scoped policy.");
                return;
            }

            if (enabled != policy.EnablePlayerObfuscation)
            {
                errors.Add(
                    $"Obfuz build policy '{policy.PolicyId}' requires Player " +
                    $"obfuscation={policy.EnablePlayerObfuscation}, but the " +
                    $"effective BuildPipeline enable value is {enabled}.");
            }
        }
    }
}
