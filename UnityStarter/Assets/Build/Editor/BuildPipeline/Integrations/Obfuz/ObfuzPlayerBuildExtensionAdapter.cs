using System;
using System.Collections.Generic;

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

            if (!(request.Configuration is ObfuzPlayerBuildExtensionConfiguration))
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

            if (!ObfuzIntegrator.TryGetObfuzBuildPipelineEnabled(out bool enabled))
            {
                errors.Add(
                    "Obfuz settings are unavailable or incomplete. Provision and save ProjectSettings/Obfuz.asset before building.");
            }
            else if (!enabled)
            {
                errors.Add(
                    "The Obfuz Player extension is selected, but buildPipelineSettings.enable is false in the persisted Obfuz settings.");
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
            IReadOnlyList<string> errors = Validate(request);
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

            if (!ObfuzIntegrator.TryGetObfuzBuildPipelineEnabled(out bool enabled))
            {
                return new[]
                {
                    "Obfuz is installed, but its persisted BuildPipeline setting cannot be read. Provision and save ProjectSettings/Obfuz.asset before building."
                };
            }

            if (enabled == selected)
            {
                return Array.Empty<string>();
            }

            return new[]
            {
                enabled
                    ? "The persisted Obfuz BuildPipeline integration is enabled, but the Player extension selection does not contain the Obfuz marker. Add the marker or disable and save the Obfuz setting."
                    : "The Player extension selection contains Obfuz, but buildPipelineSettings.enable is false. Enable and save the Obfuz setting."
            };
        }

        public IDisposable BeginEnvironment(PlayerBuildEnvironmentRequest request)
        {
            IReadOnlyList<string> errors = ValidateEnvironment(request);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Obfuz Player environment changed after preflight: " +
                    string.Join("; ", errors));
            }

            return null;
        }
    }
}
