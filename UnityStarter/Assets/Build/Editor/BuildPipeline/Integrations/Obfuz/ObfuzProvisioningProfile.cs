using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Describes where Obfuz secret seeds come from. The asset stores environment
    /// variable names only; secret values are never serialized here.
    /// </summary>
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Obfuz/Provisioning Profile",
        fileName = "ObfuzProvisioningProfile")]
    public sealed class ObfuzProvisioningProfile : ScriptableObject
    {
        [SerializeField] private string profileId = "release";

        [Tooltip("When this environment variable equals Activation Value, secret seeds are read from environment variables. Leave empty to always use environment variables.")]
        [SerializeField] private string activationEnvironmentVariable =
            "OBFUZ_KEY_PROFILE";

        [SerializeField] private string activationValue = "release";

        [Tooltip("Environment variable containing the static Obfuz secret seed. The value is never stored in this asset or logged.")]
        [SerializeField] private string staticSecretEnvironmentVariable =
            "OBFUZ_STATIC_SECRET_SEED";

        [Tooltip("Environment variable containing the dynamic Obfuz secret seed. Required only when Require Dynamic Secret is enabled.")]
        [SerializeField] private string dynamicSecretEnvironmentVariable =
            "OBFUZ_DYNAMIC_SECRET_SEED";

        [SerializeField] private bool requireDynamicSecret;

        public string ProfileId => profileId?.Trim() ?? string.Empty;
        internal string ActivationEnvironmentVariable =>
            activationEnvironmentVariable?.Trim() ?? string.Empty;
        internal string ActivationValue => activationValue?.Trim() ?? string.Empty;
        internal string StaticSecretEnvironmentVariable =>
            staticSecretEnvironmentVariable?.Trim() ?? string.Empty;
        internal string DynamicSecretEnvironmentVariable =>
            dynamicSecretEnvironmentVariable?.Trim() ?? string.Empty;
        internal bool RequireDynamicSecret => requireDynamicSecret;

        internal IReadOnlyList<string> ValidateConfiguration()
        {
            var errors = new List<string>();
            try
            {
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    ProfileId,
                    "Obfuz provisioning profile id");
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            if (!string.IsNullOrEmpty(ActivationEnvironmentVariable)
                && string.IsNullOrEmpty(ActivationValue))
            {
                errors.Add(
                    "Obfuz provisioning profile activation value is required when an activation environment variable is configured.");
            }

            if (string.IsNullOrEmpty(StaticSecretEnvironmentVariable))
            {
                errors.Add(
                    "Obfuz static secret environment variable name is required.");
            }

            if (requireDynamicSecret
                && string.IsNullOrEmpty(DynamicSecretEnvironmentVariable))
            {
                errors.Add(
                    "Obfuz dynamic secret environment variable name is required when the dynamic secret is required.");
            }

            return errors;
        }

        internal bool TryResolveEnvironmentSecrets(
            bool allowPersistedFallback,
            Func<string, string> getEnvironmentVariable,
            out bool useEnvironmentVariables,
            out string staticSecretSeed,
            out string dynamicSecretSeed,
            out string error)
        {
            if (getEnvironmentVariable == null)
            {
                throw new ArgumentNullException(nameof(getEnvironmentVariable));
            }

            useEnvironmentVariables = false;
            staticSecretSeed = null;
            dynamicSecretSeed = null;
            error = null;

            IReadOnlyList<string> configurationErrors = ValidateConfiguration();
            if (configurationErrors.Count > 0)
            {
                error = string.Join(" ", configurationErrors);
                return false;
            }

            bool activated = string.IsNullOrEmpty(ActivationEnvironmentVariable);
            if (!activated)
            {
                string selectedProfile =
                    getEnvironmentVariable(ActivationEnvironmentVariable)?.Trim();
                activated = string.Equals(
                    selectedProfile,
                    ActivationValue,
                    StringComparison.Ordinal);
            }

            if (!activated)
            {
                if (!allowPersistedFallback)
                {
                    error =
                        $"Release build requires environment variable " +
                        $"'{ActivationEnvironmentVariable}' to equal " +
                        $"'{ActivationValue}' for Obfuz provisioning profile " +
                        $"'{ProfileId}'.";
                    return false;
                }

                return true;
            }

            useEnvironmentVariables = true;
            staticSecretSeed =
                getEnvironmentVariable(StaticSecretEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(staticSecretSeed))
            {
                error =
                    $"Obfuz provisioning profile '{ProfileId}' requires " +
                    $"environment variable '{StaticSecretEnvironmentVariable}'.";
                return false;
            }

            if (!string.IsNullOrEmpty(DynamicSecretEnvironmentVariable))
            {
                dynamicSecretSeed =
                    getEnvironmentVariable(DynamicSecretEnvironmentVariable);
            }

            if (requireDynamicSecret
                && string.IsNullOrWhiteSpace(dynamicSecretSeed))
            {
                error =
                    $"Obfuz provisioning profile '{ProfileId}' requires " +
                    $"environment variable '{DynamicSecretEnvironmentVariable}'.";
                return false;
            }

            if (!requireDynamicSecret
                && string.IsNullOrWhiteSpace(dynamicSecretSeed))
            {
                dynamicSecretSeed = null;
            }

            return true;
        }
    }
}
