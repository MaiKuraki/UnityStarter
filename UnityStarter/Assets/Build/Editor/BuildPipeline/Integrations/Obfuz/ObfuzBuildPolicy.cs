using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public enum ObfuzHotUpdatePolicy
    {
        Inherit,
        Required,
        Forbidden
    }

    public enum ObfuzPassPreset
    {
        VendorSettings,
        SymbolOnly,
        Standard,
        Disabled
    }

    /// <summary>
    /// Project-owned Obfuz build intent. The policy records scope and presets;
    /// vendor rule files and generated artifacts remain in shared Obfuz settings.
    /// </summary>
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Obfuz/Build Policy",
        fileName = "ObfuzBuildPolicy")]
    public sealed class ObfuzBuildPolicy : ScriptableObject
    {
        [SerializeField] private string policyId = "development";
        [SerializeField] private bool enablePlayerObfuscation;
        [SerializeField] private ObfuzHotUpdatePolicy hotUpdatePolicy =
            ObfuzHotUpdatePolicy.Inherit;
        [SerializeField] private ObfuzPassPreset passPreset =
            ObfuzPassPreset.VendorSettings;
        [SerializeField] private ObfuzProvisioningProfile provisioningProfile;
        [SerializeField] private string dynamicKeyPackageOutputPath =
            "Build/Obfuz/Packages/DynamicKeyPackage.bin";
        [SerializeField] private bool eligibleForRelease;
        [SerializeField] private bool allowReleaseWithoutObfuscation;

        public string PolicyId => policyId?.Trim() ?? string.Empty;
        public bool EnablePlayerObfuscation => enablePlayerObfuscation;
        public ObfuzHotUpdatePolicy HotUpdatePolicy => hotUpdatePolicy;
        public ObfuzPassPreset PassPreset => passPreset;
        public ObfuzProvisioningProfile ProvisioningProfile => provisioningProfile;
        public string DynamicKeyPackageOutputPath =>
            dynamicKeyPackageOutputPath?.Trim() ?? string.Empty;
        public bool EligibleForRelease => eligibleForRelease;
        public bool AllowReleaseWithoutObfuscation =>
            allowReleaseWithoutObfuscation;

        internal IReadOnlyList<string> ValidateConfiguration()
        {
            var errors = new List<string>();
            try
            {
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    PolicyId,
                    "Obfuz build policy id");
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            if (passPreset == ObfuzPassPreset.Disabled
                && enablePlayerObfuscation)
            {
                errors.Add(
                    "Obfuz Pass Preset Disabled requires Player Obfuscation to be disabled.");
            }

            if (passPreset == ObfuzPassPreset.Disabled
                && hotUpdatePolicy == ObfuzHotUpdatePolicy.Required)
            {
                errors.Add(
                    "Obfuz Pass Preset Disabled cannot require HotUpdate obfuscation.");
            }

            if (allowReleaseWithoutObfuscation && !eligibleForRelease)
            {
                errors.Add(
                    "Allow Release Without Obfuscation requires Eligible For Release to be enabled.");
            }

            if (!string.IsNullOrEmpty(DynamicKeyPackageOutputPath))
            {
                try
                {
                    BuildPathPolicy.ValidatePortableProjectRelativePath(
                        DynamicKeyPackageOutputPath,
                        "Obfuz dynamic-key package output path");
                    if (!DynamicKeyPackageOutputPath.EndsWith(
                            ".bin",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add(
                            "Obfuz dynamic-key package output path must use " +
                            "the .bin extension.");
                    }
                }
                catch (Exception exception)
                {
                    errors.Add(exception.Message);
                }
            }

            return errors;
        }
    }
}
