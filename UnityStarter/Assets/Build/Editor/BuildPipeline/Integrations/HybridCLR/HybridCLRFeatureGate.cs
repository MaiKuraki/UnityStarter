using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Keeps the installed HybridCLR package consistent with the recipe's decision.
    /// No enabled hot-update invocation: sets <c>HybridCLRSettings.enable = false</c>
    /// so the package's build callbacks return immediately. Enabled invocation:
    /// sets it to true and provisions the toolchain on demand. The flag change is
    /// session-local because <c>SettingsUtil.Enable</c> persists to disk, which
    /// would dirty the tracked workspace on CI. Package callbacks read the same
    /// singleton, so the in-memory value is what they see.
    /// </summary>
    internal static class HybridCLRFeatureGate
    {
        private const string DEBUG_FLAG = "<color=cyan>[HybridCLR]</color>";

        /// <summary>
        /// Applies the recipe's HybridCLR decision before a player build.
        /// </summary>
        /// <param name="hybridClrEnabledByRecipe">True when the build depends on at least one enabled hot-update invocation.</param>
        /// <param name="autoProvisionToolchain">Install a missing toolchain automatically instead of reporting an error.</param>
        /// <param name="errors">Validation errors are appended here.</param>
        public static void ApplyState(
            bool hybridClrEnabledByRecipe,
            bool autoProvisionToolchain,
            ICollection<string> errors)
        {
            if (!hybridClrEnabledByRecipe)
            {
                SilencePackageBuildCallbacks(errors);
                return;
            }

            if (!HybridCLRPackageApi.IsPackageAvailable)
            {
                errors.Add(
                    "The build recipe enables HybridCLR, but the com.code-philosophy.hybridclr package is not installed. "
                    + "Install the package or remove the enabled hot-update invocation. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            SetSettingsEnable(true, errors);
            EnsureToolchainProvisioned(autoProvisionToolchain, errors);
        }

        /// <summary>
        /// Sets <c>HybridCLRSettings.enable = false</c> when it is still true. The
        /// package's CheckSettings callback returns immediately in that state.
        /// </summary>
        private static void SilencePackageBuildCallbacks(ICollection<string> errors)
        {
            if (!HybridCLRPackageApi.TryGetSettingsEnable(out bool currentlyEnabled))
            {
                // Package absent or settings shape changed; nothing to silence.
                return;
            }

            if (!currentlyEnabled)
            {
                return;
            }

            if (HybridCLRPackageApi.TrySetSettingsEnableInMemory(false))
            {
                Debug.Log(
                    $"{DEBUG_FLAG} HybridCLR is not enabled by this build recipe; disabled the package build callbacks for this editor session "
                    + "(session-local, ProjectSettings file untouched).");
            }
            else
            {
                errors.Add(
                    "HybridCLR is installed and enabled, but the recipe does not use it, and the settings flag could not be disabled. "
                    + "Expected HybridCLRSettings.enable to be a public bool field. "
                    + HybridCLRPackageApi.DescribeResolution());
            }
        }

        private static void SetSettingsEnable(bool enable, ICollection<string> errors)
        {
            if (HybridCLRPackageApi.TryGetSettingsEnable(out bool currentlyEnabled)
                && currentlyEnabled == enable)
            {
                return;
            }

            if (!HybridCLRPackageApi.TrySetSettingsEnableInMemory(enable))
            {
                errors.Add(
                    $"Failed to set HybridCLRSettings.enable={enable} for this editor session. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            Debug.Log(
                $"{DEBUG_FLAG} HybridCLRSettings.enable set to {enable} for this editor session "
                + "(session-local, ProjectSettings file untouched).");
        }

        /// <summary>
        /// Probes the installed toolchain and provisions it when missing or
        /// outdated. Idempotent: a matching installation returns immediately.
        /// </summary>
        public static void EnsureToolchainProvisioned(
            bool autoProvisionToolchain,
            ICollection<string> errors)
        {
            Type installerControllerType = HybridCLRPackageApi.InstallerController;
            if (installerControllerType == null)
            {
                errors.Add(
                    "HybridCLR is enabled but its installer API is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            if (TryProbeToolchain(
                    installerControllerType,
                    out object installer,
                    out string packageVersion,
                    out string toolchainVersion))
            {
                return;
            }

            string probe = $"package={packageVersion}, toolchain={toolchainVersion ?? "none"}";
            if (!autoProvisionToolchain)
            {
                errors.Add(
                    "HybridCLR toolchain is missing or does not match the package version ("
                    + probe + "). Provision it once via the Unity menu 'HybridCLR/Installer', "
                    + "or run the headless CLI 'Unity.exe -batchmode -projectPath <project> "
                    + "-executeMethod Build.Pipeline.Editor.HybridCLRProvisioningCli.EnsureInstalled -quit', "
                    + "or set autoProvisionToolchain on the hot-update configuration to install automatically.");
                return;
            }

            Debug.Log($"{DEBUG_FLAG} Auto-provisioning HybridCLR toolchain ({probe})...");
            Provision(installerControllerType, installer, errors);
        }

        /// <summary>
        /// Installs or repairs the toolchain for the current package version.
        /// Clones the repositories configured in ProjectSettings/HybridCLRSettings.asset.
        /// </summary>
        public static void Provision(Type installerControllerType, object installer, ICollection<string> errors)
        {
            MethodInfo installMethod = ReflectionCache.GetMethod(
                installerControllerType, "InstallDefaultHybridCLR", BindingFlags.Public | BindingFlags.Instance);
            if (installMethod == null)
            {
                errors.Add(
                    "HybridCLR installer API changed: InstallDefaultHybridCLR() is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            try
            {
                installMethod.Invoke(installer, null);
            }
            catch (Exception exception)
            {
                errors.Add(
                    "HybridCLR toolchain provisioning failed. Check that git is on PATH and the mirror URLs in "
                    + "ProjectSettings/HybridCLRSettings.asset are reachable: "
                    + (exception.InnerException ?? exception).Message);
                return;
            }

            if (!TryProbeToolchain(
                    installerControllerType,
                    out _,
                    out string packageVersion,
                    out string toolchainVersionAfter))
            {
                errors.Add(
                    "HybridCLR toolchain verification failed after provisioning (package="
                    + packageVersion + ", toolchain=" + (toolchainVersionAfter ?? "none") + ").");
            }
        }

        private static bool TryProbeToolchain(
            Type installerControllerType,
            out object installer,
            out string packageVersion,
            out string toolchainVersion)
        {
            installer = Activator.CreateInstance(installerControllerType);
            packageVersion = ReadStringProperty(installerControllerType, installer, "PackageVersion");
            toolchainVersion = ReadStringProperty(installerControllerType, installer, "InstalledLibil2cppVersion");

            MethodInfo hasInstalledMethod = ReflectionCache.GetMethod(
                installerControllerType, "HasInstalledHybridCLR", BindingFlags.Public | BindingFlags.Instance);
            if (hasInstalledMethod == null)
            {
                return false;
            }

            return (bool)hasInstalledMethod.Invoke(installer, null)
                && packageVersion == toolchainVersion;
        }

        private static string ReadStringProperty(Type ownerType, object instance, string propertyName)
        {
            PropertyInfo property = ownerType.GetProperty(
                propertyName, BindingFlags.Public | BindingFlags.Instance);
            return property?.GetValue(instance, null) as string;
        }
    }
}
